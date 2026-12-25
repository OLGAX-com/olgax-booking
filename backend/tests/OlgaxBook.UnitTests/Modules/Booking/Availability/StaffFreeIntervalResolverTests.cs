using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Booking.Availability;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Enums;

namespace OlgaxBook.UnitTests.Modules.Booking.Availability;

public sealed class StaffFreeIntervalResolverTests
{
    private const string ColomboTz = "Asia/Colombo";
    private const string NewYorkTz = "America/New_York";
    private readonly StaffFreeIntervalResolver _resolver = new();

    private static DateTimeOffset ColomboUtc(DateOnly date, int hour, int minute)
        => new DateTimeOffset(date.Year, date.Month, date.Day, hour, minute, 0, TimeSpan.FromHours(5.5))
            .ToUniversalTime();

    [Fact]
    public void ResolveFreeIntervals_SplitShiftBusinessHours_ClipsRecurringShiftAccurately()
    {
        // Saturday 2026-12-05 in Asia/Colombo (+05:30)
        var date = new DateOnly(2026, 12, 5);
        var request = new StaffFreeIntervalRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            BusinessOperatingSchedule: new EffectiveDateSchedule(
                Date: date,
                IsHoliday: false,
                HolidayName: null,
                Periods:
                [
                    new EffectiveTimeRange(new TimeOnly(9, 0), new TimeOnly(12, 0)),
                    new EffectiveTimeRange(new TimeOnly(14, 0), new TimeOnly(18, 0))
                ]),
            StaffSchedules:
            [
                new StaffScheduleWindow(
                    DayOfWeek: DayOfWeek.Saturday,
                    StartTime: new TimeOnly(8, 0),
                    EndTime: new TimeOnly(19, 0),
                    EffectiveFrom: null,
                    EffectiveTo: null)
            ],
            StaffExceptions: [],
            BookedSegments: []);

        var result = _resolver.ResolveFreeIntervals(request);

