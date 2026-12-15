using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Services;
using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.UnitTests.Modules.BusinessManagement;

public sealed class OperatingHoursValidatorTests
{
    private readonly OperatingHoursValidator _validator = new();

    [Fact]
    public void ValidateAndParse_WithValidSplitShiftsAndClosedDay_ReturnsParsedPeriods()
    {
        var request = new UpdateBusinessOperatingHoursRequest(
        [
            new UpdateDayOperatingHoursRequest(
                "monday",
                [new UpdateOperatingHourPeriodRequest("09:00", "18:00")]),
            new UpdateDayOperatingHoursRequest(
                "tuesday",
                [
                    new UpdateOperatingHourPeriodRequest("09:00", "13:00"),
                    new UpdateOperatingHourPeriodRequest("14:00", "18:00"),
                ]),
            new UpdateDayOperatingHoursRequest("sunday", []),
        ]);

        var parsed = _validator.ValidateAndParse(request);

        Assert.Equal(3, parsed.Count);
        Assert.Equal(DayOfWeek.Monday, parsed[0].DayOfWeek);
        Assert.Equal(new TimeOnly(9, 0), parsed[0].StartTime);
        Assert.Equal(new TimeOnly(18, 0), parsed[0].EndTime);
    }

    [Fact]
    public void ValidateAndParse_WhenClosingNotAfterOpening_ThrowsAppValidationException()
    {
        var request = new UpdateBusinessOperatingHoursRequest(
        [
            new UpdateDayOperatingHoursRequest(
                "wednesday",
                [new UpdateOperatingHourPeriodRequest("17:00", "09:00")]),
        ]);

        var ex = Assert.Throws<AppValidationException>(() =>
            _validator.ValidateAndParse(request));

        Assert.True(ex.Errors.ContainsKey("wednesday"));
    }

    [Fact]
    public void ValidateAndParse_WhenPeriodsOverlapOnSameDay_ThrowsAppValidationException()
    {
        var request = new UpdateBusinessOperatingHoursRequest(
        [
            new UpdateDayOperatingHoursRequest(
                "friday",
                [
                    new UpdateOperatingHourPeriodRequest("09:00", "13:00"),
                    new UpdateOperatingHourPeriodRequest("12:30", "17:00"),
                ]),
        ]);

        var ex = Assert.Throws<AppValidationException>(() =>
            _validator.ValidateAndParse(request));

        Assert.True(ex.Errors.ContainsKey("friday"));
    }

    [Fact]
    public void ValidateAndNormalizeHoliday_WithBlankName_ReturnsNull()
    {
        var result = _validator.ValidateAndNormalizeHoliday(
            new CreateBusinessHolidayRequest(new DateOnly(2026, 12, 25), "   "));

        Assert.Null(result);
    }

    [Fact]
    public void ValidateAndNormalizeHoliday_WithDefaultDate_ThrowsAppValidationException()
    {
        var ex = Assert.Throws<AppValidationException>(() =>
            _validator.ValidateAndNormalizeHoliday(
                new CreateBusinessHolidayRequest(default, "Invalid")));

        Assert.True(ex.Errors.ContainsKey("date"));
    }
}
