using Microsoft.EntityFrameworkCore;

using Npgsql;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.ResourceManagement.Staff;

/// <summary>
/// EF Core persistence store for tenant-scoped <see cref="StaffMember"/> profiles,
/// public active staff queries, and <c>M1-F08</c> user linking (<c>M3-F03</c>).
/// </summary>
public sealed class StaffStore : IStaffStore
{
    private const string StaffAlreadyLinkedMessage =
        "This staff member is already linked to another user account.";

    private const string StaffAlreadyLinkedCode = "STAFF_ALREADY_LINKED";

    private const string UserAlreadyLinkedMessage =
        "This user account is already linked to another staff member in this business.";

    private const string UserAlreadyLinkedCode = "USER_ALREADY_LINKED_TO_STAFF";

    private const string DuplicateEmailMessage =
        "A staff member with this email address already exists in this business.";

    private const string DuplicateEmailErrorCode = "STAFF_EMAIL_ALREADY_EXISTS";

    private const string ActiveAppointmentsMessage =
        "Cannot delete this staff member because active appointments reference this staff member.";

    private const string ActiveAppointmentsErrorCode = "STAFF_HAS_ACTIVE_APPOINTMENTS";

    private readonly OlgaxBookDbContext _dbContext;

    public StaffStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResponse<StaffMemberResponse>> ListAsync(
        Guid businessId,
        ListStaffQuery query,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = _dbContext.StaffMembers
            .AsNoTracking()
            .Where(staff => staff.BusinessId == businessId);

        if (query.IsActive.HasValue)
        {
            var isActive = query.IsActive.Value;
            baseQuery = baseQuery.Where(staff => staff.IsActive == isActive);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = PostgreSqlLikePattern.Contains(query.Search);
            baseQuery = baseQuery.Where(staff =>
                EF.Functions.ILike(staff.FullName, pattern, PostgreSqlLikePattern.EscapeCharacter)
                || (staff.JobTitle != null && EF.Functions.ILike(staff.JobTitle, pattern, PostgreSqlLikePattern.EscapeCharacter))
                || (staff.Email != null && EF.Functions.ILike(staff.Email, pattern, PostgreSqlLikePattern.EscapeCharacter))
                || (staff.Phone != null && EF.Functions.ILike(staff.Phone, pattern, PostgreSqlLikePattern.EscapeCharacter)));
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        if (totalCount == 0)
        {
            return PagedResponse<StaffMemberResponse>.Create([], query, 0);
        }

        var sortedQuery = Application.Modules.ResourceManagement.Staff.StaffService
            .StaffSortWhitelist.Apply(baseQuery, query);

        var items = await sortedQuery
            .Skip(query.Skip)
            .Take(query.Take)
            .Select(staff => new StaffMemberResponse(
                staff.Id,
                staff.BusinessId,
                staff.UserId,
                staff.FullName,
                staff.Email,
                staff.Phone,
                staff.JobTitle,
                staff.IsActive,
                staff.CreatedAt,
                staff.UpdatedAt))
            .ToListAsync(cancellationToken);

        return PagedResponse<StaffMemberResponse>.Create(items, query, totalCount);
    }

    public Task<StaffMemberResponse?> GetByIdAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.StaffMembers
            .AsNoTracking()
            .Where(staff => staff.BusinessId == businessId && staff.Id == staffMemberId)
            .Select(staff => new StaffMemberResponse(
                staff.Id,
                staff.BusinessId,
                staff.UserId,
                staff.FullName,
                staff.Email,
                staff.Phone,
                staff.JobTitle,
                staff.IsActive,
                staff.CreatedAt,
                staff.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<StaffMemberResponse?> FindByUserIdAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.StaffMembers
            .AsNoTracking()
            .Where(staff => staff.BusinessId == businessId && staff.UserId == userId)
            .Select(staff => new StaffMemberResponse(
                staff.Id,
                staff.BusinessId,
                staff.UserId,
                staff.FullName,
                staff.Email,
                staff.Phone,
                staff.JobTitle,
                staff.IsActive,
                staff.CreatedAt,
                staff.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<StaffMemberResponse?> CreateAsync(
        Guid businessId,
        string fullName,
        string? email,
        string? phone,
        string? jobTitle,
        CancellationToken cancellationToken = default)
    {
        var businessExists = await _dbContext.Businesses
            .AsNoTracking()
            .AnyAsync(business => business.Id == businessId, cancellationToken);

        if (!businessExists)
        {
            return null;
        }

        if (email is not null)
        {
            var normalizedEmail = email.Trim().ToLowerInvariant();
            var duplicateExists = await _dbContext.StaffMembers
                .AsNoTracking()
                .AnyAsync(
                    s => s.BusinessId == businessId
                        && s.Email != null
                        && s.Email.Trim().ToLower() == normalizedEmail,
                    cancellationToken);

            if (duplicateExists)
            {
                throw new ConflictException(DuplicateEmailMessage, DuplicateEmailErrorCode);
            }
        }

        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            UserId = null,
            FullName = fullName,
            Email = email,
            Phone = phone,
            JobTitle = jobTitle,
            IsActive = true
        };

        _dbContext.StaffMembers.Add(staff);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException(DuplicateEmailMessage, ex, DuplicateEmailErrorCode);
        }

        return ToResponse(staff);
    }

    public async Task<StaffMemberResponse?> UpdateAsync(
        Guid businessId,
        Guid staffMemberId,
        string fullName,
        string? email,
        string? phone,
        string? jobTitle,
        CancellationToken cancellationToken = default)
    {
        var staff = await _dbContext.StaffMembers
            .SingleOrDefaultAsync(
                s => s.BusinessId == businessId && s.Id == staffMemberId,
                cancellationToken);

        if (staff is null)
        {
            return null;
        }

        if (email is not null)
        {
            var normalizedEmail = email.Trim().ToLowerInvariant();
            var duplicateExists = await _dbContext.StaffMembers
                .AsNoTracking()
                .AnyAsync(
                    s => s.BusinessId == businessId
                        && s.Id != staffMemberId
                        && s.Email != null
                        && s.Email.Trim().ToLower() == normalizedEmail,
                    cancellationToken);

            if (duplicateExists)
            {
                throw new ConflictException(DuplicateEmailMessage, DuplicateEmailErrorCode);
            }
        }

        staff.FullName = fullName;
        staff.Email = email;
        staff.Phone = phone;
        staff.JobTitle = jobTitle;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException(DuplicateEmailMessage, ex, DuplicateEmailErrorCode);
        }

        return ToResponse(staff);
    }

    public async Task<StaffMemberResponse?> UpdateStatusAsync(
        Guid businessId,
        Guid staffMemberId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var staff = await _dbContext.StaffMembers
            .SingleOrDefaultAsync(
                s => s.BusinessId == businessId && s.Id == staffMemberId,
                cancellationToken);

        if (staff is null)
        {
            return null;
        }

        staff.IsActive = isActive;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ToResponse(staff);
    }

    public async Task<DeleteStaffOutcome> DeleteOrDeactivateAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var lockedIds = await _dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT id AS "Value"
                FROM staff_members
                WHERE business_id = {businessId} AND id = {staffMemberId}
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken);

        if (lockedIds.Count == 0)
        {
            return DeleteStaffOutcome.NotFound;
        }

        var staff = await _dbContext.StaffMembers
            .SingleOrDefaultAsync(
                s => s.BusinessId == businessId && s.Id == staffMemberId,
                cancellationToken);

        if (staff is null)
        {
            return DeleteStaffOutcome.NotFound;
        }

        var hasActiveAppointments = await _dbContext.AppointmentServices
            .AsNoTracking()
            .AnyAsync(
                a => a.BusinessId == businessId
                    && a.StaffMemberId == staffMemberId
                    && (a.Appointment.Status == AppointmentStatus.Pending
                        || a.Appointment.Status == AppointmentStatus.Confirmed),
                cancellationToken);

        if (hasActiveAppointments)
        {
            throw new ConflictException(ActiveAppointmentsMessage, ActiveAppointmentsErrorCode);
        }

        var isReferenced =
            await _dbContext.AppointmentServices
                .AsNoTracking()
                .AnyAsync(a => a.BusinessId == businessId && a.StaffMemberId == staffMemberId, cancellationToken)
            || await _dbContext.StaffServices
                .AsNoTracking()
                .AnyAsync(ss => ss.BusinessId == businessId && ss.StaffMemberId == staffMemberId, cancellationToken)
            || await _dbContext.StaffSchedules
                .AsNoTracking()
                .AnyAsync(s => s.BusinessId == businessId && s.StaffMemberId == staffMemberId, cancellationToken)
            || await _dbContext.StaffAvailabilityExceptions
                .AsNoTracking()
                .AnyAsync(e => e.BusinessId == businessId && e.StaffMemberId == staffMemberId, cancellationToken)
            || await _dbContext.BusinessInvitations
                .AsNoTracking()
                .AnyAsync(i => i.BusinessId == businessId && i.StaffMemberId == staffMemberId, cancellationToken);

        if (isReferenced)
        {
            staff.IsActive = false;
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return DeleteStaffOutcome.SoftDeactivated;
        }

        _dbContext.StaffMembers.Remove(staff);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return DeleteStaffOutcome.HardDeleted;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            // Fallback if a concurrent appointment, assignment, invitation, or schedule reference was committed mid-request.
            _dbContext.Entry(staff).State = EntityState.Unchanged;
            staff.IsActive = false;
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return DeleteStaffOutcome.SoftDeactivated;
        }
    }

    public async Task<IReadOnlyList<PublicStaffMemberResponse>?> ListPublicActiveAsync(
        Guid businessId,
        Guid? serviceId = null,
        CancellationToken cancellationToken = default)
    {
        var isBusinessActive = await _dbContext.Businesses
            .AsNoTracking()
            .AnyAsync(business => business.Id == businessId && business.IsActive, cancellationToken);

        if (!isBusinessActive)
        {
            return null;
        }

        var query = _dbContext.StaffMembers
            .AsNoTracking()
            .Where(staff => staff.BusinessId == businessId && staff.IsActive);

        if (serviceId.HasValue)
        {
            var targetServiceId = serviceId.Value;
            query = query.Where(staff => staff.StaffServices.Any(ss =>
                ss.BusinessId == businessId
                && ss.ServiceId == targetServiceId
                && ss.Service.IsActive));
        }

        return await query
            .OrderBy(staff => staff.FullName)
            .ThenBy(staff => staff.Id)
            .Select(staff => new PublicStaffMemberResponse(
                staff.Id,
                staff.FullName,
                staff.JobTitle))
            .ToListAsync(cancellationToken);
    }

    public async Task<StaffMemberResponse?> LinkUserAsync(
        Guid businessId,
        Guid staffMemberId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var staff = await _dbContext.StaffMembers
            .SingleOrDefaultAsync(
                s => s.BusinessId == businessId && s.Id == staffMemberId,
                cancellationToken);

        if (staff is null)
        {
            return null;
        }

        if (staff.UserId == userId)
        {
            return ToResponse(staff);
        }

        if (staff.UserId.HasValue && staff.UserId.Value != userId)
        {
            throw new ConflictException(StaffAlreadyLinkedMessage, StaffAlreadyLinkedCode);
        }

        var userAlreadyLinkedInBusiness = await _dbContext.StaffMembers
            .AsNoTracking()
            .AnyAsync(
                s => s.BusinessId == businessId
                    && s.Id != staffMemberId
                    && s.UserId == userId,
                cancellationToken);

        if (userAlreadyLinkedInBusiness)
        {
            throw new ConflictException(UserAlreadyLinkedMessage, UserAlreadyLinkedCode);
        }

        staff.UserId = userId;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException(UserAlreadyLinkedMessage, ex, UserAlreadyLinkedCode);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            throw new NotFoundException("User was not found.", ex, "USER_NOT_FOUND");
        }

        return ToResponse(staff);
    }

    public async Task<StaffMemberResponse?> UnlinkUserAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        var staff = await _dbContext.StaffMembers
            .SingleOrDefaultAsync(
                s => s.BusinessId == businessId && s.Id == staffMemberId,
                cancellationToken);

        if (staff is null)
        {
            return null;
        }

        staff.UserId = null;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ToResponse(staff);
    }

    private static StaffMemberResponse ToResponse(StaffMember staff)
        => new(
            staff.Id,
            staff.BusinessId,
            staff.UserId,
            staff.FullName,
            staff.Email,
            staff.Phone,
            staff.JobTitle,
            staff.IsActive,
            staff.CreatedAt,
            staff.UpdatedAt);
}
