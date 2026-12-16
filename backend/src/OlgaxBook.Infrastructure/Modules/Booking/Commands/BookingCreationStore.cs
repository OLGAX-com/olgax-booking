using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Booking.Commands;

/// <summary>
/// Entity Framework Core implementation of <see cref="IBookingCreationStore"/> (<c>M2-F03</c> / Task 34).
/// </summary>
public sealed class BookingCreationStore : IBookingCreationStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public BookingCreationStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<BookingBusinessSnapshot?> GetActiveBusinessAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Businesses
            .AsNoTracking()
            .Where(b => b.Id == businessId && b.IsActive)
            .Select(b => new BookingBusinessSnapshot(b.Id, b.TimeZone, b.Currency))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, BookingServiceSnapshot>> GetActiveServicesAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> serviceIds,
        CancellationToken cancellationToken = default)
    {
        if (serviceIds.Count == 0)
        {
            return new Dictionary<Guid, BookingServiceSnapshot>();
        }

        var distinctIds = serviceIds.Distinct().ToArray();
        var services = await _dbContext.Services
            .AsNoTracking()
            .Where(s => s.BusinessId == businessId && s.IsActive && distinctIds.Contains(s.Id))
            .Select(s => new BookingServiceSnapshot(s.Id, s.Name, s.DurationMinutes, s.Price))
            .ToListAsync(cancellationToken);

        return services.ToDictionary(s => s.ServiceId);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetActiveStaffNamesAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> staffMemberIds,
        CancellationToken cancellationToken = default)
    {
        if (staffMemberIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var distinctIds = staffMemberIds.Distinct().ToArray();
        var staff = await _dbContext.StaffMembers
            .AsNoTracking()
            .Where(sm => sm.BusinessId == businessId && sm.IsActive && distinctIds.Contains(sm.Id))
            .Select(sm => new { sm.Id, sm.FullName })
            .ToListAsync(cancellationToken);

        return staff.ToDictionary(s => s.Id, s => s.FullName);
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

    public async Task<BookingLockResult> AcquireBookingLocksAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> serviceIds,
        IReadOnlyCollection<Guid> explicitStaffIds,
        CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "AcquireBookingLocksAsync must be called inside an active database transaction.");
        }

        // Level 1: businesses (FOR SHARE) — coordinates with operating-hours updates and business deactivation.
        var lockedBusinessIds = await _dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT id AS "Value"
                FROM businesses
                WHERE id = {businessId} AND is_active = true
                FOR SHARE
                """)
            .ToListAsync(cancellationToken);

        if (lockedBusinessIds.Count == 0)
        {
            return new BookingLockResult(
                BusinessActive: false,
                ActiveServiceIds: new HashSet<Guid>(),
                LockedStaffMemberIds: Array.Empty<Guid>());
        }

        // Level 2: services (FOR SHARE, ORDER BY id ASC) — coordinates with service deactivation and eligibility changes.
        var sortedServiceIds = serviceIds
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        HashSet<Guid> activeServiceIds;
        if (sortedServiceIds.Length == 0)
        {
            activeServiceIds = new HashSet<Guid>();
        }
        else
        {
            var lockedServiceIds = await _dbContext.Database
                .SqlQuery<Guid>($"""
                    SELECT id AS "Value"
                    FROM services
                    WHERE business_id = {businessId}
                      AND is_active = true
                      AND id = ANY({sortedServiceIds})
                    ORDER BY id ASC
                    FOR SHARE
                    """)
                .ToListAsync(cancellationToken);

            activeServiceIds = lockedServiceIds.ToHashSet();
        }

        if (activeServiceIds.Count != sortedServiceIds.Length)
        {
            return new BookingLockResult(
                BusinessActive: true,
                ActiveServiceIds: activeServiceIds,
                LockedStaffMemberIds: Array.Empty<Guid>());
        }

        // Level 3: candidate staff_members (FOR UPDATE, ORDER BY id ASC) — D5 concurrency lock across explicit + "Any available" pools.
        var eligibleStaffIds = sortedServiceIds.Length > 0
            ? await _dbContext.StaffServices
                .AsNoTracking()
                .Where(ss =>
                    ss.BusinessId == businessId &&
                    sortedServiceIds.Contains(ss.ServiceId) &&
                    ss.StaffMember.BusinessId == businessId &&
                    ss.StaffMember.IsActive)
                .Select(ss => ss.StaffMemberId)
                .Distinct()
                .ToListAsync(cancellationToken)
            : new List<Guid>();

        var sortedCandidateStaffIds = eligibleStaffIds
            .Concat(explicitStaffIds)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        IReadOnlyList<Guid> lockedStaffIds;
        if (sortedCandidateStaffIds.Length == 0)
        {
            lockedStaffIds = Array.Empty<Guid>();
        }
        else
        {
            lockedStaffIds = await _dbContext.Database
                .SqlQuery<Guid>($"""
                    SELECT id AS "Value"
                    FROM staff_members
                    WHERE business_id = {businessId}
                      AND id = ANY({sortedCandidateStaffIds})
                    ORDER BY id ASC
                    FOR UPDATE
                    """)
                .ToListAsync(cancellationToken);
        }

        return new BookingLockResult(
            BusinessActive: true,
            ActiveServiceIds: activeServiceIds,
            LockedStaffMemberIds: lockedStaffIds);
    }

    public async Task<Guid> PersistAppointmentAsync(
        AppointmentToPersist appointment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(appointment);

        var appointmentId = Guid.NewGuid();
        var entity = new Appointment
        {
            Id = appointmentId,
            BusinessId = appointment.BusinessId,
            BusinessCustomerId = appointment.BusinessCustomerId,
            StartAt = appointment.StartAtUtc.ToUniversalTime(),
            EndAt = appointment.EndAtUtc.ToUniversalTime(),
            Status = appointment.Status,
            BookingSource = appointment.BookingSource,
            Currency = appointment.Currency,
            TotalAmount = appointment.TotalAmount,
            CustomerNotes = appointment.CustomerNotes
        };

        _dbContext.Appointments.Add(entity);

        foreach (var segment in appointment.Segments)
        {
            _dbContext.AppointmentServices.Add(new AppointmentService
            {
                Id = Guid.NewGuid(),
                BusinessId = appointment.BusinessId,
                AppointmentId = appointmentId,
                ServiceId = segment.ServiceId,
                StaffMemberId = segment.StaffMemberId,
                SequenceOrder = segment.SequenceOrder,
                ServiceNameSnapshot = segment.ServiceNameSnapshot,
                DurationMinutesSnapshot = segment.DurationMinutesSnapshot,
                UnitPriceSnapshot = segment.UnitPriceSnapshot,
                StartAt = segment.StartAtUtc.ToUniversalTime(),
                EndAt = segment.EndAtUtc.ToUniversalTime()
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return appointmentId;
    }
}
