using Microsoft.EntityFrameworkCore;

using Npgsql;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.ResourceManagement.Services;

/// <summary>
/// EF Core persistence store for tenant-scoped <see cref="Service"/> catalog management
/// and public active catalog queries (<c>M3-F01</c>).
/// </summary>
public sealed class ServiceCatalogStore : IServiceCatalogStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public ServiceCatalogStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResponse<ServiceResponse>> ListAsync(
        Guid businessId,
        ListServicesQuery query,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = _dbContext.Services
            .AsNoTracking()
            .Where(service => service.BusinessId == businessId);

        if (query.IsActive.HasValue)
        {
            var isActive = query.IsActive.Value;
            baseQuery = baseQuery.Where(service => service.IsActive == isActive);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim()}%";
            baseQuery = baseQuery.Where(service =>
                EF.Functions.ILike(service.Name, pattern)
                || (service.Description != null && EF.Functions.ILike(service.Description, pattern)));
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var sortedQuery = ServiceCatalogService.ServiceSortWhitelist.Apply(baseQuery, query);

        var rows = await sortedQuery
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(service => new
            {
                service.Id,
                service.BusinessId,
                service.Name,
                service.Description,
                service.DurationMinutes,
                service.Price,
                service.Business.Currency,
                service.IsActive,
                service.CreatedAt,
                service.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row => new ServiceResponse(
                row.Id,
                row.BusinessId,
                row.Name,
                row.Description,
                row.DurationMinutes,
                new MoneyResponse(row.Price, ResolveCurrency(row.Currency)),
                row.IsActive,
                row.CreatedAt,
                row.UpdatedAt))
            .ToList();

        return PagedResponse<ServiceResponse>.Create(items, query, totalCount);
    }

    public async Task<ServiceResponse?> GetByIdAsync(
        Guid businessId,
        Guid serviceId,
        CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Services
            .AsNoTracking()
            .Where(service => service.BusinessId == businessId && service.Id == serviceId)
            .Select(service => new
            {
                service.Id,
                service.BusinessId,
                service.Name,
                service.Description,
                service.DurationMinutes,
                service.Price,
                service.Business.Currency,
                service.IsActive,
                service.CreatedAt,
                service.UpdatedAt
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        return new ServiceResponse(
            row.Id,
            row.BusinessId,
            row.Name,
            row.Description,
            row.DurationMinutes,
            new MoneyResponse(row.Price, ResolveCurrency(row.Currency)),
            row.IsActive,
            row.CreatedAt,
            row.UpdatedAt);
    }

    public async Task<ServiceResponse?> CreateAsync(
        Guid businessId,
        string name,
        string? description,
        int durationMinutes,
        decimal price,
        CancellationToken cancellationToken = default)
    {
        var currency = await _dbContext.Businesses
            .AsNoTracking()
            .Where(business => business.Id == businessId)
            .Select(business => business.Currency)
            .SingleOrDefaultAsync(cancellationToken);

        if (currency is null)
        {
            return null;
        }

        var service = new Service
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            Name = name,
            Description = description,
            DurationMinutes = durationMinutes,
            Price = price,
            IsActive = true
        };

        _dbContext.Services.Add(service);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ToResponse(service, currency);
    }

    public async Task<ServiceResponse?> UpdateAsync(
        Guid businessId,
        Guid serviceId,
        string name,
        string? description,
        int durationMinutes,
        decimal price,
        CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Services
            .Where(service => service.BusinessId == businessId && service.Id == serviceId)
            .Select(service => new { Service = service, service.Business.Currency })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        row.Service.Name = name;
        row.Service.Description = description;
        row.Service.DurationMinutes = durationMinutes;
        row.Service.Price = price;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return ToResponse(row.Service, row.Currency);
    }

    public async Task<ServiceResponse?> UpdateStatusAsync(
        Guid businessId,
        Guid serviceId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Services
            .Where(service => service.BusinessId == businessId && service.Id == serviceId)
            .Select(service => new { Service = service, service.Business.Currency })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        row.Service.IsActive = isActive;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ToResponse(row.Service, row.Currency);
    }

    public async Task<DeleteServiceOutcome> DeleteOrDeactivateAsync(
        Guid businessId,
        Guid serviceId,
        CancellationToken cancellationToken = default)
    {
        var service = await _dbContext.Services
            .SingleOrDefaultAsync(
                s => s.BusinessId == businessId && s.Id == serviceId,
                cancellationToken);

        if (service is null)
        {
            return DeleteServiceOutcome.NotFound;
        }

        var isReferenced =
            await _dbContext.AppointmentServices
                .AsNoTracking()
                .AnyAsync(a => a.BusinessId == businessId && a.ServiceId == serviceId, cancellationToken)
            || await _dbContext.StaffServices
                .AsNoTracking()
                .AnyAsync(ss => ss.BusinessId == businessId && ss.ServiceId == serviceId, cancellationToken);

        if (isReferenced)
        {
            service.IsActive = false;
            await _dbContext.SaveChangesAsync(cancellationToken);
            return DeleteServiceOutcome.SoftDeactivated;
        }

        _dbContext.Services.Remove(service);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return DeleteServiceOutcome.HardDeleted;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            // Fallback if a concurrent appointment/staff reference was committed mid-request.
            _dbContext.Entry(service).State = EntityState.Unchanged;
            service.IsActive = false;
            await _dbContext.SaveChangesAsync(cancellationToken);
            return DeleteServiceOutcome.SoftDeactivated;
        }
    }

    public async Task<IReadOnlyList<PublicServiceResponse>?> ListPublicActiveAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        var currency = await _dbContext.Businesses
            .AsNoTracking()
            .Where(business => business.Id == businessId && business.IsActive)
            .Select(business => business.Currency)
            .SingleOrDefaultAsync(cancellationToken);

        if (currency is null)
        {
            return null;
        }

        var resolvedCurrency = ResolveCurrency(currency);

        var rows = await _dbContext.Services
            .AsNoTracking()
            .Where(service => service.BusinessId == businessId && service.IsActive)
            .OrderBy(service => service.Name)
            .ThenBy(service => service.Id)
            .Select(service => new
            {
                service.Id,
                service.Name,
                service.Description,
                service.DurationMinutes,
                service.Price
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new PublicServiceResponse(
                row.Id,
                row.Name,
                row.Description,
                row.DurationMinutes,
                new MoneyResponse(row.Price, resolvedCurrency)))
            .ToList();
    }

    private static ServiceResponse ToResponse(Service service, string? currency)
        => new(
            service.Id,
            service.BusinessId,
            service.Name,
            service.Description,
            service.DurationMinutes,
            new MoneyResponse(service.Price, ResolveCurrency(currency)),
            service.IsActive,
            service.CreatedAt,
            service.UpdatedAt);

    private static string ResolveCurrency(string? currency)
        => string.IsNullOrWhiteSpace(currency) ? CommonValidationRules.MvpCurrencyCode : currency;
}
