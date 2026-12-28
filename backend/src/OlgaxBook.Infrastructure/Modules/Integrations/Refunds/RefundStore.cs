using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Integrations.Refunds;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Integrations.Refunds;

/// <summary>
/// Entity Framework Core implementation of <see cref="IRefundStore"/> (<c>M4-F06</c> / <c>T-M4F06-1</c>),
/// acquiring single-level PostgreSQL <c>SELECT ... FOR UPDATE</c> row locks on <c>payments</c> (<c>D9</c>, §12)
/// and enforcing <c>D8</c> <c>BusinessId</c> scoping across all queries and writes.
/// </summary>
public sealed class RefundStore : IRefundStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public RefundStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_dbContext.Database.CurrentTransaction is not null)
        {
            return await action(cancellationToken);
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var result = await action(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<LockedPaymentRefundTarget?> LockPaymentForRefundAsync(
        Guid businessId,
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "LockPaymentForRefundAsync must be called inside an active database transaction.");
        }

        var lockedIds = await _dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT p.id AS "Value"
                FROM payments AS p
                INNER JOIN businesses AS b ON b.id = p.business_id
                WHERE p.business_id = {businessId}
                  AND p.id = {paymentId}
                  AND b.is_active = true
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
                p.PaymentStatus
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (payment is null)
        {
            return null;
        }

        return new LockedPaymentRefundTarget(
            PaymentId: payment.Id,
            BusinessId: payment.BusinessId,
            AppointmentId: payment.AppointmentId,
            CapturedAmount: payment.Amount,
            Currency: payment.Currency.Trim().ToUpperInvariant(),
            PaymentStatus: payment.PaymentStatus);
    }

    public async Task<ReservedRefundTotals> GetReservedRefundTotalsAsync(
        Guid businessId,
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var succeededRefunds = await _dbContext.Refunds
            .AsNoTracking()
            .Where(r =>
                r.BusinessId == businessId &&
                r.PaymentId == paymentId &&
                r.Status == RefundStatus.Succeeded)
            .SumAsync(r => (decimal?)r.Amount, cancellationToken) ?? 0m;

        var pendingRefunds = await _dbContext.Refunds
            .AsNoTracking()
            .Where(r =>
                r.BusinessId == businessId &&
                r.PaymentId == paymentId &&
                r.Status == RefundStatus.Pending)
            .SumAsync(r => (decimal?)r.Amount, cancellationToken) ?? 0m;

        return new ReservedRefundTotals(
            SucceededRefunds: succeededRefunds,
            PendingRefunds: pendingRefunds);
    }

    public async Task<RefundResponse> PersistRefundAsync(
        RefundToPersist refund,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(refund);

        var currency = refund.Currency.Trim().ToUpperInvariant();

        var entity = new Refund
        {
            Id = Guid.NewGuid(),
            BusinessId = refund.BusinessId,
            PaymentId = refund.PaymentId,
            Amount = refund.Amount,
            Reason = refund.Reason,
            Status = refund.Status
        };

        _dbContext.Refunds.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new RefundResponse(
            Id: entity.Id,
            BusinessId: entity.BusinessId,
            PaymentId: entity.PaymentId,
            AppointmentId: refund.AppointmentId,
            Amount: new MoneyResponse(entity.Amount, currency),
            Status: entity.Status,
            Reason: entity.Reason,
            CreatedAtUtc: entity.CreatedAt,
            UpdatedAtUtc: entity.UpdatedAt);
    }
}
