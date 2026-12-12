using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.Application.Common.Validation;

/// <summary>
/// Accumulates user-facing field validation errors across multiple rules so an
/// endpoint can return all discoverable errors in a single HTTP 400
/// ValidationProblemDetails response.
/// </summary>
public sealed class ValidationErrorBuilder
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets a value indicating whether at least one validation error has been recorded.
    /// </summary>
    public bool HasErrors => _errors.Count > 0;

    /// <summary>
    /// Adds a validation error message for the specified camelCase field name.
    /// </summary>
    public ValidationErrorBuilder Add(string field, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        if (!_errors.TryGetValue(field, out var messages))
        {
            messages = [];
            _errors[field] = messages;
        }

        messages.Add(message);
        return this;
    }

    /// <summary>
    /// Conditionally adds a validation error when <paramref name="condition"/> is true.
    /// </summary>
    public ValidationErrorBuilder AddIf(bool condition, string field, string message)
    {
        if (condition)
        {
            Add(field, message);
        }

        return this;
    }

    /// <summary>
    /// Builds an immutable dictionary of field names to error message arrays.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> Build()
    {
        var result = new Dictionary<string, string[]>(_errors.Count, StringComparer.Ordinal);
        foreach (var (field, messages) in _errors)
        {
            result[field] = [.. messages];
        }

        return result;
    }

    /// <summary>
    /// Throws <see cref="AppValidationException"/> if any validation errors were recorded.
    /// </summary>
    public void ThrowIfHasErrors(string? message = null, string? errorCode = null)
    {
        if (HasErrors)
        {
            throw new AppValidationException(Build(), message, errorCode);
        }
    }
}
