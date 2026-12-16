using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Booking.Availability;
using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.UnitTests.Modules.Booking.Availability;

public sealed class SequentialAvailabilityMatcherTests
{
    private const string ColomboTz = "Asia/Colombo";
    private const string NewYorkTz = "America/New_York";

    private static readonly Guid Service1Id = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Service2Id = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Service3Id = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly Guid StaffAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid StaffBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly SequentialAvailabilityMatcher _matcher = new();

    private static DateTimeOffset ColomboUtc(DateOnly date, int hour, int minute)
        => new DateTimeOffset(date.Year, date.Month, date.Day, hour, minute, 0, TimeSpan.FromHours(5.5))
            .ToUniversalTime();

    [Fact]
    public void FindAvailableSlots_SingleServiceExplicitStaff_GeneratesGridAlignedSlotsWithoutOverflow()
    {
        var date = new DateOnly(2026, 12, 5);
        var request = new SequentialAvailabilityRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            Services: [new RequestedServiceSegment(Service1Id, 30, StaffAId, [StaffAId])],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] = [new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 10, 0))]
            },
            SlotIntervalMinutes: 15,
            MinLeadTimeMinutes: 0,
            MaxAdvanceDays: 30,
            ReferenceUtcNow: ColomboUtc(date, 8, 0));

        var slots = _matcher.FindAvailableSlots(request);

        // 09:00, 09:15, 09:30 fit in [09:00, 10:00); 09:45 (ends 10:15) overflows.
        Assert.Equal(3, slots.Count);
        Assert.Equal(ColomboUtc(date, 9, 0), slots[0].StartsAtUtc);
        Assert.Equal(ColomboUtc(date, 9, 30), slots[0].EndsAtUtc);
        Assert.Equal(ColomboUtc(date, 9, 30), slots[2].StartsAtUtc);
        Assert.Equal(ColomboUtc(date, 10, 0), slots[2].EndsAtUtc);
        Assert.All(slots, s => Assert.Equal(StaffAId, Assert.Single(s.Segments).StaffMemberId));
    }

    [Fact]
    public void FindAvailableSlots_TwoServiceSequentialChainSameStaff_EnforcesContiguousSegmentsAndTotalDuration()
    {
        var date = new DateOnly(2026, 12, 5);
        // S1 = 30m, S2 = 45m => total 75m; free window 09:00 - 11:00 (120m)
        var request = new SequentialAvailabilityRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            Services:
            [
                new RequestedServiceSegment(Service1Id, 30, StaffAId, [StaffAId]),
                new RequestedServiceSegment(Service2Id, 45, StaffAId, [StaffAId])
            ],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] = [new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 11, 0))]
            },
            SlotIntervalMinutes: 30,
            MinLeadTimeMinutes: 0,
            MaxAdvanceDays: 30,
            ReferenceUtcNow: ColomboUtc(date, 8, 0));

        var slots = _matcher.FindAvailableSlots(request);

        // Only 09:00 (ends 10:15) and 09:30 (ends 10:45) fit; 10:00 (ends 11:15) overflows even though S1 alone fits!
        Assert.Equal(2, slots.Count);
        Assert.Equal(ColomboUtc(date, 9, 0), slots[0].StartsAtUtc);
        Assert.Equal(ColomboUtc(date, 10, 15), slots[0].EndsAtUtc);
        Assert.Equal(2, slots[0].Segments.Count);
        Assert.Equal((Service1Id, 1, ColomboUtc(date, 9, 0), ColomboUtc(date, 9, 30), StaffAId),
            (slots[0].Segments[0].ServiceId, slots[0].Segments[0].SequenceOrder, slots[0].Segments[0].StartsAtUtc, slots[0].Segments[0].EndsAtUtc, slots[0].Segments[0].StaffMemberId));
        Assert.Equal((Service2Id, 2, ColomboUtc(date, 9, 30), ColomboUtc(date, 10, 15), StaffAId),
            (slots[0].Segments[1].ServiceId, slots[0].Segments[1].SequenceOrder, slots[0].Segments[1].StartsAtUtc, slots[0].Segments[1].EndsAtUtc, slots[0].Segments[1].StaffMemberId));

        Assert.Equal(ColomboUtc(date, 9, 30), slots[1].StartsAtUtc);
        Assert.Equal(ColomboUtc(date, 10, 45), slots[1].EndsAtUtc);
    }

    [Fact]
    public void FindAvailableSlots_CrossStaffHandoff_MatchesSequentialSegmentsAcrossDifferentStaff()
    {
        var date = new DateOnly(2026, 12, 5);
        // Staff A only performs S1 (free 09:00-10:00); Staff B only performs S2 (free 09:30-11:00)
        var request = new SequentialAvailabilityRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            Services:
            [
                new RequestedServiceSegment(Service1Id, 30, null, [StaffAId]),
                new RequestedServiceSegment(Service2Id, 45, null, [StaffBId])
            ],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] = [new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 10, 0))],
                [StaffBId] = [new UtcTimeInterval(ColomboUtc(date, 9, 30), ColomboUtc(date, 11, 0))]
            },
            SlotIntervalMinutes: 30,
            MinLeadTimeMinutes: 0,
            MaxAdvanceDays: 30,
            ReferenceUtcNow: ColomboUtc(date, 8, 0));

        var slots = _matcher.FindAvailableSlots(request);

        Assert.Equal(2, slots.Count);
        Assert.Equal((StaffAId, StaffBId), (slots[0].Segments[0].StaffMemberId, slots[0].Segments[1].StaffMemberId));
        Assert.Equal((ColomboUtc(date, 9, 0), ColomboUtc(date, 10, 15)), (slots[0].StartsAtUtc, slots[0].EndsAtUtc));
        Assert.Equal((StaffAId, StaffBId), (slots[1].Segments[0].StaffMemberId, slots[1].Segments[1].StaffMemberId));
        Assert.Equal((ColomboUtc(date, 9, 30), ColomboUtc(date, 10, 45)), (slots[1].StartsAtUtc, slots[1].EndsAtUtc));
    }

    [Fact]
    public void FindAvailableSlots_MixedPreferredAndAnyAvailable_PrefersPreviousStaffForContinuityElseLowestGuid()
    {
        var date = new DateOnly(2026, 12, 5);

        // Case 1: Service 1 explicitly chooses Staff B (higher Guid); both A and B are eligible/free for S2.
        // Continuity preference should keep Staff B for Service 2.
        var continuityRequest = new SequentialAvailabilityRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            Services:
            [
                new RequestedServiceSegment(Service1Id, 30, StaffBId, [StaffAId, StaffBId]),
                new RequestedServiceSegment(Service2Id, 30, null, [StaffAId, StaffBId])
            ],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] = [new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 10, 0))],
                [StaffBId] = [new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 10, 0))]
            },
            SlotIntervalMinutes: 60,
            MinLeadTimeMinutes: 0,
            MaxAdvanceDays: 30,
            ReferenceUtcNow: ColomboUtc(date, 8, 0));

        var continuitySlot = Assert.Single(_matcher.FindAvailableSlots(continuityRequest));
        Assert.Equal(StaffBId, continuitySlot.Segments[0].StaffMemberId);
        Assert.Equal(StaffBId, continuitySlot.Segments[1].StaffMemberId);

        // Case 2: Neither staff has continuity for S2 because Staff A is NOT eligible for S2;
        // if Staff A handles S1 and {StaffBId, StaffA} -> S2 only has StaffBId; test deterministic lowest Guid when both eligible on S1
        var tieBreakerRequest = new SequentialAvailabilityRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            Services:
            [
                new RequestedServiceSegment(Service1Id, 30, null, [StaffBId, StaffAId])
            ],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] = [new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 9, 30))],
                [StaffBId] = [new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 9, 30))]
            },
            SlotIntervalMinutes: 30,
            MinLeadTimeMinutes: 0,
            MaxAdvanceDays: 30,
            ReferenceUtcNow: ColomboUtc(date, 8, 0));

        var tieSlot = Assert.Single(_matcher.FindAvailableSlots(tieBreakerRequest));
        Assert.Equal(StaffAId, tieSlot.Segments[0].StaffMemberId);
    }

    [Fact]
    public void FindAvailableSlots_ThreeServicesSequential_AssignsOrderedSegmentsOneTwoThree()
    {
        var date = new DateOnly(2026, 12, 5);
        var request = new SequentialAvailabilityRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            Services:
            [
                new RequestedServiceSegment(Service1Id, 20, null, [StaffAId]),
                new RequestedServiceSegment(Service2Id, 30, null, [StaffAId]),
                new RequestedServiceSegment(Service3Id, 40, null, [StaffBId])
            ],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] = [new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 10, 0))],
                [StaffBId] = [new UtcTimeInterval(ColomboUtc(date, 9, 45), ColomboUtc(date, 10, 45))]
            },
            SlotIntervalMinutes: 15,
            MinLeadTimeMinutes: 0,
            MaxAdvanceDays: 30,
            ReferenceUtcNow: ColomboUtc(date, 8, 0));

        var slots = _matcher.FindAvailableSlots(request);

        // At 09:00 -> S1 09:00-09:20 (A), S2 09:20-09:50 (A), S3 09:50-10:30 (B) -> valid!
        // At 09:15 -> S1 09:15-09:35 (A), S2 09:35-10:05 (A overflows 10:00) -> invalid!
        var slot = Assert.Single(slots);
        Assert.Equal((ColomboUtc(date, 9, 0), ColomboUtc(date, 10, 30)), (slot.StartsAtUtc, slot.EndsAtUtc));
        Assert.Equal([1, 2, 3], slot.Segments.Select(s => s.SequenceOrder).ToArray());
        Assert.Equal([StaffAId, StaffAId, StaffBId], slot.Segments.Select(s => s.StaffMemberId).ToArray());
    }

    [Fact]
    public void FindAvailableSlots_SplitShiftGap_CannotBridgeAcrossBreak()
    {
        var date = new DateOnly(2026, 12, 5);
        // Staff A is off 11:00-13:00; 75m booking starting at 10:00 would bridge 11:00 -> invalid!
        var request = new SequentialAvailabilityRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            Services:
            [
                new RequestedServiceSegment(Service1Id, 30, StaffAId, [StaffAId]),
                new RequestedServiceSegment(Service2Id, 45, StaffAId, [StaffAId])
            ],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] =
                [
                    new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 11, 0)),
                    new UtcTimeInterval(ColomboUtc(date, 13, 0), ColomboUtc(date, 15, 0))
                ]
            },
            SlotIntervalMinutes: 30,
            MinLeadTimeMinutes: 0,
            MaxAdvanceDays: 30,
            ReferenceUtcNow: ColomboUtc(date, 8, 0));

        var slots = _matcher.FindAvailableSlots(request);

        Assert.Equal(
            [
                ColomboUtc(date, 9, 0),
                ColomboUtc(date, 9, 30),
                ColomboUtc(date, 13, 0),
                ColomboUtc(date, 13, 30)
            ],
            slots.Select(s => s.StartsAtUtc).ToArray());
    }

    [Fact]
    public void FindAvailableSlots_IneligiblePreferredStaff_ReturnsEmpty()
    {
        var date = new DateOnly(2026, 12, 5);
        var request = new SequentialAvailabilityRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            Services: [new RequestedServiceSegment(Service1Id, 30, StaffBId, [StaffAId])],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] = [new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 12, 0))],
                [StaffBId] = [new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 12, 0))]
            },
            SlotIntervalMinutes: 30,
            MinLeadTimeMinutes: 0,
            MaxAdvanceDays: 30,
            ReferenceUtcNow: ColomboUtc(date, 8, 0));

        var slots = _matcher.FindAvailableSlots(request);

        Assert.Empty(slots);
    }

    [Fact]
    public void FindAvailableSlots_MinLeadTimeAndNonGridInterval_SnapsUpCleanlyToLocalGrid()
    {
        var date = new DateOnly(2026, 12, 5);
        // Free interval begins at 09:07 after a previous appointment, and ReferenceUtcNow is 08:25 + 60m lead = 09:25.
        // On a 15-minute local grid, earliest allowed slot at or after 09:25 is 09:30!
        var request = new SequentialAvailabilityRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            Services: [new RequestedServiceSegment(Service1Id, 30, StaffAId, [StaffAId])],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] = [new UtcTimeInterval(ColomboUtc(date, 9, 7), ColomboUtc(date, 10, 30))]
            },
            SlotIntervalMinutes: 15,
            MinLeadTimeMinutes: 60,
            MaxAdvanceDays: 30,
            ReferenceUtcNow: ColomboUtc(date, 8, 25));

        var slots = _matcher.FindAvailableSlots(request);

        Assert.Equal(
            [
                ColomboUtc(date, 9, 30),
                ColomboUtc(date, 9, 45),
                ColomboUtc(date, 10, 0)
            ],
            slots.Select(s => s.StartsAtUtc).ToArray());
    }

    [Fact]
    public void FindAvailableSlots_HorizonCheckedInBusinessTimeZone_HandlesUtcMidnightBoundary()
    {
        // At 2026-12-04 19:00Z, it is already 2026-12-05 00:30+05:30 in Asia/Colombo!
        var utcNow = new DateTimeOffset(2026, 12, 4, 19, 0, 0, TimeSpan.Zero);
        var colomboYesterday = new DateOnly(2026, 12, 4);
        var colomboHorizonEdge = new DateOnly(2026, 12, 12); // today(Dec 5) + 7 days
        var colomboTooFar = new DateOnly(2026, 12, 13);

        SequentialAvailabilityRequest CreateForDate(DateOnly targetDate) => new(
            Date: targetDate,
            BusinessTimeZoneId: ColomboTz,
            Services: [new RequestedServiceSegment(Service1Id, 30, StaffAId, [StaffAId])],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] = [new UtcTimeInterval(ColomboUtc(targetDate, 9, 0), ColomboUtc(targetDate, 10, 0))]
            },
            SlotIntervalMinutes: 60,
            MinLeadTimeMinutes: 0,
            MaxAdvanceDays: 7,
            ReferenceUtcNow: utcNow);

        Assert.Empty(_matcher.FindAvailableSlots(CreateForDate(colomboYesterday)));
        Assert.Single(_matcher.FindAvailableSlots(CreateForDate(colomboHorizonEdge)));
        Assert.Empty(_matcher.FindAvailableSlots(CreateForDate(colomboTooFar)));
    }

    [Fact]
    public void TryMatchSlotAt_ValidAndBlockedStartTimes_ResolvesOrRejectsAccurately()
    {
        var date = new DateOnly(2026, 12, 5);
        var request = new SequentialAvailabilityRequest(
            Date: date,
            BusinessTimeZoneId: ColomboTz,
            Services:
            [
                new RequestedServiceSegment(Service1Id, 30, null, [StaffAId]),
                new RequestedServiceSegment(Service2Id, 45, null, [StaffBId])
            ],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] = [new UtcTimeInterval(ColomboUtc(date, 9, 0), ColomboUtc(date, 11, 0))],
                [StaffBId] = [new UtcTimeInterval(ColomboUtc(date, 9, 30), ColomboUtc(date, 11, 0))]
            },
            SlotIntervalMinutes: 30,
            MinLeadTimeMinutes: 30,
            MaxAdvanceDays: 14,
            ReferenceUtcNow: ColomboUtc(date, 8, 45)); // Earliest allowed = 09:15

        // Before lead-time cutoff (09:00 < 09:15) -> null
        Assert.Null(_matcher.TryMatchSlotAt(request, ColomboUtc(date, 9, 0)));

        // Valid start at 09:30 -> resolves concrete staff A then B
        var valid = _matcher.TryMatchSlotAt(request, ColomboUtc(date, 9, 30));
        Assert.NotNull(valid);
        Assert.Equal((StaffAId, StaffBId), (valid.Segments[0].StaffMemberId, valid.Segments[1].StaffMemberId));

        // Overflows Staff B's 11:00 end (10:00 + 75m = 11:15) -> null
        Assert.Null(_matcher.TryMatchSlotAt(request, ColomboUtc(date, 10, 0)));
    }

    [Fact]
    public void FindAvailableSlots_ComposedWithStaffFreeIntervalResolverOnDstSpringForward_ExcludesSkippedHour()
    {
        var springForwardDate = new DateOnly(2026, 3, 8); // Sunday in America/New_York
        var intervalResolver = new StaffFreeIntervalResolver();

        var freeIntervals = intervalResolver.ResolveFreeIntervals(new StaffFreeIntervalRequest(
            Date: springForwardDate,
            BusinessTimeZoneId: NewYorkTz,
            BusinessOperatingSchedule: new EffectiveDateSchedule(
                springForwardDate,
                false,
                null,
                [new EffectiveTimeRange(new TimeOnly(1, 0), new TimeOnly(4, 0))]),
            StaffSchedules:
            [
                new StaffScheduleWindow(DayOfWeek.Sunday, new TimeOnly(1, 0), new TimeOnly(4, 0), null, null)
            ],
            StaffExceptions: [],
            BookedSegments: []));

        var slots = _matcher.FindAvailableSlots(new SequentialAvailabilityRequest(
            Date: springForwardDate,
            BusinessTimeZoneId: NewYorkTz,
            Services: [new RequestedServiceSegment(Service1Id, 60, StaffAId, [StaffAId])],
            StaffFreeIntervals: new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>
            {
                [StaffAId] = freeIntervals
            },
            SlotIntervalMinutes: 60,
            MinLeadTimeMinutes: 0,
            MaxAdvanceDays: 30,
            ReferenceUtcNow: new DateTimeOffset(2026, 3, 8, 4, 0, 0, TimeSpan.Zero)));

        // Real elapsed shift is 06:00Z..08:00Z (2h): 01:00 EST (06:00Z) and 03:00 EDT (07:00Z).
        Assert.Equal(2, slots.Count);
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 6, 0, 0, TimeSpan.Zero), slots[0].StartsAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 7, 0, 0, TimeSpan.Zero), slots[1].StartsAtUtc);
    }

    [Fact]
    public void FindAvailableSlots_InvalidInputs_ThrowAppValidationException()
    {
        var date = new DateOnly(2026, 12, 5);
        var validServices = new[] { new RequestedServiceSegment(Service1Id, 30, StaffAId, [StaffAId]) };
        var intervals = new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>();

        var emptyServicesEx = Assert.Throws<AppValidationException>(() => _matcher.FindAvailableSlots(
            new SequentialAvailabilityRequest(date, ColomboTz, [], intervals, 15, 0, 30, ColomboUtc(date, 8, 0))));
        Assert.True(emptyServicesEx.Errors.ContainsKey("services"));

        var badDurationEx = Assert.Throws<AppValidationException>(() => _matcher.FindAvailableSlots(
            new SequentialAvailabilityRequest(
                date,
                ColomboTz,
                [new RequestedServiceSegment(Service1Id, 0, StaffAId, [StaffAId])],
                intervals,
                15,
                0,
                30,
                ColomboUtc(date, 8, 0))));
        Assert.True(badDurationEx.Errors.ContainsKey("services"));

        var badStepEx = Assert.Throws<AppValidationException>(() => _matcher.FindAvailableSlots(
            new SequentialAvailabilityRequest(date, ColomboTz, validServices, intervals, 0, 0, 30, ColomboUtc(date, 8, 0))));
        Assert.True(badStepEx.Errors.ContainsKey("slotIntervalMinutes"));
    }
}
