using Microsoft.EntityFrameworkCore;

using Npgsql;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.ResourceManagement.Customers;

/// <summary>
/// EF Core persistence store for tenant-scoped <see cref="BusinessCustomer"/> operations.
/// Every query and mutation filters strictly by <c>BusinessId</c> (per <c>D8</c>).
/// </summary>
public sealed class BusinessCustomerStore : IBusinessCustomerStore
{
    private const string DuplicateEmailMessage =
        "A customer with this email address already exists in this business.";

    private const string DuplicateEmailErrorCode = "CUSTOMER_EMAIL_ALREADY_EXISTS";

    private readonly OlgaxBookDbContext _dbContext;

    public BusinessCustomerStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResponse<BusinessCustomerResponse>> ListAsync(
        Guid businessId,
        ListCustomersQuery query,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = _dbContext.BusinessCustomers
            .AsNoTracking()
            .Where(customer => customer.BusinessId == businessId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = PostgreSqlLikePattern.Contains(query.Search);
            baseQuery = baseQuery.Where(customer =>
                EF.Functions.ILike(customer.FullName, pattern, PostgreSqlLikePattern.EscapeCharacter)
                || (customer.Email != null && EF.Functions.ILike(customer.Email, pattern, PostgreSqlLikePattern.EscapeCharacter))
                || (customer.Phone != null && EF.Functions.ILike(customer.Phone, pattern, PostgreSqlLikePattern.EscapeCharacter)));
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        if (totalCount == 0)
        {
            return PagedResponse<BusinessCustomerResponse>.Create([], query, 0);
        }

        var sortedQuery = BusinessCustomerService.CustomerSortWhitelist.Apply(baseQuery, query);

        var items = await sortedQuery
            .Skip(query.Skip)
            .Take(query.Take)
            .Select(customer => new BusinessCustomerResponse(
                customer.Id,
                customer.BusinessId,
                customer.UserId,
                customer.FullName,
                customer.Email,
                customer.Phone,
                customer.Notes,
                customer.CreatedAt,
                customer.UpdatedAt))
            .ToListAsync(cancellationToken);

        return PagedResponse<BusinessCustomerResponse>.Create(
            items,
            query,
            totalCount);
    }

    public Task<BusinessCustomerResponse?> GetByIdAsync(
        Guid businessId,
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.BusinessCustomers
            .AsNoTracking()
            .Where(customer => customer.BusinessId == businessId && customer.Id == customerId)
            .Select(customer => new BusinessCustomerResponse(
                customer.Id,
                customer.BusinessId,
                customer.UserId,
                customer.FullName,
                customer.Email,
                customer.Phone,
                customer.Notes,
                customer.CreatedAt,
                customer.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<BusinessCustomerResponse?> FindByNormalizedEmailAsync(
        Guid businessId,
        string normalizedEmail,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.BusinessCustomers
            .AsNoTracking()
            .Where(customer =>
                customer.BusinessId == businessId
                && customer.NormalizedEmail == normalizedEmail)
            .Select(customer => new BusinessCustomerResponse(
                customer.Id,
                customer.BusinessId,
                customer.UserId,
                customer.FullName,
                customer.Email,
                customer.Phone,
                customer.Notes,
                customer.CreatedAt,
                customer.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<BusinessCustomerResponse> CreateAsync(
        Guid businessId,
        string fullName,
        string? email,
        string? normalizedEmail,
        string? phone,
        string? notes,
        CancellationToken cancellationToken = default)
        => CreateAsync(businessId, fullName, email, normalizedEmail, phone, notes, userId: null, cancellationToken);

    public async Task<BusinessCustomerResponse> CreateAsync(
        Guid businessId,
        string fullName,
        string? email,
        string? normalizedEmail,
        string? phone,
        string? notes,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        if (normalizedEmail is not null)
        {
            var exists = await _dbContext.BusinessCustomers
                .AsNoTracking()
                .AnyAsync(
                    customer =>
                        customer.BusinessId == businessId
                        && customer.NormalizedEmail == normalizedEmail,
                    cancellationToken);

            if (exists)
            {
                throw new ConflictException(DuplicateEmailMessage, DuplicateEmailErrorCode);
            }
        }

        Guid? effectiveUserId = null;
        if (userId.HasValue)
        {
            var userAlreadyLinked = await _dbContext.BusinessCustomers
                .AsNoTracking()
                .AnyAsync(
                    customer =>
                        customer.BusinessId == businessId
                        && customer.UserId == userId.Value,
                    cancellationToken);

            if (!userAlreadyLinked)
            {
                effectiveUserId = userId.Value;
            }
        }

        var customer = new BusinessCustomer
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            UserId = effectiveUserId,
            FullName = fullName,
            Email = email,
            NormalizedEmail = normalizedEmail,
            Phone = phone,
            Notes = notes
        };

        _dbContext.BusinessCustomers.Add(customer);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException(DuplicateEmailMessage, ex, DuplicateEmailErrorCode);
        }

        return ToResponse(customer);
    }

    public async Task<BusinessCustomerResponse?> LinkUserIfUnlinkedAsync(
        Guid businessId,
        Guid customerId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var userLinkedElsewhere = await _dbContext.BusinessCustomers
            .AsNoTracking()
            .AnyAsync(
                c => c.BusinessId == businessId && c.UserId == userId && c.Id != customerId,
                cancellationToken);

        if (userLinkedElsewhere)
        {
            return null;
        }

        var customer = await _dbContext.BusinessCustomers
            .SingleOrDefaultAsync(
                c => c.BusinessId == businessId && c.Id == customerId,
                cancellationToken);

        if (customer is null || customer.UserId is not null)
        {
            return customer is null ? null : ToResponse(customer);
        }

        customer.UserId = userId;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A concurrent request linked this user/customer; leave the record untouched.
            await _dbContext.Entry(customer).ReloadAsync(cancellationToken);
            return ToResponse(customer);
        }

        return ToResponse(customer);
    }

    public async Task<BusinessCustomerResponse?> UpdateAsync(
        Guid businessId,
        Guid customerId,
        string fullName,
        string? email,
        string? normalizedEmail,
        string? phone,
        string? notes,
        CancellationToken cancellationToken = default)
    {
        var customer = await _dbContext.BusinessCustomers
            .SingleOrDefaultAsync(
                c => c.BusinessId == businessId && c.Id == customerId,
                cancellationToken);

        if (customer is null)
        {
            return null;
        }

        if (normalizedEmail is not null)
        {
            var duplicateExists = await _dbContext.BusinessCustomers
                .AsNoTracking()
                .AnyAsync(
                    c => c.BusinessId == businessId
                        && c.Id != customerId
                        && c.NormalizedEmail == normalizedEmail,
                    cancellationToken);

            if (duplicateExists)
            {
                throw new ConflictException(DuplicateEmailMessage, DuplicateEmailErrorCode);
            }
        }

        customer.FullName = fullName;
        customer.Email = email;
        customer.NormalizedEmail = normalizedEmail;
        customer.Phone = phone;
        customer.Notes = notes;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException(DuplicateEmailMessage, ex, DuplicateEmailErrorCode);
        }

        return ToResponse(customer);
    }

    private static BusinessCustomerResponse ToResponse(BusinessCustomer customer)
        => new(
            customer.Id,
            customer.BusinessId,
            customer.UserId,
            customer.FullName,
            customer.Email,
            customer.Phone,
            customer.Notes,
            customer.CreatedAt,
            customer.UpdatedAt);
}
