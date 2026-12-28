using System.Text.Json;

using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Refunds;

/// <summary>
/// Implements manual refund recording (<c>M4-F06</c> / <c>T-M4F06-1</c>), enforcing
/// <c>D2</c> <c>Owner</c>/<c>Admin</c> authorization (<c>payments.refund</c>),
/// <c>D8</c> tenant isolation, <c>D9</c> parent <c>Payment</c> <c>SELECT ... FOR UPDATE</c> row locking
/// and <c>pending + succeeded</c> over-refund validation, <c>M5-F06</c> audit log persistence,
/// and post-commit <c>SF-06</c> <see cref="BusinessAuditEvent"/> emission.
/// </summary>
public sealed class RefundService : IRefundService
{
    public const decimal MaxRefundAmount = 9_999_999_999.99m;
    public const int MaxReasonLength = 1000;

    public const string PaymentNotFoundCode = "PAYMENT_NOT_FOUND";
    public const string PaymentNotRefundableCode = "PAYMENT_NOT_REFUNDABLE";

    private const string PaymentNotFoundMessage = "Payment was not found.";
    private const string RefundAuditAction = "Refunded";
    private const string RefundAuditEntityType = "Refund";

    private readonly IRefundStore _store;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly ICurrentUser _currentUser;
    private readonly IBusinessAuditLogWriter _auditLogWriter;
    private readonly IEventPublisher _eventPublisher;

    public RefundService(
        IRefundStore store,
        IBusinessAuthorizationService authorizationService,
        ICurrentUser currentUser,
        IBusinessAuditLogWriter auditLogWriter,
        IEventPublisher eventPublisher)
    {
        _store = store;
        _authorizationService = authorizationService;
        _currentUser = currentUser;
        _auditLogWriter = auditLogWriter;
        _eventPublisher = eventPublisher;
    }

    public async Task<RefundResponse> RecordRefundAsync(
        Guid businessId,
        Guid paymentId,
        CreateRefundRequest request,
        CancellationToken cancellationToken = default)
    {
        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.PaymentsRefund,
            cancellationToken);

        var validated = ValidateRequest(businessId, request);

        if (paymentId == Guid.Empty)
        {
            throw new NotFoundException(PaymentNotFoundMessage, PaymentNotFoundCode);
        }

        var actorUserId = _currentUser.UserId ?? membership.UserId;

        var (created, auditMetadata) = await _store.ExecuteInTransactionAsync(async ct =>
        {
            var lockedPayment = await _store.LockPaymentForRefundAsync(
                businessId,
                paymentId,
                ct);

            if (lockedPayment is null)
            {
                throw new NotFoundException(PaymentNotFoundMessage, PaymentNotFoundCode);
            }

            if (lockedPayment.PaymentStatus != PaymentTransactionStatus.Succeeded)
            {
                throw new ConflictException(
                    $"Cannot refund a payment with status '{FormatCamelCaseStatus(lockedPayment.PaymentStatus)}'. Only succeeded payments can be refunded.",
                    PaymentNotRefundableCode);
            }

            var totals = await _store.GetReservedRefundTotalsAsync(
                businessId,
                lockedPayment.PaymentId,
                ct);

            // D9 / physical-database-schema.md §11.2:
            // sum(succeeded refunds) + sum(pending refunds) + requestedRefundAmount <= capturedPaymentAmount.
            // Failed refunds do not reserve refundable balance.
            var reservedAfterRefund = totals.SucceededRefunds + totals.PendingRefunds + request.Amount;
            if (reservedAfterRefund > lockedPayment.CapturedAmount)
            {
                throw AppValidationException.ForField(
                    "amount",
                    "Refund amount exceeds the payment's remaining refundable balance.");
            }

            var currency = lockedPayment.Currency.Trim().ToUpperInvariant();

            var persisted = await _store.PersistRefundAsync(
                new RefundToPersist(
                    BusinessId: businessId,
                    PaymentId: lockedPayment.PaymentId,
                    AppointmentId: lockedPayment.AppointmentId,
                    Amount: request.Amount,
                    Currency: currency,
                    Status: validated.Status,
                    Reason: validated.Reason),
                ct);

            var metadata = new
            {
                paymentId = persisted.PaymentId,
                appointmentId = persisted.AppointmentId,
                amount = persisted.Amount.Amount,
                currency = persisted.Amount.Currency,
                status = FormatCamelCaseStatus(persisted.Status),
                hasReason = !string.IsNullOrEmpty(persisted.Reason)
            };

            await _auditLogWriter.WriteAsync(
                businessId: businessId,
                actorUserId: actorUserId,
                action: RefundAuditAction,
                entityType: RefundAuditEntityType,
                entityId: persisted.Id,
                metadata: metadata,
                occurredAtUtc: persisted.CreatedAtUtc,
                cancellationToken: ct);

            return (persisted, metadata);
        }, cancellationToken);

        await _eventPublisher.PublishAsync(
            new BusinessAuditEvent(
                BusinessId: businessId,
                ActorUserId: actorUserId,
                Action: RefundAuditAction,
                EntityType: RefundAuditEntityType,
                EntityId: created.Id,
                MetadataJson: JsonSerializer.Serialize(auditMetadata),
                OccurredAtUtc: created.CreatedAtUtc),
            cancellationToken);

        return created;
    }

    private static (RefundStatus Status, string? Reason) ValidateRequest(
        Guid businessId,
        CreateRefundRequest? request)
    {
        if (request is null)
        {
            throw AppValidationException.ForField(
                "request",
                "Refund request payload is required.");
        }

        var errors = new ValidationErrorBuilder();

        if (businessId == Guid.Empty)
        {
            errors.Add("businessId", "Business identifier is required.");
        }

        if (request.Amount <= 0m)
        {
            errors.Add("amount", "Refund amount must be greater than zero.");
        }
        else if (request.Amount > MaxRefundAmount || decimal.Round(request.Amount, 2) != request.Amount)
        {
            errors.Add(
                "amount",
                "Refund amount must have at most 2 decimal places and fit within numeric(12,2).");
        }

        var status = request.Status ?? RefundStatus.Succeeded;
        if (!Enum.IsDefined(status))
        {
            errors.Add("status", "Invalid refund status. Allowed values are: pending, succeeded, failed.");
        }

        var normalizedReason = string.IsNullOrWhiteSpace(request.Reason)
            ? null
            : request.Reason.Trim();

        if (normalizedReason is not null && normalizedReason.Length > MaxReasonLength)
        {
            errors.Add("reason", $"Refund reason must not exceed {MaxReasonLength} characters.");
        }

        errors.ThrowIfHasErrors();

        return (status, normalizedReason);
    }

    private static string FormatCamelCaseStatus<TEnum>(TEnum value)
        where TEnum : struct, Enum
    {
        var name = value.ToString();
        return string.IsNullOrEmpty(name)
            ? string.Empty
            : char.ToLowerInvariant(name[0]) + name[1..];
    }
}
