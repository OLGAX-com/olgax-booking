using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Common.Validation;

/// <summary>
/// Reusable shared application-layer validation rules aligned with Olgax Book
/// API conventions (pagination bounds, date/time ranges, text lengths, and MVP LKR currency).
/// </summary>
public static class CommonValidationRules
{
    /// <summary>
    /// Enabled ISO 4217 currency code for MVP (per architecture decision D6).
    /// </summary>
    public const string MvpCurrencyCode = "LKR";

    /// <summary>
    /// Validates <see cref="PaginationQuery"/> bounds without throwing immediately,
    /// allowing pagination errors to be combined with filter and sorting errors.
    /// </summary>
    public static ValidationErrorBuilder ValidatePagination(
        this ValidationErrorBuilder errors,
        PaginationQuery pagination)
    {
        ArgumentNullException.ThrowIfNull(errors);
        ArgumentNullException.ThrowIfNull(pagination);

        var hasPageError = false;
        var hasPageSizeError = false;

        if (pagination.Page < PaginationQuery.MinPage)
        {
            errors.Add("page", $"Page must be greater than or equal to {PaginationQuery.MinPage}.");
            hasPageError = true;
        }

        if (pagination.PageSize < PaginationQuery.MinPageSize
            || pagination.PageSize > PaginationQuery.MaxPageSize)
        {
            errors.Add(
                "pageSize",
                $"Page size must be between {PaginationQuery.MinPageSize} and {PaginationQuery.MaxPageSize}.");
            hasPageSizeError = true;
        }

        if (!hasPageError
            && !hasPageSizeError
            && (long)(pagination.Page - 1) * pagination.PageSize > int.MaxValue)
        {
            errors.Add("page", "The requested page exceeds the maximum supported offset.");
        }

        return errors;
    }

    /// <summary>
    /// Validates that <paramref name="startDate"/> is not after <paramref name="endDate"/>
    /// when both dates are provided.
    /// </summary>
    public static ValidationErrorBuilder ValidateDateRange(
        this ValidationErrorBuilder errors,
        DateOnly? startDate,
        DateOnly? endDate,
        string startField = "startDate",
        string endField = "endDate")
    {
        ArgumentNullException.ThrowIfNull(errors);

        if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
        {
            errors.Add(startField, $"{startField} cannot be after {endField}.");
        }

        return errors;
    }

    /// <summary>
    /// Validates that <paramref name="startTime"/> is strictly earlier than
    /// <paramref name="endTime"/> (per architecture decision D3).
    /// </summary>
    public static ValidationErrorBuilder ValidateTimeRange(
        this ValidationErrorBuilder errors,
        TimeOnly startTime,
        TimeOnly endTime,
        string startField = "startTime",
        string endField = "endTime")
    {
        ArgumentNullException.ThrowIfNull(errors);

        if (startTime >= endTime)
        {
            errors.Add(startField, $"{startField} must be earlier than {endField}.");
        }

        return errors;
    }

    /// <summary>
    /// Validates that a required text field is non-empty and within <paramref name="maxLength"/>.
    /// </summary>
    public static ValidationErrorBuilder ValidateRequiredText(
        this ValidationErrorBuilder errors,
        string? value,
        string field,
        string displayName,
        int maxLength)
    {
        ArgumentNullException.ThrowIfNull(errors);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 1);

        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add(field, $"{displayName} is required.");
        }
        else if (value.Trim().Length > maxLength)
        {
            errors.Add(field, $"{displayName} must not exceed {maxLength} characters.");
        }

        return errors;
    }

    /// <summary>
    /// Validates that an integer field is strictly greater than zero (e.g., service duration).
    /// </summary>
    public static ValidationErrorBuilder ValidatePositive(
        this ValidationErrorBuilder errors,
        int value,
        string field,
        string displayName)
    {
        ArgumentNullException.ThrowIfNull(errors);

        if (value <= 0)
        {
            errors.Add(field, $"{displayName} must be greater than zero.");
        }

        return errors;
    }

    /// <summary>
    /// Validates that a monetary amount is zero or greater.
    /// </summary>
    public static ValidationErrorBuilder ValidateNonNegative(
        this ValidationErrorBuilder errors,
        decimal value,
        string field,
        string displayName)
    {
        ArgumentNullException.ThrowIfNull(errors);

        if (value < 0m)
        {
            errors.Add(field, $"{displayName} cannot be negative.");
        }

        return errors;
    }

    /// <summary>
    /// Validates an ISO 4217 currency code against the enabled MVP currency (LKR per D6).
    /// </summary>
    public static ValidationErrorBuilder ValidateAllowedCurrency(
        this ValidationErrorBuilder errors,
        string? currency,
        string field = "currency")
    {
        ArgumentNullException.ThrowIfNull(errors);

        var normalized = currency?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalized))
        {
            errors.Add(field, "Currency is required.");
        }
        else if (normalized.Length != 3 || !normalized.All(char.IsAsciiLetterUpper))
        {
            errors.Add(field, "Currency must be a valid 3-letter ISO 4217 code.");
        }
        else if (!string.Equals(normalized, MvpCurrencyCode, StringComparison.Ordinal))
        {
            errors.Add(field, $"Only {MvpCurrencyCode} is supported in the current version.");
        }

        return errors;
    }
}
