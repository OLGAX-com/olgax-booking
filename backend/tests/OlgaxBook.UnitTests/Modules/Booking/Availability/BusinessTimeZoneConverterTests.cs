using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Booking.Availability;

namespace OlgaxBook.UnitTests.Modules.Booking.Availability;

public sealed class BusinessTimeZoneConverterTests
{
    private const string ColomboTz = "Asia/Colombo";
    private const string NewYorkTz = "America/New_York";

    [Fact]
    public void GetLocalDayBoundsUtc_AsiaColombo_HandlesUtcMidnightOffsetAccurately()
    {
        // Asia/Colombo is UTC+05:30: 2026-12-05 00:00 +05:30 == 2026-12-04 18:30Z
        var date = new DateOnly(2026, 12, 5);

        var bounds = BusinessTimeZoneConverter.GetLocalDayBoundsUtc(date, ColomboTz);

        Assert.Equal(new DateTimeOffset(2026, 12, 4, 18, 30, 0, TimeSpan.Zero), bounds.StartAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 18, 30, 0, TimeSpan.Zero), bounds.EndAtUtc);
        Assert.Equal(TimeSpan.FromHours(24), bounds.Duration);
    }

    [Fact]
    public void GetLocalDayBoundsUtc_SpringForwardDst_Returns23HourWindow()
    {
        // US Eastern DST starts Sunday 2026-03-08 at 02:00 EST -> 03:00 EDT
        var springForwardDate = new DateOnly(2026, 3, 8);

        var bounds = BusinessTimeZoneConverter.GetLocalDayBoundsUtc(springForwardDate, NewYorkTz);

        Assert.Equal(new DateTimeOffset(2026, 3, 8, 5, 0, 0, TimeSpan.Zero), bounds.StartAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 3, 9, 4, 0, 0, TimeSpan.Zero), bounds.EndAtUtc);
        Assert.Equal(TimeSpan.FromHours(23), bounds.Duration);
    }

    [Fact]
    public void GetLocalDayBoundsUtc_FallBackDst_Returns25HourWindow()
    {
        // US Eastern DST ends Sunday 2026-11-01 at 02:00 EDT -> 01:00 EST
        var fallBackDate = new DateOnly(2026, 11, 1);

        var bounds = BusinessTimeZoneConverter.GetLocalDayBoundsUtc(fallBackDate, NewYorkTz);

        Assert.Equal(new DateTimeOffset(2026, 11, 1, 4, 0, 0, TimeSpan.Zero), bounds.StartAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 11, 2, 5, 0, 0, TimeSpan.Zero), bounds.EndAtUtc);
        Assert.Equal(TimeSpan.FromHours(25), bounds.Duration);
    }

    [Fact]
    public void ConvertLocalRangeToUtc_SpringForwardSpanningSkippedHour_ComputesExactElapsedUtcDuration()
    {
        var tz = BusinessTimeZoneConverter.ResolveTimeZone(NewYorkTz);
        var date = new DateOnly(2026, 3, 8);

        // 01:00 EST (06:00Z) to 04:00 EDT (08:00Z) is 2 real elapsed hours, not 3
        var interval = BusinessTimeZoneConverter.ConvertLocalRangeToUtc(
            date,
            new TimeOnly(1, 0),
            new TimeOnly(4, 0),
            tz);

        Assert.NotNull(interval);
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 6, 0, 0, TimeSpan.Zero), interval.Value.StartAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 8, 0, 0, TimeSpan.Zero), interval.Value.EndAtUtc);
        Assert.Equal(TimeSpan.FromHours(2), interval.Value.Duration);
    }

    [Fact]
    public void ConvertLocalRangeToUtc_SpringForwardStartInsideSkippedHour_AdvancesToFirstValidInstant()
    {
        var tz = BusinessTimeZoneConverter.ResolveTimeZone(NewYorkTz);
        var date = new DateOnly(2026, 3, 8);

        // 02:30 local does not exist -> advances to 03:00 EDT (07:00Z)
        var interval = BusinessTimeZoneConverter.ConvertLocalRangeToUtc(
            date,
            new TimeOnly(2, 30),
            new TimeOnly(5, 0),
            tz);

        Assert.NotNull(interval);
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 7, 0, 0, TimeSpan.Zero), interval.Value.StartAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 9, 0, 0, TimeSpan.Zero), interval.Value.EndAtUtc);
        Assert.Equal(TimeSpan.FromHours(2), interval.Value.Duration);
    }

    [Fact]
    public void ConvertLocalRangeToUtc_SpringForwardEntirelyInsideSkippedHour_ReturnsNull()
    {
        var tz = BusinessTimeZoneConverter.ResolveTimeZone(NewYorkTz);
        var date = new DateOnly(2026, 3, 8);

        // Both endpoints are inside the 02:00-02:59 gap -> both advance to 03:00 EDT (zero duration)
        var interval = BusinessTimeZoneConverter.ConvertLocalRangeToUtc(
            date,
            new TimeOnly(2, 10),
            new TimeOnly(2, 50),
            tz);

        Assert.Null(interval);
    }

    [Fact]
    public void ConvertLocalRangeToUtc_FallBackSpanningRepeatedHour_IncludesFullContinuousPeriod()
    {
        var tz = BusinessTimeZoneConverter.ResolveTimeZone(NewYorkTz);
        var date = new DateOnly(2026, 11, 1);

        // 00:30 EDT (04:30Z) to 03:00 EST (08:00Z) spans 3.5 real elapsed hours
        var interval = BusinessTimeZoneConverter.ConvertLocalRangeToUtc(
            date,
            new TimeOnly(0, 30),
            new TimeOnly(3, 0),
            tz);

        Assert.NotNull(interval);
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 4, 30, 0, TimeSpan.Zero), interval.Value.StartAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 8, 0, 0, TimeSpan.Zero), interval.Value.EndAtUtc);
        Assert.Equal(TimeSpan.FromHours(3.5), interval.Value.Duration);
    }

    [Fact]
    public void ConvertLocalRangeToUtc_FallBackWithAmbiguousStartAndEnd_DoesNotInvert()
    {
        var tz = BusinessTimeZoneConverter.ResolveTimeZone(NewYorkTz);
        var date = new DateOnly(2026, 11, 1);

        // Start uses earlier EDT offset (01:30 EDT = 05:30Z); End uses later EST offset (01:45 EST = 06:45Z)
        var interval = BusinessTimeZoneConverter.ConvertLocalRangeToUtc(
            date,
            new TimeOnly(1, 30),
            new TimeOnly(1, 45),
            tz);

        Assert.NotNull(interval);
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 5, 30, 0, TimeSpan.Zero), interval.Value.StartAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 6, 45, 0, TimeSpan.Zero), interval.Value.EndAtUtc);
        Assert.Equal(TimeSpan.FromMinutes(75), interval.Value.Duration);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Invalid/Timezone")]
    public void ResolveTimeZone_InvalidIdentifier_ThrowsAppValidationException(string timeZoneId)
    {
        var ex = Assert.Throws<AppValidationException>(
            () => BusinessTimeZoneConverter.ResolveTimeZone(timeZoneId));

        Assert.True(ex.Errors.ContainsKey("timeZone"));
    }
}
