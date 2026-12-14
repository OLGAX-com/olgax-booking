using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.BusinessManagement.Settings.Services;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Domain.BusinessManagement;

namespace OlgaxBook.UnitTests.Modules.BusinessManagement;

public sealed class BusinessSettingsValidatorTests
{
    private readonly BusinessSettingsValidator _validator = new();

    private static UpdateBusinessSettingsRequest CreateValidRequest() =>
        new(
            new BookingPoliciesDto(
                PublicBookingEnabled: true,
                MinLeadTimeMinutes: BusinessSettingsDefaults.MinLeadTimeMinutes,
                MaxAdvanceDays: BusinessSettingsDefaults.MaxAdvanceDays,
                SlotIntervalMinutes: BusinessSettingsDefaults.SlotIntervalMinutes,
                CancellationNoticeHours: BusinessSettingsDefaults.CancellationNoticeHours,
                RequireDeposit: BusinessSettingsDefaults.RequireDeposit),
            new NotificationPoliciesDto(
                EmailEnabled: BusinessSettingsDefaults.EmailEnabled,
                SendConfirmationEmail: BusinessSettingsDefaults.SendConfirmationEmail,
                SendReminderEmail: BusinessSettingsDefaults.SendReminderEmail,
                ReminderLeadHours: BusinessSettingsDefaults.ReminderLeadHours));

    [Fact]
    public void ValidateAndThrow_WithValidRequest_DoesNotThrow()
    {
        var ex = Record.Exception(() => _validator.ValidateAndThrow(CreateValidRequest()));

        Assert.Null(ex);
    }

    [Fact]
    public void ValidateAndThrow_WithNullRequest_ThrowsAppValidationExceptionForRequest()
    {
        var ex = Assert.Throws<AppValidationException>(() => _validator.ValidateAndThrow(null));

        Assert.True(ex.Errors.ContainsKey("request"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(43201)]
    public void ValidateAndThrow_WithOutOfRangeMinLeadTime_ThrowsForCamelCaseField(int minLeadTimeMinutes)
    {
        var valid = CreateValidRequest();
        var invalid = valid with
        {
            BookingPolicies = valid.BookingPolicies! with { MinLeadTimeMinutes = minLeadTimeMinutes },
        };

        var ex = Assert.Throws<AppValidationException>(() => _validator.ValidateAndThrow(invalid));

        Assert.True(ex.Errors.ContainsKey("bookingPolicies.minLeadTimeMinutes"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(366)]
    public void ValidateAndThrow_WithOutOfRangeMaxAdvanceDays_ThrowsForCamelCaseField(int maxAdvanceDays)
    {
        var valid = CreateValidRequest();
        var invalid = valid with
        {
            BookingPolicies = valid.BookingPolicies! with { MaxAdvanceDays = maxAdvanceDays },
        };

        var ex = Assert.Throws<AppValidationException>(() => _validator.ValidateAndThrow(invalid));

        Assert.True(ex.Errors.ContainsKey("bookingPolicies.maxAdvanceDays"));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(90)]
    public void ValidateAndThrow_WithUnsupportedSlotInterval_ThrowsForCamelCaseField(int slotIntervalMinutes)
    {
        var valid = CreateValidRequest();
        var invalid = valid with
        {
            BookingPolicies = valid.BookingPolicies! with { SlotIntervalMinutes = slotIntervalMinutes },
        };

        var ex = Assert.Throws<AppValidationException>(() => _validator.ValidateAndThrow(invalid));

        Assert.True(ex.Errors.ContainsKey("bookingPolicies.slotIntervalMinutes"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(169)]
    public void ValidateAndThrow_WithOutOfRangeReminderLeadHours_ThrowsForCamelCaseField(int reminderLeadHours)
    {
        var valid = CreateValidRequest();
        var invalid = valid with
        {
            NotificationPolicies = valid.NotificationPolicies! with { ReminderLeadHours = reminderLeadHours },
        };

        var ex = Assert.Throws<AppValidationException>(() => _validator.ValidateAndThrow(invalid));

        Assert.True(ex.Errors.ContainsKey("notificationPolicies.reminderLeadHours"));
    }
}
