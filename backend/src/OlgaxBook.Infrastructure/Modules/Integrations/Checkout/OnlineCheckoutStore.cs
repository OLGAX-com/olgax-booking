using Microsoft.EntityFrameworkCore;

using Npgsql;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Integrations.Checkout;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Integrations.Checkout;

/// <summary>
/// Entity Framework Core persistence implementation of <see cref="IOnlineCheckoutStore"/> (<c>T-M4P01-1</c>),
/// enforcing <c>D8</c> tenant isolation, <c>Q15</c> PostgreSQL <c>SELECT ... FOR UPDATE</c> row locking,
/// and <c>uq_webhook_events_provider_event_id</c> replay deduplication.
/// </summary>
public sealed class OnlineCheckoutStore : IOnlineCheckoutStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public OnlineCheckoutStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PublicAppointmentCheckoutContext?> GetPublicCheckoutContextAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a =>
                a.BusinessId == businessId &&
                a.Id == appointmentId &&
                a.Business.IsActive)
            .Select(a => new
            {
                a.Id,
                a.BusinessId,
                BusinessName = a.Business.Name,
                BusinessTimeZone = a.Business.TimeZone,
                a.Status,
                a.StartAt,
                a.EndAt,
                CustomerFullName = a.BusinessCustomer.FullName,
                a.TotalAmount,
                a.Currency,
                Segments = a.AppointmentServices
                    .Where(s => s.BusinessId == businessId)
                    .OrderBy(s => s.SequenceOrder)
                    .Select(s => new
                    {
                        s.SequenceOrder,
                        s.ServiceNameSnapshot,
                        StaffName = s.StaffMember.FullName,
                        s.DurationMinutesSnapshot,
                        s.UnitPriceSnapshot
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (appointment is null)
        {
            return null;
        }

        var currency = appointment.Currency.Trim().ToUpperInvariant();

        var services = appointment.Segments
            .Select(s => new CheckoutServiceItemDto(
                SequenceOrder: s.SequenceOrder,
                ServiceName: s.ServiceNameSnapshot,
                StaffName: s.StaffName,
                DurationMinutes: s.DurationMinutesSnapshot,
                UnitPrice: new MoneyResponse(s.UnitPriceSnapshot, currency)))
            .ToArray();

        var paymentEntities = await _dbContext.Payments
            .AsNoTracking()
            .Where(p => p.BusinessId == businessId && p.AppointmentId == appointmentId)
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);

        var payments = paymentEntities
            .Select(p => new PaymentResponse(
                Id: p.Id,
                BusinessId: p.BusinessId,
                AppointmentId: p.AppointmentId,
                Amount: new MoneyResponse(p.Amount, p.Currency.Trim().ToUpperInvariant()),
                PaymentType: p.PaymentType,
                PaymentMethod: p.PaymentMethod,
                PaymentStatus: p.PaymentStatus,
                Notes: p.Notes,
                PaymentProvider: p.PaymentProvider,
                ProviderReference: p.ProviderReference,
                PaidAtUtc: p.PaidAt,
                CreatedAtUtc: p.CreatedAt,
                UpdatedAtUtc: p.UpdatedAt))
            .ToArray();

        var refundEntities = await _dbContext.Refunds
            .AsNoTracking()
            .Where(r =>
                r.BusinessId == businessId &&
                r.Payment.BusinessId == businessId &&
                r.Payment.AppointmentId == appointmentId)
            .OrderBy(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);

        var refunds = refundEntities
            .Select(r => new PaymentRefundSummaryDto(
                Id: r.Id,
                PaymentId: r.PaymentId,
                Amount: new MoneyResponse(r.Amount, currency),
                Status: r.Status,
                Reason: r.Reason,
                CreatedAtUtc: r.CreatedAt,
                UpdatedAtUtc: r.UpdatedAt))
            .ToArray();

        var latestSession = await _dbContext.PaymentCheckoutSessions
            .AsNoTracking()
            .Where(s => s.BusinessId == businessId && s.AppointmentId == appointmentId)
            .OrderByDescending(s => s.CreatedAt)
            .ThenByDescending(s => s.Id)
            .Select(s => new StoredCheckoutSessionRecord(
                s.Id,
                s.PaymentId,
                s.BusinessId,
                s.AppointmentId,
                s.Provider,
                s.ProviderSessionId,
                s.IdempotencyKey,
                s.PaymentType,
                s.Payment.PaymentStatus,
                s.Status,
                s.Amount,
                s.Currency.Trim().ToUpperInvariant(),
                s.CheckoutUrl,
                s.SessionTokenHash,
                s.ExpiresAt,
                s.CompletedAt,
                s.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return new PublicAppointmentCheckoutContext(
            BusinessId: appointment.BusinessId,
            BusinessName: appointment.BusinessName,
            BusinessTimeZoneId: appointment.BusinessTimeZone,
            AppointmentId: appointment.Id,
            AppointmentStatus: appointment.Status,
            StartsAtUtc: appointment.StartAt,
            EndsAtUtc: appointment.EndAt,
            CustomerFullName: appointment.CustomerFullName,
            TotalAmount: appointment.TotalAmount,
            Currency: currency,
            Services: services,
            Payments: payments,
            Refunds: refunds,
            LatestSession: latestSession);
    }

    public async Task<StoredCheckoutSessionRecord?> GetSessionByIdAsync(
        Guid businessId,
        Guid appointmentId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.PaymentCheckoutSessions
            .AsNoTracking()
            .Where(s =>
                s.BusinessId == businessId &&
                s.AppointmentId == appointmentId &&
                s.Id == sessionId &&
                s.Business.IsActive)
            .Select(s => new StoredCheckoutSessionRecord(
                s.Id,
                s.PaymentId,
                s.BusinessId,
                s.AppointmentId,
                s.Provider,
                s.ProviderSessionId,
                s.IdempotencyKey,
                s.PaymentType,
                s.Payment.PaymentStatus,
                s.Status,
                s.Amount,
                s.Currency.Trim().ToUpperInvariant(),
                s.CheckoutUrl,
                s.SessionTokenHash,
                s.ExpiresAt,
                s.CompletedAt,
                s.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<StoredCheckoutSessionRecord?> GetSessionByIdempotencyKeyAsync(
        Guid businessId,
        Guid appointmentId,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.PaymentCheckoutSessions
            .AsNoTracking()
            .Where(s =>
                s.BusinessId == businessId &&
                s.AppointmentId == appointmentId &&
                s.IdempotencyKey == idempotencyKey)
            .Select(s => new StoredCheckoutSessionRecord(
                s.Id,
                s.PaymentId,
                s.BusinessId,
                s.AppointmentId,
                s.Provider,
                s.ProviderSessionId,
                s.IdempotencyKey,
                s.PaymentType,
                s.Payment.PaymentStatus,
                s.Status,
                s.Amount,
                s.Currency.Trim().ToUpperInvariant(),
                s.CheckoutUrl,
                s.SessionTokenHash,
                s.ExpiresAt,
                s.CompletedAt,
                s.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<StoredCheckoutSessionRecord?> GetSessionByProviderReferenceAsync(
        string provider,
        string providerSessionId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.PaymentCheckoutSessions
            .AsNoTracking()
            .Where(s =>
                s.Provider == provider &&
                s.ProviderSessionId == providerSessionId)
            .Select(s => new StoredCheckoutSessionRecord(
                s.Id,
                s.PaymentId,
                s.BusinessId,
                s.AppointmentId,
                s.Provider,
                s.ProviderSessionId,
                s.IdempotencyKey,
                s.PaymentType,
                s.Payment.PaymentStatus,
                s.Status,
                s.Amount,
                s.Currency.Trim().ToUpperInvariant(),
                s.CheckoutUrl,
                s.SessionTokenHash,
                s.ExpiresAt,
                s.CompletedAt,
                s.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> WebhookEventExistsAsync(
        string provider,
        string providerEventId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.WebhookEvents
            .AsNoTracking()
            .AnyAsync(
                w => w.Provider == provider && w.ProviderEventId == providerEventId,
                cancellationToken);
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        try
        {
            if (_dbContext.Database.CurrentTransaction is not null)
            {
                return await action(cancellationToken);
            }

            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            var result = await action(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateException ex) when (IsWebhookUniqueViolation(ex))
        {
            _dbContext.ChangeTracker.Clear();
            throw new DuplicateWebhookEventException(
                "Webhook event was already persisted by a concurrent delivery.",
                ex);
        }
    }

    public async Task<LockedCheckoutAppointmentTarget?> LockAppointmentForCheckoutAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "LockAppointmentForCheckoutAsync must be called inside an active database transaction.");
        }

        var lockedIds = await _dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT a.id AS "Value"
                FROM appointments AS a
                INNER JOIN businesses AS b ON b.id = a.business_id
                WHERE a.business_id = {businessId}
                  AND a.id = {appointmentId}
                  AND b.is_active = true
                FOR UPDATE OF a
                """)
            .ToListAsync(cancellationToken);

        if (lockedIds.Count == 0)
        {
            return null;
        }

        var appointment = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.BusinessId == businessId && a.Id == appointmentId)
            .Select(a => new
            {
                a.Id,
                a.BusinessId,
                BusinessName = a.Business.Name,
                a.Status,
                a.TotalAmount,
                a.Currency,
                CustomerFullName = a.BusinessCustomer.FullName
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (appointment is null)
        {
            return null;
        }

        return new LockedCheckoutAppointmentTarget(
            AppointmentId: appointment.Id,
            BusinessId: appointment.BusinessId,
            BusinessName: appointment.BusinessName,
            AppointmentStatus: appointment.Status,
            TotalAmount: appointment.TotalAmount,
            Currency: appointment.Currency.Trim().ToUpperInvariant(),
            CustomerFullName: appointment.CustomerFullName);
    }

    public async Task<LockedPaymentForWebhook?> LockPaymentForWebhookAsync(
        Guid businessId,
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "LockPaymentForWebhookAsync must be called inside an active database transaction.");
        }

        var lockedIds = await _dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT p.id AS "Value"
                FROM payments AS p
                WHERE p.business_id = {businessId}
                  AND p.id = {paymentId}
                FOR UPDATE OF p
                """)
            .ToListAsync(cancellationToken);

        if (lockedIds.Count == 0)
        {
            return null;
        }

        var payment = await _dbContext.Payments
            .AsNoTracking()
            .Where(p => p.BusinessId == businessId && p.Id == paymentId)
            .Select(p => new
            {
                p.Id,
                p.BusinessId,
                p.AppointmentId,
                p.Amount,
                p.Currency,
                p.PaymentType,
                p.PaymentStatus
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (payment is null)
        {
            return null;
        }

        return new LockedPaymentForWebhook(
            PaymentId: payment.Id,
            BusinessId: payment.BusinessId,
            AppointmentId: payment.AppointmentId,
            Amount: payment.Amount,
            Currency: payment.Currency.Trim().ToUpperInvariant(),
            PaymentType: payment.PaymentType,
            PaymentStatus: payment.PaymentStatus);
    }

    public async Task<int> CancelOpenOnlineSessionsAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        var openSessions = await _dbContext.PaymentCheckoutSessions
            .Include(s => s.Payment)
            .Where(s =>
                s.BusinessId == businessId &&
                s.AppointmentId == appointmentId &&
                s.Status == PaymentCheckoutSessionStatus.Open)
            .ToListAsync(cancellationToken);

        if (openSessions.Count == 0)
        {
            return 0;
        }

        foreach (var session in openSessions)
        {
            session.Status = PaymentCheckoutSessionStatus.Cancelled;
            if (session.Payment.PaymentMethod == PaymentMethod.OnlineGateway &&
                session.Payment.PaymentStatus == PaymentTransactionStatus.Pending)
            {
                session.Payment.PaymentStatus = PaymentTransactionStatus.Cancelled;
                session.Payment.PaidAt = null;
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return openSessions.Count;
    }

    public async Task<ReservedPaymentTotals> GetReservedPaymentTotalsAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        var grossSucceeded = await _dbContext.Payments
            .AsNoTracking()
            .Where(p =>
                p.BusinessId == businessId &&
                p.AppointmentId == appointmentId &&
                p.PaymentStatus == PaymentTransactionStatus.Succeeded)
            .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;

        var refundedSucceeded = await _dbContext.Refunds
            .AsNoTracking()
            .Where(r =>
                r.BusinessId == businessId &&
                r.Payment.AppointmentId == appointmentId &&
                r.Status == RefundStatus.Succeeded)
            .SumAsync(r => (decimal?)r.Amount, cancellationToken) ?? 0m;

        var pendingReserved = await _dbContext.Payments
            .AsNoTracking()
            .Where(p =>
                p.BusinessId == businessId &&
                p.AppointmentId == appointmentId &&
                p.PaymentStatus == PaymentTransactionStatus.Pending)
            .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;

        return new ReservedPaymentTotals(
            GrossSucceeded: grossSucceeded,
            RefundedSucceeded: refundedSucceeded,
            PendingReserved: pendingReserved);
    }

    public async Task<decimal> GetManualPendingReservedAmountAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Payments
            .AsNoTracking()
            .Where(p =>
                p.BusinessId == businessId &&
                p.AppointmentId == appointmentId &&
                p.PaymentStatus == PaymentTransactionStatus.Pending &&
                p.PaymentMethod != PaymentMethod.OnlineGateway)
            .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;
    }

    public async Task<StoredCheckoutSessionRecord> CreatePendingCheckoutSessionAsync(
        CheckoutSessionToPersist session,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);

        var normalizedCurrency = session.Currency.Trim().ToUpperInvariant();

        var paymentEntity = new Payment
        {
            Id = Guid.NewGuid(),
            BusinessId = session.BusinessId,
            AppointmentId = session.AppointmentId,
            Amount = session.Amount,
            Currency = normalizedCurrency,
            PaymentType = session.PaymentType,
            PaymentMethod = PaymentMethod.OnlineGateway,
            PaymentStatus = PaymentTransactionStatus.Pending,
            Notes = session.Notes,
            PaymentProvider = session.Provider,
            ProviderReference = session.ProviderSessionId,
            PaidAt = null
        };

        var sessionEntity = new PaymentCheckoutSession
        {
            Id = session.SessionId,
            BusinessId = session.BusinessId,
            AppointmentId = session.AppointmentId,
            PaymentId = paymentEntity.Id,
            Provider = session.Provider,
            ProviderSessionId = session.ProviderSessionId,
            IdempotencyKey = session.IdempotencyKey,
            PaymentType = session.PaymentType,
            Amount = session.Amount,
            Currency = normalizedCurrency,
            Status = PaymentCheckoutSessionStatus.Open,
            CheckoutUrl = session.CheckoutUrl,
            SessionTokenHash = session.SessionTokenHash,
            ExpiresAt = session.ExpiresAtUtc.ToUniversalTime(),
            CompletedAt = null
        };

        _dbContext.Payments.Add(paymentEntity);
        _dbContext.PaymentCheckoutSessions.Add(sessionEntity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new StoredCheckoutSessionRecord(
            SessionId: sessionEntity.Id,
            PaymentId: paymentEntity.Id,
            BusinessId: sessionEntity.BusinessId,
            AppointmentId: sessionEntity.AppointmentId,
            Provider: sessionEntity.Provider,
            ProviderSessionId: sessionEntity.ProviderSessionId,
            IdempotencyKey: sessionEntity.IdempotencyKey,
            PaymentType: sessionEntity.PaymentType,
            PaymentStatus: paymentEntity.PaymentStatus,
            SessionStatus: sessionEntity.Status,
            Amount: sessionEntity.Amount,
            Currency: normalizedCurrency,
            CheckoutUrl: sessionEntity.CheckoutUrl,
            SessionTokenHash: sessionEntity.SessionTokenHash,
            ExpiresAtUtc: sessionEntity.ExpiresAt,
            CompletedAtUtc: sessionEntity.CompletedAt,
            CreatedAtUtc: sessionEntity.CreatedAt);
    }

    public async Task ApplyWebhookOutcomeAsync(
        Guid sessionId,
        Guid paymentId,
        PaymentCheckoutSessionStatus nextSessionStatus,
        PaymentTransactionStatus nextPaymentStatus,
        DateTimeOffset? paidAtUtc,
        DateTimeOffset? completedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var sessionEntity = await _dbContext.PaymentCheckoutSessions
            .SingleAsync(s => s.Id == sessionId, cancellationToken);

        var paymentEntity = await _dbContext.Payments
            .SingleAsync(p => p.Id == paymentId, cancellationToken);

        sessionEntity.Status = nextSessionStatus;
        sessionEntity.CompletedAt = completedAtUtc?.ToUniversalTime();

        paymentEntity.PaymentStatus = nextPaymentStatus;
        paymentEntity.PaidAt = nextPaymentStatus == PaymentTransactionStatus.Succeeded
            ? paidAtUtc?.ToUniversalTime()
            : null;

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid> PersistWebhookEventAsync(
        WebhookEventToPersist webhookEvent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(webhookEvent);

        var entity = new WebhookEvent
        {
            Id = Guid.NewGuid(),
            BusinessId = webhookEvent.BusinessId,
            PaymentId = webhookEvent.PaymentId,
            Provider = webhookEvent.Provider,
            ProviderEventId = webhookEvent.ProviderEventId,
            EventType = webhookEvent.EventType,
            Payload = webhookEvent.RawPayload,
            ProcessingStatus = webhookEvent.ProcessingStatus,
            FailureReason = webhookEvent.FailureReason,
            ReceivedAt = webhookEvent.ReceivedAtUtc.ToUniversalTime(),
            ProcessedAt = webhookEvent.ProcessedAtUtc?.ToUniversalTime()
        };

        _dbContext.WebhookEvents.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }

    private static bool IsWebhookUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException pgEx &&
               pgEx.SqlState == PostgresErrorCodes.UniqueViolation &&
               string.Equals(
                   pgEx.ConstraintName,
                   "uq_webhook_events_provider_event_id",
                   StringComparison.OrdinalIgnoreCase);
    }
}
