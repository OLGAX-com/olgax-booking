using System.Collections.ObjectModel;

namespace OlgaxBook.Application.Common.Exceptions;

/// <summary>
/// Application validation exception carrying user-facing validation failure details.
/// </summary>
/// <remarks>
/// The exception <see cref="Exception.Message"/> and every entry in <see cref="Errors"/> are
/// returned directly to API clients in ValidationProblemDetails responses and must contain only
/// safe, user-facing validation messages without exposing internal, sensitive, or cross-tenant
/// information.
/// </remarks>
public sealed class AppValidationException : AppException
{
    public const string DefaultMessage = "One or more validation errors occurred.";

    private static readonly IReadOnlyDictionary<string, string[]> EmptyErrors =
        new ReadOnlyDictionary<string, string[]>(new Dictionary<string, string[]>(StringComparer.Ordinal));

    /// <summary>
    /// Safe, user-facing validation errors keyed by field name for ValidationProblemDetails responses.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public AppValidationException(string? message = null, string? errorCode = null)
        : base(string.IsNullOrWhiteSpace(message) ? DefaultMessage : message, errorCode)
    {
        Errors = EmptyErrors;
    }

    public AppValidationException(
        IReadOnlyDictionary<string, string[]> errors,
        string? message = null,
        string? errorCode = null)
        : base(string.IsNullOrWhiteSpace(message) ? DefaultMessage : message, errorCode)
    {
        ArgumentNullException.ThrowIfNull(errors);

        var copy = new Dictionary<string, string[]>(errors.Count, StringComparer.Ordinal);
        foreach (var (field, messages) in errors)
        {
            copy[field] = messages is null ? [] : [.. messages];
        }

        Errors = new ReadOnlyDictionary<string, string[]>(copy);
    }

    public static AppValidationException ForField(
        string field,
        string errorMessage,
        string? message = null,
        string? errorCode = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);

        return new AppValidationException(
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                [field] = [errorMessage]
            },
            message,
            errorCode);
    }
}

