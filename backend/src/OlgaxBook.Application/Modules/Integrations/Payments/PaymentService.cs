using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Sorting;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Payments;

/// <summary>
/// Implements manual payment recording and paginated listing (<c>M4-F04</c> / <c>T-M4F04-1</c>),
/// enforcing <c>D4</c> status rules, <c>D6</c> currency snapshots, <c>D8</c> tenant isolation,
/// and <c>Q15</c> transactional overpayment reservation under an <c>appointments</c> row lock
/// without ever mutating <c>Appointment.Status</c>.
/// </summary>
public sealed class PaymentService : IPaymentService
{
    public const decimal MaxPaymentAmount = 9_999_999_999.99m;
    public const int MaxNotesLength = 1000;
    public const int MaxProviderReferenceLength = 255;
    public const int MaxSearchLength = 200;

    private const string BusinessNotFoundMessage = "Business was not found.";
    private const string BusinessNotFoundCode = "BUSINESS_NOT_FOUND";
    private const string AppointmentNotFoundMessage = "Appointment was not found.";
    private const string AppointmentNotFoundCode = "APPOINTMENT_NOT_FOUND";
    private const string PaymentNotFoundMessage = "Payment was not found.";
    private const string PaymentNotFoundCode = "PAYMENT_NOT_FOUND";

    /// <summary>
    /// Allowed sort fields for <c>GET /api/v1/businesses/{businessId}/payments</c>
    /// with deterministic <c>Id</c> tie-breaker.
    /// </summary>
    public static readonly SortWhitelist<Payment> PaymentSortWhitelist =
        SortWhitelist.For<Payment>()
            .Add("createdAtUtc", payment => payment.CreatedAt)
            .Add("createdAt", payment => payment.CreatedAt)
            .Add("paidAtUtc", payment => payment.PaidAt)
            .Add("amount", payment => payment.Amount)
            .WithDefault("createdAtUtc", SortDirection.Desc)
            .WithTieBreaker(payment => payment.Id, SortDirection.Asc)
            .Build();

    private readonly IPaymentStore _store;

    public PaymentService(IPaymentStore store)
    {
        _store = store;
    }

    public async Task<PaymentResponse> RecordAsync(
        Guid businessId,
        RecordPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var validated = ValidateRecordRequest(businessId, request);

        return await _store.ExecuteInTransactionAsync(async ct =>
        {
            var lockedAppointment = await _store.LockAppointmentForPaymentAsync(
                businessId,
                request.AppointmentId,
                ct);

            if (lockedAppointment is null)
            {
                throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
            }

            var appointmentCurrency = lockedAppointment.Currency.Trim().ToUpperInvariant();
            ValidatePaymentCurrency(request.Currency, appointmentCurrency);

            // Q15: succeeded and pending payments reserve payable capacity; failed and cancelled contribute 0.
            if (validated.Status is PaymentTransactionStatus.Succeeded or PaymentTransactionStatus.Pending)
            {
                var totals = await _store.GetReservedPaymentTotalsAsync(
                    businessId,
                    lockedAppointment.AppointmentId,
                    ct);

                var netSettled = totals.GrossSucceeded - totals.RefundedSucceeded;
                var totalReservedAfterNewPayment = netSettled + totals.PendingReserved + request.Amount;

                if (totalReservedAfterNewPayment > lockedAppointment.TotalAmount)
                {
                    throw AppValidationException.ForField(
                        "amount",
                        "Payment amount exceeds the appointment's remaining payable balance.");
                }
            }

            var paidAtUtc = validated.Status == PaymentTransactionStatus.Succeeded
                ? DateTimeOffset.UtcNow
                : (DateTimeOffset?)null;

            return await _store.PersistPaymentAsync(
                new PaymentToPersist(
                    BusinessId: businessId,
                    AppointmentId: lockedAppointment.AppointmentId,
                    Amount: request.Amount,
                    Currency: appointmentCurrency,
                    PaymentType: validated.PaymentType,
                    PaymentMethod: validated.PaymentMethod,
                    PaymentStatus: validated.Status,
                    Notes: validated.Notes,
                    ProviderReference: validated.ProviderReference,
                    PaidAtUtc: paidAtUtc),
                ct);
        }, cancellationToken);
    }

