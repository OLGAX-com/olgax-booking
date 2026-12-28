using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Infrastructure.Persistence;
using StaffServiceEntity = OlgaxBook.Domain.Modules.ResourceManagement.Entities.StaffService;

namespace OlgaxBook.Infrastructure.Modules.ResourceManagement.StaffServices;

/// <summary>
/// EF Core persistence store for transactional, tenant-scoped <see cref="StaffServiceEntity"/> assignments (<c>M3-F04</c>).
/// </summary>
public sealed class StaffServiceAssignmentStore : IStaffServiceAssignmentStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public StaffServiceAssignmentStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<StaffServicesResponse?> GetAssignedServicesAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        var staffExists = await _dbContext.StaffMembers
            .AsNoTracking()
            .AnyAsync(s => s.BusinessId == businessId && s.Id == staffMemberId, cancellationToken);

        if (!staffExists)
        {
            return null;
        }

        return await LoadAssignedServicesAsync(businessId, staffMemberId, cancellationToken);
    }

    public async Task<ReplaceStaffServicesStoreResult> ReplaceAssignedServicesAsync(
        Guid businessId,
        Guid staffMemberId,
        IReadOnlyList<Guid> distinctServiceIds,
        CancellationToken cancellationToken = default)
    {
        var staffExists = await _dbContext.StaffMembers
            .AsNoTracking()
            .AnyAsync(s => s.BusinessId == businessId && s.Id == staffMemberId, cancellationToken);

        if (!staffExists)
        {
            return new ReplaceStaffServicesStoreResult(StaffFound: false, [], null);
        }

        if (distinctServiceIds.Count > 0)
        {
            var validServiceIds = await _dbContext.Services
                .AsNoTracking()
                .Where(service => service.BusinessId == businessId && distinctServiceIds.Contains(service.Id))
                .Select(service => service.Id)
                .ToListAsync(cancellationToken);

            var invalidIds = distinctServiceIds.Except(validServiceIds).ToList();
            if (invalidIds.Count > 0)
            {
                return new ReplaceStaffServicesStoreResult(StaffFound: true, invalidIds, null);
            }
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var lockedStaffIds = await _dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT id AS "Value"
                FROM staff_members
                WHERE business_id = {businessId} AND id = {staffMemberId}
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken);

        if (lockedStaffIds.Count == 0)
        {
            return new ReplaceStaffServicesStoreResult(StaffFound: false, [], null);
        }

        var existingAssignments = await _dbContext.StaffServices
            .Where(ss => ss.BusinessId == businessId && ss.StaffMemberId == staffMemberId)
            .ToListAsync(cancellationToken);

        var targetSet = distinctServiceIds.ToHashSet();

        foreach (var existing in existingAssignments)
        {
            if (!targetSet.Contains(existing.ServiceId))
            {
                _dbContext.StaffServices.Remove(existing);
            }
        }

        var existingIdSet = existingAssignments.Select(ss => ss.ServiceId).ToHashSet();
        var nowUtc = DateTimeOffset.UtcNow;

        foreach (var serviceId in distinctServiceIds)
        {
            if (!existingIdSet.Contains(serviceId))
            {
                _dbContext.StaffServices.Add(new StaffServiceEntity
                {
                    BusinessId = businessId,
                    StaffMemberId = staffMemberId,
                    ServiceId = serviceId,
                    CreatedAt = nowUtc
                });
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var updated = await LoadAssignedServicesAsync(businessId, staffMemberId, cancellationToken);
        return new ReplaceStaffServicesStoreResult(StaffFound: true, [], updated);
    }

    private async Task<StaffServicesResponse> LoadAssignedServicesAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken)
    {
        var rows = await _dbContext.StaffServices
            .AsNoTracking()
            .Where(ss => ss.BusinessId == businessId && ss.StaffMemberId == staffMemberId)
            .OrderBy(ss => ss.Service.Name)
            .ThenBy(ss => ss.ServiceId)
            .Select(ss => new
            {
                ss.ServiceId,
                ss.Service.Name,
                ss.Service.DurationMinutes,
                ss.Service.Price,
                ss.Business.Currency,
                ss.Service.IsActive,
                ss.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row => new AssignedServiceResponse(
                row.ServiceId,
                row.Name,
                row.DurationMinutes,
                new MoneyResponse(
                    row.Price,
                    string.IsNullOrWhiteSpace(row.Currency)
                        ? CommonValidationRules.MvpCurrencyCode
                        : row.Currency),
                row.IsActive,
                row.CreatedAt))
            .ToList();

        return new StaffServicesResponse(staffMemberId, items);
    }
}