        Assert.Equal(2, result.Count);
        Assert.Equal(ColomboUtc(date, 9, 0), result[0].StartAtUtc);
        Assert.Equal(ColomboUtc(date, 12, 0), result[0].EndAtUtc);
        Assert.Equal(ColomboUtc(date, 14, 0), result[1].StartAtUtc);
        Assert.Equal(ColomboUtc(date, 18, 0), result[1].EndAtUtc);
    }

    [Fact]
    public void ResolveFreeIntervals_BusinessHoliday_ReturnsEmptyEvenWithRecurringShiftAndExtraAvailability()
    {
        var date = new DateOnly(2026, 12, 25); // Friday
        var request = new StaffFreeIntervalRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            BusinessOperatingSchedule: new EffectiveDateSchedule(
                Date: date,
                IsHoliday: true,
                HolidayName: "Christmas Day",
                Periods: [new EffectiveTimeRange(new TimeOnly(9, 0), new TimeOnly(17, 0))]),
            StaffSchedules:
            [
                new StaffScheduleWindow(
                    DayOfWeek.Friday,
                    new TimeOnly(9, 0),
                    new TimeOnly(17, 0),
                    null,
                    null)
            ],
            StaffExceptions:
            [
                new StaffExceptionWindow(
                    ColomboUtc(date, 10, 0),
                    ColomboUtc(date, 16, 0),
                    StaffAvailabilityExceptionType.ExtraAvailability)
            ],
            BookedSegments: []);

        var result = _resolver.ResolveFreeIntervals(request);

        Assert.Empty(result);
    }

    [Fact]
    public void ResolveFreeIntervals_ClosedBusinessDay_ReturnsEmptyEvenWithExtraAvailability()
    {
        var date = new DateOnly(2026, 12, 6); // Sunday
        var request = new StaffFreeIntervalRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            BusinessOperatingSchedule: new EffectiveDateSchedule(
                Date: date,
                IsHoliday: false,
                HolidayName: null,
                Periods: []),
            StaffSchedules:
            [
                new StaffScheduleWindow(DayOfWeek.Sunday, new TimeOnly(9, 0), new TimeOnly(17, 0), null, null)
            ],
            StaffExceptions:
            [
                new StaffExceptionWindow(
                    ColomboUtc(date, 9, 0),
                    ColomboUtc(date, 15, 0),
                    StaffAvailabilityExceptionType.ExtraAvailability)
            ],
            BookedSegments: []);

        var result = _resolver.ResolveFreeIntervals(request);

        Assert.Empty(result);
    }

    [Fact]
    public void ResolveFreeIntervals_EffectiveFromAndEffectiveTo_AreInclusiveAndExcludeOutOfRangeShifts()
    {
        var date = new DateOnly(2026, 12, 7); // Monday
        var request = new StaffFreeIntervalRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            BusinessOperatingSchedule: new EffectiveDateSchedule(
                date,
                false,
                null,
                [new EffectiveTimeRange(new TimeOnly(8, 0), new TimeOnly(20, 0))]),
            StaffSchedules:
            [
                // Included: ends exactly on target date
                new StaffScheduleWindow(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(11, 0), new DateOnly(2026, 12, 1), date),
                // Included: starts exactly on target date
                new StaffScheduleWindow(DayOfWeek.Monday, new TimeOnly(13, 0), new TimeOnly(15, 0), date, new DateOnly(2026, 12, 31)),
                // Excluded: expired yesterday
                new StaffScheduleWindow(DayOfWeek.Monday, new TimeOnly(15, 0), new TimeOnly(17, 0), null, date.AddDays(-1)),
                // Excluded: starts tomorrow
                new StaffScheduleWindow(DayOfWeek.Monday, new TimeOnly(17, 0), new TimeOnly(19, 0), date.AddDays(1), null),
                // Excluded: wrong weekday
                new StaffScheduleWindow(DayOfWeek.Tuesday, new TimeOnly(8, 0), new TimeOnly(20, 0), null, null)
            ],
            StaffExceptions: [],
            BookedSegments: []);

        var result = _resolver.ResolveFreeIntervals(request);

        Assert.Equal(2, result.Count);
        Assert.Equal(ColomboUtc(date, 9, 0), result[0].StartAtUtc);
        Assert.Equal(ColomboUtc(date, 11, 0), result[0].EndAtUtc);
        Assert.Equal(ColomboUtc(date, 13, 0), result[1].StartAtUtc);
        Assert.Equal(ColomboUtc(date, 15, 0), result[1].EndAtUtc);
    }

    [Fact]
    public void ResolveFreeIntervals_ExtraAvailability_IsClampedToBusinessHoursAndMerged()
    {
        var date = new DateOnly(2026, 12, 8); // Tuesday
        var request = new StaffFreeIntervalRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            BusinessOperatingSchedule: new EffectiveDateSchedule(
                date,
                false,
                null,
                [new EffectiveTimeRange(new TimeOnly(9, 0), new TimeOnly(18, 0))]),
            StaffSchedules:
            [
                new StaffScheduleWindow(DayOfWeek.Tuesday, new TimeOnly(9, 0), new TimeOnly(12, 0), null, null)
            ],
            StaffExceptions:
            [
                // Starts at 11:30 (overlaps shift) and runs until 19:30 (past 18:00 close -> clamped to 18:00)
                new StaffExceptionWindow(
                    ColomboUtc(date, 11, 30),
                    ColomboUtc(date, 19, 30),
                    StaffAvailabilityExceptionType.ExtraAvailability)
            ],
            BookedSegments: []);

        var result = _resolver.ResolveFreeIntervals(request);

        var single = Assert.Single(result);
        Assert.Equal(ColomboUtc(date, 9, 0), single.StartAtUtc);
        Assert.Equal(ColomboUtc(date, 18, 0), single.EndAtUtc);
    }

    [Fact]
    public void ResolveFreeIntervals_BlockedException_SplitsShiftAndOverridesExtraAvailability()
    {
        var date = new DateOnly(2026, 12, 9); // Wednesday
        var request = new StaffFreeIntervalRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            BusinessOperatingSchedule: new EffectiveDateSchedule(
                date,
                false,
                null,
                [new EffectiveTimeRange(new TimeOnly(9, 0), new TimeOnly(18, 0))]),
            StaffSchedules:
            [
                new StaffScheduleWindow(DayOfWeek.Wednesday, new TimeOnly(9, 0), new TimeOnly(17, 0), null, null)
            ],
            StaffExceptions:
            [
                new StaffExceptionWindow(
                    ColomboUtc(date, 16, 30),
                    ColomboUtc(date, 18, 0),
                    StaffAvailabilityExceptionType.ExtraAvailability),
                // Lunch/leave block overrides both recurring shift (12:00-13:00) and any extra availability around 17:00-17:30
                new StaffExceptionWindow(
                    ColomboUtc(date, 12, 0),
                    ColomboUtc(date, 13, 0),
                    StaffAvailabilityExceptionType.Blocked),
                new StaffExceptionWindow(
                    ColomboUtc(date, 17, 0),
                    ColomboUtc(date, 17, 30),
                    StaffAvailabilityExceptionType.Blocked)
            ],
            BookedSegments: []);

        var result = _resolver.ResolveFreeIntervals(request);

        Assert.Equal(3, result.Count);
        Assert.Equal((ColomboUtc(date, 9, 0), ColomboUtc(date, 12, 0)), (result[0].StartAtUtc, result[0].EndAtUtc));
        Assert.Equal((ColomboUtc(date, 13, 0), ColomboUtc(date, 17, 0)), (result[1].StartAtUtc, result[1].EndAtUtc));
        Assert.Equal((ColomboUtc(date, 17, 30), ColomboUtc(date, 18, 0)), (result[2].StartAtUtc, result[2].EndAtUtc));
    }

    [Fact]
    public void ResolveFreeIntervals_Bookings_SubtractActiveStatusesIgnoreCancelledAndNoShowAndHonorExcludeId()
    {
        var date = new DateOnly(2026, 12, 10); // Thursday
        var rescheduleId = Guid.NewGuid();

        var request = new StaffFreeIntervalRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            BusinessOperatingSchedule: new EffectiveDateSchedule(
                date,
                false,
                null,
                [new EffectiveTimeRange(new TimeOnly(9, 0), new TimeOnly(17, 0))]),
            StaffSchedules:
            [
                new StaffScheduleWindow(DayOfWeek.Thursday, new TimeOnly(9, 0), new TimeOnly(17, 0), null, null)
            ],
            StaffExceptions: [],
            BookedSegments:
            [
                // Pending -> blocks 09:00-09:45
                new BookedSegmentWindow(Guid.NewGuid(), ColomboUtc(date, 9, 0), ColomboUtc(date, 9, 45), AppointmentStatus.Pending),
                // Confirmed -> blocks 11:00-12:00
                new BookedSegmentWindow(Guid.NewGuid(), ColomboUtc(date, 11, 0), ColomboUtc(date, 12, 0), AppointmentStatus.Confirmed),
                // Completed -> blocks 13:00-13:30
                new BookedSegmentWindow(Guid.NewGuid(), ColomboUtc(date, 13, 0), ColomboUtc(date, 13, 30), AppointmentStatus.Completed),
                // Cancelled -> MUST NOT block 14:00-15:00
                new BookedSegmentWindow(Guid.NewGuid(), ColomboUtc(date, 14, 0), ColomboUtc(date, 15, 0), AppointmentStatus.Cancelled),
                // NoShow -> MUST NOT block 15:00-15:30
                new BookedSegmentWindow(Guid.NewGuid(), ColomboUtc(date, 15, 0), ColomboUtc(date, 15, 30), AppointmentStatus.NoShow),
                // Excluded (reschedule target) -> MUST NOT block 16:00-17:00
                new BookedSegmentWindow(rescheduleId, ColomboUtc(date, 16, 0), ColomboUtc(date, 17, 0), AppointmentStatus.Confirmed)
            ],
            ExcludeAppointmentId: rescheduleId);

        var result = _resolver.ResolveFreeIntervals(request);

        Assert.Equal(3, result.Count);
        Assert.Equal((ColomboUtc(date, 9, 45), ColomboUtc(date, 11, 0)), (result[0].StartAtUtc, result[0].EndAtUtc));
        Assert.Equal((ColomboUtc(date, 12, 0), ColomboUtc(date, 13, 0)), (result[1].StartAtUtc, result[1].EndAtUtc));
        Assert.Equal((ColomboUtc(date, 13, 30), ColomboUtc(date, 17, 0)), (result[2].StartAtUtc, result[2].EndAtUtc));
    }

    [Fact]
    public void ResolveFreeIntervals_LateEveningBookingCrossingUtcMidnight_IsSubtractedFromLocalDate()
    {
        // In Asia/Colombo (+05:30), 01:00-02:00 local on 2026-12-11 is 2026-12-10 19:30Z..20:30Z (previous UTC date).
        // Confirming late/early boundary subtraction stays strictly in Business.TimeZone rather than UTC date.
        var date = new DateOnly(2026, 12, 11); // Friday
        var request = new StaffFreeIntervalRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            BusinessOperatingSchedule: new EffectiveDateSchedule(
                date,
                false,
                null,
                [new EffectiveTimeRange(new TimeOnly(0, 30), new TimeOnly(4, 0))]),
            StaffSchedules:
            [
                new StaffScheduleWindow(DayOfWeek.Friday, new TimeOnly(0, 30), new TimeOnly(4, 0), null, null)
            ],
            StaffExceptions: [],
            BookedSegments:
            [
                new BookedSegmentWindow(
                    Guid.NewGuid(),
                    new DateTimeOffset(2026, 12, 10, 19, 30, 0, TimeSpan.Zero), // 01:00 Colombo
                    new DateTimeOffset(2026, 12, 10, 20, 30, 0, TimeSpan.Zero), // 02:00 Colombo
                    AppointmentStatus.Confirmed)
            ]);

        var result = _resolver.ResolveFreeIntervals(request);

        Assert.Equal(2, result.Count);
        Assert.Equal((ColomboUtc(date, 0, 30), ColomboUtc(date, 1, 0)), (result[0].StartAtUtc, result[0].EndAtUtc));
        Assert.Equal((ColomboUtc(date, 2, 0), ColomboUtc(date, 4, 0)), (result[1].StartAtUtc, result[1].EndAtUtc));
    }

    [Fact]
    public void ResolveFreeIntervals_DstSpringForward_ResolvesAccurateTwoHourShiftWithBooking()
    {
        var springForwardDate = new DateOnly(2026, 3, 8); // Sunday
        var request = new StaffFreeIntervalRequest(
            Date: springForwardDate,
            BusinessTimeZoneId: NewYorkTz,
            BusinessOperatingSchedule: new EffectiveDateSchedule(
                springForwardDate,
                false,
                null,
                [new EffectiveTimeRange(new TimeOnly(1, 0), new TimeOnly(5, 0))]),
            StaffSchedules:
            [
                new StaffScheduleWindow(DayOfWeek.Sunday, new TimeOnly(1, 0), new TimeOnly(4, 0), null, null)
            ],
            StaffExceptions: [],
            BookedSegments:
            [
                // 01:30 EST (06:30Z) to 03:00 EDT (07:00Z) = 30 min real duration
                new BookedSegmentWindow(
                    Guid.NewGuid(),
                    new DateTimeOffset(2026, 3, 8, 6, 30, 0, TimeSpan.Zero),
                    new DateTimeOffset(2026, 3, 8, 7, 0, 0, TimeSpan.Zero),
                    AppointmentStatus.Confirmed)
            ]);

        var result = _resolver.ResolveFreeIntervals(request);

        // Free windows: 06:00Z-06:30Z (30m) and 07:00Z-08:00Z (60m)
        Assert.Equal(2, result.Count);
        Assert.Equal(
            (new DateTimeOffset(2026, 3, 8, 6, 0, 0, TimeSpan.Zero),
             new DateTimeOffset(2026, 3, 8, 6, 30, 0, TimeSpan.Zero)),
            (result[0].StartAtUtc, result[0].EndAtUtc));
        Assert.Equal(
            (new DateTimeOffset(2026, 3, 8, 7, 0, 0, TimeSpan.Zero),
             new DateTimeOffset(2026, 3, 8, 8, 0, 0, TimeSpan.Zero)),
            (result[1].StartAtUtc, result[1].EndAtUtc));
    }

    [Fact]
    public void ResolveFreeIntervals_ScheduleDateMismatch_ThrowsAppValidationException()
    {
        var request = new StaffFreeIntervalRequest(
            Date: new DateOnly(2026, 12, 5),
            BusinessTimeZoneId: ColomboTz,
            BusinessOperatingSchedule: new EffectiveDateSchedule(
                new DateOnly(2026, 12, 6),
                false,
                null,
                []),
            StaffSchedules: [],
            StaffExceptions: [],
            BookedSegments: []);

        var ex = Assert.Throws<AppValidationException>(() => _resolver.ResolveFreeIntervals(request));

        Assert.True(ex.Errors.ContainsKey("date"));
    }
}
