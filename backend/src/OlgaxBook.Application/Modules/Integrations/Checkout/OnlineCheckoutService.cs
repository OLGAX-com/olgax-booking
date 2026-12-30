using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Checkout;

/// <summary>
/// Implements <see cref="IOnlineCheckoutService"/> (<c>T-M4P01-1</c> / <c>M4-F07</c> / <c>M4-F08</c>):
/// <list type="bullet">
///   <item>Calculates required deposit and full/balance payable totals in business currency (<c>LKR</c>, <c>D6</c>).</item>
///   <item>Creates verified gateway checkout sessions with <c>PaymentStatus = Pending</c> and idempotency keys under <c>Q15</c> <c>SELECT ... FOR UPDATE</c> row locks.</item>
///   <item>Verifies inbound webhook HMAC-SHA256 signatures and records idempotent webhook payment settlements without ever mutating <c>Appointment.Status</c>.</item>
/// </list>
/// </summary>
public sealed class OnlineCheckoutService : IOnlineCheckoutService
{
    public const int MaxIdempotencyKeyLength = 128;
    public const int MaxReturnUrlLength = 1024;
    public const string AppointmentNotFoundCode = "APPOINTMENT_NOT_FOUND";
    public const string CheckoutSessionNotFoundCode = "CHECKOUT_SESSION_NOT_FOUND";
    public const string AppointmentNotPayableCode = "APPOINTMENT_NOT_PAYABLE";
    public const string IdempotencyKeyConflictCode = "IDEMPOTENCY_KEY_CONFLICT";
    public const string InvalidWebhookSignatureCode = "INVALID_WEBHOOK_SIGNATURE";
    public const string WebhookProviderNotFoundCode = "WEBHOOK_PROVIDER_NOT_FOUND";
    public const string WebhookAmountMismatchCode = "WEBHOOK_AMOUNT_MISMATCH";
    public const string PaymentExceedsAppointmentTotalCode = "PAYMENT_EXCEEDS_TOTAL";
    public const string SandboxDisabledCode = "SANDBOX_CHECKOUT_DISABLED";
    public const string SessionNotOpenCode = "CHECKOUT_SESSION_NOT_OPEN";

    private const string AppointmentNotFoundMessage = "Appointment was not found.";
    private const string CheckoutSessionNotFoundMessage = "Checkout session was not found.";

    private readonly IOnlineCheckoutStore _store;
    private readonly IBusinessSettingsReader _settingsReader;
    private readonly IPaymentGatewayAdapter _gatewayAdapter;
    private readonly TimeProvider _timeProvider;

    public OnlineCheckoutService(
        IOnlineCheckoutStore store,
        IBusinessSettingsReader settingsReader,
        IPaymentGatewayAdapter gatewayAdapter,
        TimeProvider? timeProvider = null)
    {
        _store = store;
        _settingsReader = settingsReader;
        _gatewayAdapter = gatewayAdapter;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public static decimal CalculateRequiredDepositAmount(decimal totalAmount, int depositRatePercent)
    {
        if (totalAmount <= 0m)
        {
            return 0m;
        }

        var safeRate = Math.Clamp(depositRatePercent, 1, 99);
        var computed = Math.Round(
            totalAmount * safeRate / 100m,
            2,
            MidpointRounding.AwayFromZero);

        if (computed <= 0m)
        {
            computed = Math.Min(totalAmount, 0.01m);
        }

        return Math.Min(totalAmount, computed);
    }

    public async Task<PublicCheckoutOverviewResponse> GetCheckoutOverviewAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty || appointmentId == Guid.Empty)
        {
            throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
        }

        var context = await _store.GetPublicCheckoutContextAsync(
            businessId,
            appointmentId,
            cancellationToken);

        if (context is null)
        {
            throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
        }

        var currency = ValidateCurrencyOrThrow(context.Currency);
        var settings = await _settingsReader.GetEffectiveSettingsAsync(businessId, cancellationToken);
        var requiresDeposit = settings.BookingPolicies.RequireDeposit;
        var depositRatePercent = Math.Clamp(_gatewayAdapter.DepositRatePercent, 1, 99);

