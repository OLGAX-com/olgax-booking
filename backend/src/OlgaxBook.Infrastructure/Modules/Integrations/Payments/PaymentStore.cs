using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Integrations.Payments;

/// <summary>
/// Entity Framework Core implementation of <see cref="IPaymentStore"/> (<c>M4-F04</c> / <c>T-M4F04-1</c>),
/// acquiring PostgreSQL <c>SELECT ... FOR UPDATE</c> row locks on <c>appointments</c> (<c>Q15</c>)
/// and enforcing <c>D8</c> <c>BusinessId</c> scoping across all queries and writes.
/// </summary>
public sealed class PaymentStore : IPaymentStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public PaymentStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> BusinessExistsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Businesses
            .AsNoTracking()
            .AnyAsync(b => b.Id == businessId && b.IsActive, cancellationToken);
    }

    public Task<string?> GetBusinessTimeZoneAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Businesses
            .AsNoTracking()
            .Where(b => b.Id == businessId && b.IsActive)
            .Select(b => b.TimeZone)
            .FirstOrDefaultAsync(cancellationToken);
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

    public async Task<LockedAppointmentPaymentTarget?> LockAppointmentForPaymentAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "LockAppointmentForPaymentAsync must be called inside an active database transaction.");
        }

        var lockedRows = await _dbContext.Database
            .SqlQuery<LockedAppointmentRow>($"""
                SELECT a.id AS appointment_id,
                       a.business_id,
                       a.total_amount,
                       a.currency
                FROM appointments AS a
                INNER JOIN businesses AS b ON b.id = a.business_id
                WHERE a.business_id = {businessId}
                  AND a.id = {appointmentId}
                  AND b.is_active = true
                FOR UPDATE OF a
                """)
            .ToListAsync(cancellationToken);

        var row = lockedRows.FirstOrDefault();
        if (row is null)
        {
            return null;
        }

        return new LockedAppointmentPaymentTarget(
            row.AppointmentId,
            row.BusinessId,
            row.TotalAmount,
            row.Currency.Trim());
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

    public async Task<PaymentResponse> PersistPaymentAsync(
        PaymentToPersist payment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);

        var entity = new Payment
        {
            Id = Guid.NewGuid(),
            BusinessId = payment.BusinessId,
            AppointmentId = payment.AppointmentId,
            Amount = payment.Amount,
            Currency = payment.Currency.Trim().ToUpperInvariant(),
            PaymentType = payment.PaymentType,
            PaymentMethod = payment.PaymentMethod,
            PaymentStatus = payment.PaymentStatus,
            Notes = payment.Notes,
            PaymentProvider = null,
            ProviderReference = payment.ProviderReference,
            PaidAt = payment.PaidAtUtc
        };

        _dbContext.Payments.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapToResponse(entity);
    }

    public async Task<PaymentResponse?> GetByIdAsync(
        Guid businessId,
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Payments
            .AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.BusinessId == businessId && p.Id == paymentId,
                cancellationToken);

        return entity is null ? null : MapToResponse(entity);
    }

    public async Task<PagedResponse<PaymentResponse>> ListAsync(
        PaymentListFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        IQueryable<Payment> query = _dbContext.Payments
            .AsNoTracking()
            .Where(p => p.BusinessId == filter.BusinessId);

        if (filter.AppointmentId.HasValue)
        {
            var appointmentId = filter.AppointmentId.Value;
            query = query.Where(p => p.AppointmentId == appointmentId);
        }

        if (filter.PaymentStatus.HasValue)
        {
            var status = filter.PaymentStatus.Value;
            query = query.Where(p => p.PaymentStatus == status);
        }

        if (filter.PaymentType.HasValue)
        {
            var type = filter.PaymentType.Value;
            query = query.Where(p => p.PaymentType == type);
        }

        if (filter.PaymentMethod.HasValue)
        {
            var method = filter.PaymentMethod.Value;
            query = query.Where(p => p.PaymentMethod == method);
        }

        if (filter.CreatedFromUtcInclusive.HasValue)
        {
            var fromUtc = filter.CreatedFromUtcInclusive.Value;
            query = query.Where(p => p.CreatedAt >= fromUtc);
        }

        if (filter.CreatedToUtcExclusive.HasValue)
        {
            var toUtc = filter.CreatedToUtcExclusive.Value;
            query = query.Where(p => p.CreatedAt < toUtc);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = PostgreSqlLikePattern.Contains(filter.Search);
            query = query.Where(p =>
                (p.Notes != null && EF.Functions.ILike(p.Notes, pattern, PostgreSqlLikePattern.EscapeCharacter)) ||
                (p.ProviderReference != null && EF.Functions.ILike(p.ProviderReference, pattern, PostgreSqlLikePattern.EscapeCharacter)) ||
                (p.PaymentProvider != null && EF.Functions.ILike(p.PaymentProvider, pattern, PostgreSqlLikePattern.EscapeCharacter)) ||
                EF.Functions.ILike(p.Appointment.BusinessCustomer.FullName, pattern, PostgreSqlLikePattern.EscapeCharacter) ||
                (p.Appointment.BusinessCustomer.Email != null && EF.Functions.ILike(p.Appointment.BusinessCustomer.Email, pattern, PostgreSqlLikePattern.EscapeCharacter)));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        if (totalCount == 0)
        {
            return PagedResponse<PaymentResponse>.Create([], filter.Paging, 0);
        }

        var ordered = PaymentService.PaymentSortWhitelist.Apply(query, filter.Paging);

        var entities = await ordered
            .Skip(filter.Paging.Skip)
            .Take(filter.Paging.Take)
            .ToListAsync(cancellationToken);

        var items = entities.Select(MapToResponse).ToArray();

        return PagedResponse<PaymentResponse>.Create(items, filter.Paging, totalCount);
    }

    private static PaymentResponse MapToResponse(Payment entity)
    {
        return new PaymentResponse(
            Id: entity.Id,
            BusinessId: entity.BusinessId,
            AppointmentId: entity.AppointmentId,
            Amount: new MoneyResponse(entity.Amount, entity.Currency.Trim()),
            PaymentType: entity.PaymentType,
            PaymentMethod: entity.PaymentMethod,
            PaymentStatus: entity.PaymentStatus,
            Notes: entity.Notes,
            PaymentProvider: entity.PaymentProvider,
            ProviderReference: entity.ProviderReference,
            PaidAtUtc: entity.PaidAt,
            CreatedAtUtc: entity.CreatedAt,
            UpdatedAtUtc: entity.UpdatedAt);
    }

    private sealed class LockedAppointmentRow
    {
        public Guid AppointmentId { get; init; }

        public Guid BusinessId { get; init; }

        public decimal TotalAmount { get; init; }

        public string Currency { get; init; } = string.Empty;
    }
}
