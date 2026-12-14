using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Validation;

namespace OlgaxBook.UnitTests.Common;

public sealed class ValidationHelpersTests
{
    [Fact]
    public void ValidationErrorBuilder_ThrowIfHasErrors_DoesNotThrow_WhenEmpty()
    {
        var builder = new ValidationErrorBuilder();

        Assert.False(builder.HasErrors);
        Assert.Null(Record.Exception(() => builder.ThrowIfHasErrors()));
    }

    [Fact]
    public void ValidationErrorBuilder_AccumulatesMultipleFieldErrorsIntoSingleException()
    {
        var builder = new ValidationErrorBuilder()
            .Add("name", "Name is required.")
            .AddIf(true, "durationMinutes", "Duration must be greater than zero.")
            .AddIf(false, "ignoredField", "Should not be added.");

        Assert.True(builder.HasErrors);

        var ex = Assert.Throws<AppValidationException>(() => builder.ThrowIfHasErrors());

        Assert.Equal(2, ex.Errors.Count);
        Assert.Equal(["Name is required."], ex.Errors["name"]);
        Assert.Equal(["Duration must be greater than zero."], ex.Errors["durationMinutes"]);
        Assert.False(ex.Errors.ContainsKey("ignoredField"));
    }

    [Fact]
    public void CommonValidationRules_ValidatePagination_RecordsOutOfRangeErrors()
    {
        var builder = new ValidationErrorBuilder()
            .ValidatePagination(new PaginationQuery(page: 0, pageSize: 200));

        var ex = Assert.Throws<AppValidationException>(() => builder.ThrowIfHasErrors());

        Assert.True(ex.Errors.ContainsKey("page"));
        Assert.True(ex.Errors.ContainsKey("pageSize"));
    }

    [Fact]
    public void CommonValidationRules_ValidateDateRange_RejectsStartAfterEnd()
    {
        var builder = new ValidationErrorBuilder()
            .ValidateDateRange(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 10));

        var ex = Assert.Throws<AppValidationException>(() => builder.ThrowIfHasErrors());

        Assert.True(ex.Errors.ContainsKey("startDate"));
    }

    [Fact]
    public void CommonValidationRules_ValidateTimeRange_RequiresStartStrictlyEarlierThanEnd()
    {
        var equalRange = new ValidationErrorBuilder()
            .ValidateTimeRange(new TimeOnly(9, 0), new TimeOnly(9, 0));
        Assert.Throws<AppValidationException>(() => equalRange.ThrowIfHasErrors());

        var validRange = new ValidationErrorBuilder()
            .ValidateTimeRange(new TimeOnly(9, 0), new TimeOnly(17, 0));
        Assert.False(validRange.HasErrors);
    }

    [Fact]
    public void CommonValidationRules_ValidateRequiredText_Positive_AndNonNegative()
    {
        var builder = new ValidationErrorBuilder()
            .ValidateRequiredText("   ", "name", "Service name", maxLength: 100)
            .ValidatePositive(0, "durationMinutes", "Duration")
            .ValidateNonNegative(-1m, "priceAmount", "Price");

        var ex = Assert.Throws<AppValidationException>(() => builder.ThrowIfHasErrors());

        Assert.Equal(3, ex.Errors.Count);
        Assert.True(ex.Errors.ContainsKey("name"));
        Assert.True(ex.Errors.ContainsKey("durationMinutes"));
        Assert.True(ex.Errors.ContainsKey("priceAmount"));
    }

    [Theory]
    [InlineData("LKR", true)]
    [InlineData(" lkr ", true)]
    [InlineData("USD", false)]
    [InlineData("LK", false)]
    [InlineData("", false)]
    public void CommonValidationRules_ValidateAllowedCurrency_EnforcesMvpLkrOnly(
        string currency,
        bool expectedValid)
    {
        var builder = new ValidationErrorBuilder()
            .ValidateAllowedCurrency(currency);

        Assert.Equal(!expectedValid, builder.HasErrors);
    }
}