        var summary = AppointmentPaymentSummaryCalculator.Calculate(
            businessId: context.BusinessId,
            appointmentId: context.AppointmentId,
            totalAmount: context.TotalAmount,
            currency: currency,
            payments: context.Payments,
            refunds: context.Refunds);

        var requiredDeposit = CalculateRequiredDepositAmount(context.TotalAmount, depositRatePercent);

        var pendingTotal = context.Payments
            .Where(p => p.PaymentStatus == PaymentTransactionStatus.Pending)
            .Sum(p => p.Amount.Amount);

        var manualPendingReserved = context.Payments
            .Where(p =>
                p.PaymentStatus == PaymentTransactionStatus.Pending &&
                p.PaymentMethod != PaymentMethod.OnlineGateway)
            .Sum(p => p.Amount.Amount);

        var (isEligible, ineligibleReason, options) = BuildPaymentOptions(
            appointmentStatus: context.AppointmentStatus,
            totalAmount: context.TotalAmount,
            netPaidAmount: summary.NetPaidAmount.Amount,
            manualPendingReserved: manualPendingReserved,
            requiredDepositAmount: requiredDeposit,
            depositRatePercent: depositRatePercent,
            requiresDeposit: requiresDeposit,
            currency: currency);

        var nowUtc = _timeProvider.GetUtcNow();
        var activeSessionDto = context.LatestSession is not null
            ? MapSessionDto(context.LatestSession, isReplay: false, nowUtc: nowUtc)
            : null;

        var transactions = context.Payments
            .OrderByDescending(p => p.CreatedAtUtc)
            .ThenByDescending(p => p.Id)
            .Select(p => new PublicCheckoutTransactionDto(
                PaymentId: p.Id,
                Amount: p.Amount,
                PaymentType: p.PaymentType,
                PaymentMethod: p.PaymentMethod,
                PaymentStatus: p.PaymentStatus,
                PaymentProvider: p.PaymentProvider,
                ProviderReference: p.ProviderReference,
                PaidAtUtc: p.PaidAtUtc,
                CreatedAtUtc: p.CreatedAtUtc))
            .ToArray();