    public async Task<PaymentResponse> GetByIdAsync(
        Guid businessId,
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty || paymentId == Guid.Empty)
        {
            throw new NotFoundException(PaymentNotFoundMessage, PaymentNotFoundCode);
        }

        var payment = await _store.GetByIdAsync(businessId, paymentId, cancellationToken);
        if (payment is null)
        {
            throw new NotFoundException(PaymentNotFoundMessage, PaymentNotFoundCode);
        }

        return payment;
    }

    public async Task<PagedResponse<PaymentResponse>> ListAsync(
        Guid businessId,
        ListPaymentsQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (businessId == Guid.Empty)
        {
            throw new NotFoundException(BusinessNotFoundMessage, BusinessNotFoundCode);
        }

        var filter = ValidateListQuery(businessId, query);

        var businessTimeZone = await _store.GetBusinessTimeZoneAsync(businessId, cancellationToken);
        if (businessTimeZone is null)
        {
            throw new NotFoundException(BusinessNotFoundMessage, BusinessNotFoundCode);
        }

        if (query.StartDate.HasValue || query.EndDate.HasValue)
        {
            var timeZone = ResolveTimeZone(businessTimeZone);
            var createdFromUtcInclusive = query.StartDate.HasValue
                ? ToUtcStartOfDay(query.StartDate.Value, timeZone)
                : (DateTimeOffset?)null;
            var createdToUtcExclusive = query.EndDate.HasValue
                ? ToUtcStartOfDay(query.EndDate.Value.AddDays(1), timeZone)
                : (DateTimeOffset?)null;

            filter = filter with
            {
                CreatedFromUtcInclusive = createdFromUtcInclusive,
                CreatedToUtcExclusive = createdToUtcExclusive
            };
        }

        return await _store.ListAsync(filter, cancellationToken);
    }

    private static (
        PaymentType PaymentType,
        PaymentMethod PaymentMethod,
        PaymentTransactionStatus Status,
        string? Notes,
        string? ProviderReference) ValidateRecordRequest(
        Guid businessId,
        RecordPaymentRequest? request)
    {
        if (request is null)
        {
            throw AppValidationException.ForField(
                "request",
                "Payment request payload is required.");
        }

        var errors = new ValidationErrorBuilder();

        if (businessId == Guid.Empty)
        {
            errors.Add("businessId", "Business identifier is required.");
        }

        if (request.AppointmentId == Guid.Empty)
        {
            errors.Add("appointmentId", "Appointment identifier is required.");
        }

        if (request.Amount <= 0m)
        {
            errors.Add("amount", "Payment amount must be greater than zero.");
        }
        else if (request.Amount > MaxPaymentAmount || decimal.Round(request.Amount, 2) != request.Amount)
        {
            errors.Add(
                "amount",
                "Payment amount must have at most 2 decimal places and fit within numeric(12,2).");
        }

        if (!request.PaymentType.HasValue || !Enum.IsDefined(request.PaymentType.Value))
        {
            errors.Add("paymentType", "A valid paymentType (full, deposit, or balance) is required.");
        }

        if (!request.PaymentMethod.HasValue
            || !Enum.IsDefined(request.PaymentMethod.Value)
            || request.PaymentMethod.Value == PaymentMethod.OnlineGateway)
        {
            errors.Add("paymentMethod", "A valid paymentMethod (cash, cardTerminal, or bankTransfer) is required.");
        }

        var status = request.PaymentStatus ?? PaymentTransactionStatus.Succeeded;
        if (!Enum.IsDefined(status))
        {
            errors.Add("paymentStatus", "Invalid paymentStatus value.");
        }

        var normalizedNotes = string.IsNullOrWhiteSpace(request.Notes)
            ? null
            : request.Notes.Trim();

        if (normalizedNotes is not null && normalizedNotes.Length > MaxNotesLength)
        {
            errors.Add("notes", $"Payment notes must not exceed {MaxNotesLength} characters.");
        }

        var normalizedProviderReference = string.IsNullOrWhiteSpace(request.ProviderReference)
            ? null
            : request.ProviderReference.Trim();

        if (normalizedProviderReference is not null
            && normalizedProviderReference.Length > MaxProviderReferenceLength)
        {
            errors.Add(
                "providerReference",
                $"Provider reference must not exceed {MaxProviderReferenceLength} characters.");
        }

        errors.ThrowIfHasErrors();

        return (
            request.PaymentType!.Value,
            request.PaymentMethod!.Value,
            status,
            normalizedNotes,
            normalizedProviderReference);
    }

    private static void ValidatePaymentCurrency(
        string? requestedCurrency,
        string appointmentCurrency)
    {
        var errors = new ValidationErrorBuilder();

        if (requestedCurrency is not null)
        {
            var normalized = requestedCurrency.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(normalized))
            {
                errors.Add("currency", "Currency cannot be empty when specified.");
            }
            else
            {
                errors.ValidateAllowedCurrency(normalized);

                if (!string.Equals(normalized, appointmentCurrency, StringComparison.Ordinal))
                {
                    errors.Add(
                        "currency",
                        $"Payment currency '{normalized}' must match appointment currency '{appointmentCurrency}'.");
                }
            }
        }
        else
        {
            errors.ValidateAllowedCurrency(appointmentCurrency);
        }

        errors.ThrowIfHasErrors();
    }

    private static PaymentListFilter ValidateListQuery(
        Guid businessId,
        ListPaymentsQuery query)
    {
        var errors = new ValidationErrorBuilder();
        errors.ValidatePagination(query);
        PaymentSortWhitelist.Validate(query.SortBy, query.SortDirection, errors);

        if (query.AppointmentId.HasValue && query.AppointmentId.Value == Guid.Empty)
        {
            errors.Add("appointmentId", "appointmentId cannot be an empty GUID.");
        }

        PaymentTransactionStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(query.PaymentStatus))
        {
            if (TryParseEnum(query.PaymentStatus, out PaymentTransactionStatus status))
            {
                parsedStatus = status;
            }
            else
            {
                errors.Add(
                    "paymentStatus",
                    "Invalid paymentStatus filter. Allowed values are: pending, succeeded, failed, cancelled.");
            }
        }

        PaymentType? parsedType = null;
        if (!string.IsNullOrWhiteSpace(query.PaymentType))
        {
            if (TryParseEnum(query.PaymentType, out PaymentType type))
            {
                parsedType = type;
            }
            else
            {
                errors.Add(
                    "paymentType",
                    "Invalid paymentType filter. Allowed values are: full, deposit, balance.");
            }
        }

        PaymentMethod? parsedMethod = null;
        if (!string.IsNullOrWhiteSpace(query.PaymentMethod))
        {
            if (TryParseEnum(query.PaymentMethod, out PaymentMethod method))
            {
                parsedMethod = method;
            }
            else
            {
                errors.Add(
                    "paymentMethod",
                    "Invalid paymentMethod filter. Allowed values are: cash, cardTerminal, bankTransfer, onlineGateway.");
            }
        }

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate.Value > query.EndDate.Value)
        {
            errors.Add("startDate", "startDate must be on or before endDate.");
        }

        var normalizedSearch = string.IsNullOrWhiteSpace(query.Search)
            ? null
            : query.Search.Trim();

        if (normalizedSearch is not null && normalizedSearch.Length > MaxSearchLength)
        {
            errors.Add("search", $"Search term must not exceed {MaxSearchLength} characters.");
        }

        errors.ThrowIfHasErrors();

        return new PaymentListFilter(
            BusinessId: businessId,
            AppointmentId: query.AppointmentId,
            PaymentStatus: parsedStatus,
            PaymentType: parsedType,
            PaymentMethod: parsedMethod,
            Paging: query,
            Search: normalizedSearch);
    }

    private static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    private static DateTimeOffset ToUtcStartOfDay(DateOnly date, TimeZoneInfo timeZone)
    {
        var localDateTime = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var offset = timeZone.GetUtcOffset(localDateTime);
        return new DateTimeOffset(localDateTime, offset).ToUniversalTime();
    }

    private static bool TryParseEnum<TEnum>(string rawValue, out TEnum parsed)
        where TEnum : struct, Enum
    {
        var trimmed = rawValue.Trim();
        if (int.TryParse(trimmed, out _))
        {
            parsed = default;
            return false;
        }

        return Enum.TryParse(trimmed, ignoreCase: true, out parsed) && Enum.IsDefined(parsed);
    }
}