        return new PublicCheckoutOverviewResponse(
            BusinessId: context.BusinessId,
            BusinessName: context.BusinessName,
            BusinessTimeZoneId: context.BusinessTimeZoneId,
            AppointmentId: context.AppointmentId,
            AppointmentStatus: context.AppointmentStatus,
            StartsAtUtc: context.StartsAtUtc,
            EndsAtUtc: context.EndsAtUtc,
            CustomerName: context.CustomerFullName,
            Services: context.Services,
            RequiresDeposit: requiresDeposit,
            DepositRatePercent: depositRatePercent,
            PaymentStatus: summary.Status,
            TotalAmount: summary.TotalAmount,
            RequiredDepositAmount: new MoneyResponse(requiredDeposit, currency),
            PaidAmount: summary.PaidAmount,
            DepositPaidAmount: summary.DepositPaidAmount,
            PendingAmount: new MoneyResponse(pendingTotal, currency),
            RefundedAmount: summary.RefundedAmount,
            RemainingBalance: summary.RemainingBalance,
            IsCheckoutEligible: isEligible,
            IneligibleReason: ineligibleReason,
            PaymentOptions: options,
            GatewayProvider: _gatewayAdapter.ProviderKey,
            GatewayDisplayName: _gatewayAdapter.ProviderDisplayName,
            SandboxMode: _gatewayAdapter.IsSandboxMode,
            ActiveSession: activeSessionDto,
            RecentTransactions: transactions);
    }

    public async Task<CheckoutSessionDto> CreateCheckoutSessionAsync(
        Guid businessId,
        Guid appointmentId,
        CreateCheckoutSessionRequest request,
        string? headerIdempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty || appointmentId == Guid.Empty)
        {
            throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
        }

        var (paymentType, idempotencyKey, returnUrl) = ValidateCreateSessionRequest(
            request,
            headerIdempotencyKey);

        var settings = await _settingsReader.GetEffectiveSettingsAsync(businessId, cancellationToken);
        var requiresDeposit = settings.BookingPolicies.RequireDeposit;
        var depositRatePercent = Math.Clamp(_gatewayAdapter.DepositRatePercent, 1, 99);
        var nowUtc = _timeProvider.GetUtcNow();

        return await _store.ExecuteInTransactionAsync(async ct =>
        {
            var lockedAppointment = await _store.LockAppointmentForCheckoutAsync(
                businessId,
                appointmentId,
                ct);

            if (lockedAppointment is null)
            {
                throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
            }

            var currency = ValidateCurrencyOrThrow(lockedAppointment.Currency);

            // Idempotency key check under appointment row lock: same key returns existing session without creating duplicates.
            var existingByIdempotency = await _store.GetSessionByIdempotencyKeyAsync(
                businessId,
                appointmentId,
                idempotencyKey,
                ct);

            if (existingByIdempotency is not null)
            {
                if (existingByIdempotency.PaymentType != paymentType)
                {
                    throw new ConflictException(
                        $"Idempotency key '{idempotencyKey}' was already used with paymentType '{FormatCamelCase(existingByIdempotency.PaymentType)}'.",
                        IdempotencyKeyConflictCode);
                }

                return MapSessionDto(existingByIdempotency, isReplay: true, nowUtc: nowUtc);
            }

            if (lockedAppointment.AppointmentStatus is not (AppointmentStatus.Pending or AppointmentStatus.Confirmed))
            {
                throw new ConflictException(
                    $"Cannot initiate online checkout for a '{FormatCamelCase(lockedAppointment.AppointmentStatus)}' appointment.",
                    AppointmentNotPayableCode);
            }

            if (lockedAppointment.TotalAmount <= 0m)
            {
                throw new ConflictException(
                    "This appointment has no payable amount due.",
                    AppointmentNotPayableCode);
            }

            // Supersede any abandoned open online checkout sessions before computing Q15 remaining capacity.
            await _store.CancelOpenOnlineSessionsAsync(businessId, appointmentId, ct);

            var totals = await _store.GetReservedPaymentTotalsAsync(businessId, appointmentId, ct);
            var manualPendingReserved = await _store.GetManualPendingReservedAmountAsync(
                businessId,
                appointmentId,
                ct);

            var netSettled = Math.Max(0m, totals.GrossSucceeded - totals.RefundedSucceeded);
            var requiredDeposit = CalculateRequiredDepositAmount(
                lockedAppointment.TotalAmount,
                depositRatePercent);

            var (isEligible, ineligibleReason, options) = BuildPaymentOptions(
                appointmentStatus: lockedAppointment.AppointmentStatus,
                totalAmount: lockedAppointment.TotalAmount,
                netPaidAmount: netSettled,
                manualPendingReserved: manualPendingReserved,
                requiredDepositAmount: requiredDeposit,
                depositRatePercent: depositRatePercent,
                requiresDeposit: requiresDeposit,
                currency: currency);

            if (!isEligible)
            {
                throw new ConflictException(
                    ineligibleReason ?? "This appointment is no longer eligible for online checkout.",
                    AppointmentNotPayableCode);
            }

            var matchingOption = options.FirstOrDefault(o => o.PaymentType == paymentType);
            if (matchingOption is null)
            {
                var allowedTypes = string.Join(", ", options.Select(o => FormatCamelCase(o.PaymentType)));
                throw AppValidationException.ForField(
                    "paymentType",
                    $"Payment type '{FormatCamelCase(paymentType)}' is not available for the current appointment balance. Available options: {allowedTypes}.");
            }

            var chargeAmount = matchingOption.Amount.Amount;

            // Q15 invariant re-check under SELECT ... FOR UPDATE lock
            if (netSettled + totals.PendingReserved + chargeAmount > lockedAppointment.TotalAmount)
            {
                throw new ConflictException(
                    "Requested checkout amount exceeds the appointment's remaining payable capacity.",
                    PaymentExceedsAppointmentTotalCode);
            }

            var sessionId = Guid.NewGuid();
            var gatewaySession = _gatewayAdapter.CreateCheckoutSession(
                new GatewaySessionCreateRequest(
                    SessionId: sessionId,
                    BusinessId: businessId,
                    AppointmentId: appointmentId,
                    PaymentType: paymentType,
                    Amount: chargeAmount,
                    Currency: currency,
                    CustomerName: lockedAppointment.CustomerFullName,
                    BusinessName: lockedAppointment.BusinessName,
                    ReturnUrl: returnUrl,
                    NowUtc: nowUtc));

            var stored = await _store.CreatePendingCheckoutSessionAsync(
                new CheckoutSessionToPersist(
                    SessionId: sessionId,
                    BusinessId: businessId,
                    AppointmentId: appointmentId,
                    Provider: gatewaySession.Provider,
                    ProviderSessionId: gatewaySession.ProviderSessionId,
                    IdempotencyKey: idempotencyKey,
                    PaymentType: paymentType,
                    Amount: chargeAmount,
                    Currency: currency,
                    CheckoutUrl: gatewaySession.CheckoutUrl,
                    SessionTokenHash: gatewaySession.SessionTokenHash,
                    ExpiresAtUtc: gatewaySession.ExpiresAtUtc,
                    Notes: $"Online {FormatCamelCase(paymentType)} checkout via {gatewaySession.ProviderDisplayName}"),
                ct);

            return MapSessionDto(stored, isReplay: false, nowUtc: nowUtc);
        }, cancellationToken);
    }

    public async Task<CheckoutSessionDto> GetCheckoutSessionAsync(
        Guid businessId,
        Guid appointmentId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty || appointmentId == Guid.Empty || sessionId == Guid.Empty)
        {
            throw new NotFoundException(CheckoutSessionNotFoundMessage, CheckoutSessionNotFoundCode);
        }

        var stored = await _store.GetSessionByIdAsync(
            businessId,
            appointmentId,
            sessionId,
            cancellationToken);

        if (stored is null)
        {
            throw new NotFoundException(CheckoutSessionNotFoundMessage, CheckoutSessionNotFoundCode);
        }

        return MapSessionDto(stored, isReplay: false, nowUtc: _timeProvider.GetUtcNow());
    }

    public async Task<WebhookProcessResultResponse> ProcessWebhookAsync(
        string provider,
        string rawPayload,
        string? signatureHeader,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(provider) || !_gatewayAdapter.CanHandleProvider(provider))
        {
            throw new NotFoundException(
                "Payment webhook provider was not found.",
                WebhookProviderNotFoundCode);
        }

        var verified = _gatewayAdapter.VerifyAndParseWebhook(
            provider,
            rawPayload,
            signatureHeader);

        var nowUtc = _timeProvider.GetUtcNow();

        try
        {
            return await _store.ExecuteInTransactionAsync(async ct =>
            {
                if (await _store.WebhookEventExistsAsync(verified.Provider, verified.ProviderEventId, ct))
                {
                    var existingSession = await _store.GetSessionByProviderReferenceAsync(
                        verified.Provider,
                        verified.ProviderSessionId,
                        ct);

                    return new WebhookProcessResultResponse(
                        WebhookEventId: null,
                        Provider: verified.Provider,
                        ProviderEventId: verified.ProviderEventId,
                        EventType: verified.EventType,
                        BusinessId: existingSession?.BusinessId ?? verified.BusinessId,
                        AppointmentId: existingSession?.AppointmentId ?? verified.AppointmentId,
                        PaymentId: existingSession?.PaymentId,
                        PaymentStatus: existingSession?.PaymentStatus,
                        IsDuplicateReplay: true);
                }

                var session = await _store.GetSessionByProviderReferenceAsync(
                    verified.Provider,
                    verified.ProviderSessionId,
                    ct);

                if (session is null ||
                    session.BusinessId != verified.BusinessId ||
                    session.AppointmentId != verified.AppointmentId)
                {
                    throw new NotFoundException(
                        "Target checkout session was not found for the specified business and appointment.",
                        CheckoutSessionNotFoundCode);
                }

                // Q15 strict deterministic lock ordering: appointments FOR UPDATE -> payments FOR UPDATE
                var lockedAppointment = await _store.LockAppointmentForCheckoutAsync(
                    session.BusinessId,
                    session.AppointmentId,
                    ct);

                if (lockedAppointment is null)
                {
                    throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
                }

                var lockedPayment = await _store.LockPaymentForWebhookAsync(
                    session.BusinessId,
                    session.PaymentId,
                    ct);

                if (lockedPayment is null)
                {
                    throw new NotFoundException(CheckoutSessionNotFoundMessage, CheckoutSessionNotFoundCode);
                }

                if (verified.Amount != lockedPayment.Amount ||
                    !string.Equals(verified.Currency, lockedPayment.Currency, StringComparison.OrdinalIgnoreCase))
                {
                    throw new ConflictException(
                        "Webhook payment amount or currency does not match the recorded checkout session.",
                        WebhookAmountMismatchCode);
                }

                var resultingStatus = lockedPayment.PaymentStatus;

                switch (verified.Outcome)
                {
                    case GatewayWebhookOutcome.Succeeded:
                        if (lockedPayment.PaymentStatus != PaymentTransactionStatus.Succeeded)
                        {
                            var totals = await _store.GetReservedPaymentTotalsAsync(
                                session.BusinessId,
                                session.AppointmentId,
                                ct);

                            var netSettled = Math.Max(0m, totals.GrossSucceeded - totals.RefundedSucceeded);
                            if (netSettled + lockedPayment.Amount > lockedAppointment.TotalAmount)
                            {
                                throw new ConflictException(
                                    "Settling this payment would exceed the appointment's remaining payable balance.",
                                    PaymentExceedsAppointmentTotalCode);
                            }

                            await _store.ApplyWebhookOutcomeAsync(
                                sessionId: session.SessionId,
                                paymentId: session.PaymentId,
                                nextSessionStatus: PaymentCheckoutSessionStatus.Completed,
                                nextPaymentStatus: PaymentTransactionStatus.Succeeded,
                                paidAtUtc: verified.OccurredAtUtc,
                                completedAtUtc: verified.OccurredAtUtc,
                                cancellationToken: ct);

                            resultingStatus = PaymentTransactionStatus.Succeeded;
                        }
                        break;

                    case GatewayWebhookOutcome.Failed:
                        if (lockedPayment.PaymentStatus != PaymentTransactionStatus.Succeeded)
                        {
                            await _store.ApplyWebhookOutcomeAsync(
                                sessionId: session.SessionId,
                                paymentId: session.PaymentId,
                                nextSessionStatus: PaymentCheckoutSessionStatus.Failed,
                                nextPaymentStatus: PaymentTransactionStatus.Failed,
                                paidAtUtc: null,
                                completedAtUtc: null,
                                cancellationToken: ct);

                            resultingStatus = PaymentTransactionStatus.Failed;
                        }
                        break;

                    case GatewayWebhookOutcome.Expired:
                        if (lockedPayment.PaymentStatus == PaymentTransactionStatus.Pending)
                        {
                            await _store.ApplyWebhookOutcomeAsync(
                                sessionId: session.SessionId,
                                paymentId: session.PaymentId,
                                nextSessionStatus: PaymentCheckoutSessionStatus.Expired,
                                nextPaymentStatus: PaymentTransactionStatus.Cancelled,
                                paidAtUtc: null,
                                completedAtUtc: null,
                                cancellationToken: ct);

                            resultingStatus = PaymentTransactionStatus.Cancelled;
                        }
                        break;
                }

                var webhookId = await _store.PersistWebhookEventAsync(
                    new WebhookEventToPersist(
                        BusinessId: session.BusinessId,
                        PaymentId: session.PaymentId,
                        Provider: verified.Provider,
                        ProviderEventId: verified.ProviderEventId,
                        EventType: verified.EventType,
                        RawPayload: rawPayload,
                        ProcessingStatus: WebhookProcessingStatus.Processed,
                        FailureReason: null,
                        ReceivedAtUtc: nowUtc,
                        ProcessedAtUtc: nowUtc),
                    ct);

                return new WebhookProcessResultResponse(
                    WebhookEventId: webhookId,
                    Provider: verified.Provider,
                    ProviderEventId: verified.ProviderEventId,
                    EventType: verified.EventType,
                    BusinessId: session.BusinessId,
                    AppointmentId: session.AppointmentId,
                    PaymentId: session.PaymentId,
                    PaymentStatus: resultingStatus,
                    IsDuplicateReplay: false);
            }, cancellationToken);
        }
        catch (DuplicateWebhookEventException)
        {
            var existingSession = await _store.GetSessionByProviderReferenceAsync(
                verified.Provider,
                verified.ProviderSessionId,
                cancellationToken);

            return new WebhookProcessResultResponse(
                WebhookEventId: null,
                Provider: verified.Provider,
                ProviderEventId: verified.ProviderEventId,
                EventType: verified.EventType,
                BusinessId: existingSession?.BusinessId ?? verified.BusinessId,
                AppointmentId: existingSession?.AppointmentId ?? verified.AppointmentId,
                PaymentId: existingSession?.PaymentId,
                PaymentStatus: existingSession?.PaymentStatus,
                IsDuplicateReplay: true);
        }
    }

    public async Task<CheckoutSessionDto> CompleteSandboxSessionAsync(
        Guid businessId,
        Guid appointmentId,
        Guid sessionId,
        CompleteSandboxCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_gatewayAdapter.IsSandboxMode)
        {
            throw new NotFoundException(
                "Sandbox gateway completion is disabled.",
                SandboxDisabledCode);
        }

        if (businessId == Guid.Empty || appointmentId == Guid.Empty || sessionId == Guid.Empty)
        {
            throw new NotFoundException(CheckoutSessionNotFoundMessage, CheckoutSessionNotFoundCode);
        }

        if (request is null)
        {
            throw AppValidationException.ForField("request", "Sandbox completion payload is required.");
        }

        var errors = new ValidationErrorBuilder();
        var rawOutcome = request.Outcome?.Trim().ToLowerInvariant();
        GatewayWebhookOutcome outcome = GatewayWebhookOutcome.Succeeded;

        if (rawOutcome == "succeeded")
        {
            outcome = GatewayWebhookOutcome.Succeeded;
        }
        else if (rawOutcome == "failed")
        {
            outcome = GatewayWebhookOutcome.Failed;
        }
        else
        {
            errors.Add("outcome", "Outcome must be either 'succeeded' or 'failed'.");
        }

        if (string.IsNullOrWhiteSpace(request.ClientToken))
        {
            errors.Add("clientToken", "Checkout session clientToken is required.");
        }

        errors.ThrowIfHasErrors();

        var session = await _store.GetSessionByIdAsync(
            businessId,
            appointmentId,
            sessionId,
            cancellationToken);

        if (session is null)
        {
            throw new NotFoundException(CheckoutSessionNotFoundMessage, CheckoutSessionNotFoundCode);
        }

        if (!_gatewayAdapter.VerifyClientSessionToken(request.ClientToken, session.SessionTokenHash))
        {
            throw new ForbiddenException("Invalid checkout session capability token.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        if (session.SessionStatus != PaymentCheckoutSessionStatus.Open)
        {
            throw new ConflictException(
                $"Checkout session is already '{FormatCamelCase(session.SessionStatus)}' and cannot be completed again.",
                SessionNotOpenCode);
        }

        if (session.ExpiresAtUtc <= nowUtc)
        {
            throw new ConflictException(
                "Checkout session has expired. Please start a new payment session.",
                SessionNotOpenCode);
        }

        var signedWebhook = _gatewayAdapter.CreateSignedWebhookPayload(
            providerEventId: $"evt_{Guid.NewGuid():N}",
            outcome: outcome,
            providerSessionId: session.ProviderSessionId,
            businessId: session.BusinessId,
            appointmentId: session.AppointmentId,
            amount: session.Amount,
            currency: session.Currency,
            occurredAtUtc: nowUtc);

        await ProcessWebhookAsync(
            signedWebhook.Provider,
            signedWebhook.RawPayload,
            signedWebhook.SignatureHeader,
            cancellationToken);

        return await GetCheckoutSessionAsync(
            businessId,
            appointmentId,
            sessionId,
            cancellationToken);
    }

    private CheckoutSessionDto MapSessionDto(
        StoredCheckoutSessionRecord record,
        bool isReplay,
        DateTimeOffset nowUtc)
    {
        var effectiveSessionStatus =
            record.SessionStatus == PaymentCheckoutSessionStatus.Open && record.ExpiresAtUtc <= nowUtc
                ? PaymentCheckoutSessionStatus.Expired
                : record.SessionStatus;

        var clientToken = effectiveSessionStatus == PaymentCheckoutSessionStatus.Open
            ? _gatewayAdapter.CreateClientSessionToken(record.SessionId, record.ProviderSessionId)
            : null;

        return new CheckoutSessionDto(
            SessionId: record.SessionId,
            PaymentId: record.PaymentId,
            BusinessId: record.BusinessId,
            AppointmentId: record.AppointmentId,
            Provider: record.Provider,
            ProviderDisplayName: _gatewayAdapter.ProviderDisplayName,
            ProviderSessionId: record.ProviderSessionId,
            PaymentType: record.PaymentType,
            PaymentStatus: record.PaymentStatus,
            SessionStatus: effectiveSessionStatus,
            Amount: new MoneyResponse(record.Amount, record.Currency),
            CheckoutUrl: record.CheckoutUrl,
            ClientToken: clientToken,
            ExpiresAtUtc: record.ExpiresAtUtc,
            CompletedAtUtc: record.CompletedAtUtc,
            CreatedAtUtc: record.CreatedAtUtc,
            IsIdempotentReplay: isReplay);
    }

    private static (
        bool IsEligible,
        string? IneligibleReason,
        IReadOnlyList<CheckoutPaymentOptionDto> Options) BuildPaymentOptions(
        AppointmentStatus appointmentStatus,
        decimal totalAmount,
        decimal netPaidAmount,
        decimal manualPendingReserved,
        decimal requiredDepositAmount,
        int depositRatePercent,
        bool requiresDeposit,
        string currency)
    {
        if (appointmentStatus is not (AppointmentStatus.Pending or AppointmentStatus.Confirmed))
        {
            return (
                false,
                $"Online payments are unavailable because this appointment is {FormatCamelCase(appointmentStatus)}.",
                []);
        }

        if (totalAmount <= 0m || netPaidAmount >= totalAmount)
        {
            return (
                false,
                "This appointment is already paid in full.",
                []);
        }

        var availableOnlinePayable = Math.Max(0m, totalAmount - netPaidAmount - manualPendingReserved);
        if (availableOnlinePayable <= 0m)
        {
            return (
                false,
                "A pending manual payment already reserves the remaining balance on this appointment.",
                []);
        }

        var options = new List<CheckoutPaymentOptionDto>(2);

        if (netPaidAmount == 0m && manualPendingReserved == 0m)
        {
            if (requiredDepositAmount > 0m && requiredDepositAmount < totalAmount)
            {
                var remainingAfterDeposit = Math.Max(0m, totalAmount - requiredDepositAmount);
                options.Add(new CheckoutPaymentOptionDto(
                    PaymentType: PaymentType.Deposit,
                    Label: requiresDeposit
                        ? $"Pay Required Deposit ({depositRatePercent}%)"
                        : $"Pay Deposit ({depositRatePercent}%)",
                    Description: requiresDeposit
                        ? "Required upfront deposit to secure your booking; remaining balance is due at arrival."
                        : "Pay an upfront deposit online now and settle the remaining balance later.",
                    Amount: new MoneyResponse(requiredDepositAmount, currency),
                    RemainingAfterPayment: new MoneyResponse(remainingAfterDeposit, currency),
                    IsRecommended: requiresDeposit));
            }

            options.Add(new CheckoutPaymentOptionDto(
                PaymentType: PaymentType.Full,
                Label: "Pay Full Amount",
                Description: "Pre-pay the entire appointment total online now with zero balance left at arrival.",
                Amount: new MoneyResponse(totalAmount, currency),
                RemainingAfterPayment: new MoneyResponse(0m, currency),
                IsRecommended: !requiresDeposit || requiredDepositAmount >= totalAmount));
        }
        else
        {
            options.Add(new CheckoutPaymentOptionDto(
                PaymentType: PaymentType.Balance,
                Label: "Pay Remaining Balance",
                Description: "Settle the remaining unpaid appointment balance online.",
                Amount: new MoneyResponse(availableOnlinePayable, currency),
                RemainingAfterPayment: new MoneyResponse(0m, currency),
                IsRecommended: true));
        }

        return (true, null, options);
    }

    private static (
        PaymentType PaymentType,
        string IdempotencyKey,
        string? ReturnUrl) ValidateCreateSessionRequest(
        CreateCheckoutSessionRequest? request,
        string? headerIdempotencyKey)
    {
        if (request is null)
        {
            throw AppValidationException.ForField(
                "request",
                "Checkout session request payload is required.");
        }

        var errors = new ValidationErrorBuilder();

        if (!request.PaymentType.HasValue || !Enum.IsDefined(request.PaymentType.Value))
        {
            errors.Add("paymentType", "A valid paymentType (deposit, full, or balance) is required.");
        }

        var candidateKey = !string.IsNullOrWhiteSpace(headerIdempotencyKey)
            ? headerIdempotencyKey.Trim()
            : request.IdempotencyKey?.Trim();

        if (!string.IsNullOrEmpty(candidateKey) && candidateKey.Length > MaxIdempotencyKeyLength)
        {
            errors.Add(
                "idempotencyKey",
                $"Idempotency key must not exceed {MaxIdempotencyKeyLength} characters.");
        }

        var normalizedReturnUrl = string.IsNullOrWhiteSpace(request.ReturnUrl)
            ? null
            : request.ReturnUrl.Trim();

        if (normalizedReturnUrl is not null && normalizedReturnUrl.Length > MaxReturnUrlLength)
        {
            errors.Add(
                "returnUrl",
                $"Return URL must not exceed {MaxReturnUrlLength} characters.");
        }

        errors.ThrowIfHasErrors();

        var resolvedIdempotencyKey = string.IsNullOrEmpty(candidateKey)
            ? Guid.NewGuid().ToString("N")
            : candidateKey;

        return (request.PaymentType!.Value, resolvedIdempotencyKey, normalizedReturnUrl);
    }

    private static string ValidateCurrencyOrThrow(string rawCurrency)
    {
        var normalized = (rawCurrency ?? string.Empty).Trim().ToUpperInvariant();
        var errors = new ValidationErrorBuilder();
        errors.ValidateAllowedCurrency(normalized);
        errors.ThrowIfHasErrors();
        return normalized;
    }

    private static string FormatCamelCase<TEnum>(TEnum value)
        where TEnum : struct, Enum
    {
        var name = value.ToString();
        return string.IsNullOrEmpty(name)
            ? string.Empty
            : char.ToLowerInvariant(name[0]) + name[1..];
    }
}
