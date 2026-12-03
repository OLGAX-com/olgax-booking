namespace OlgaxBook.Application.Common.Exceptions;

/// <summary>
/// Base type for application-layer exceptions mapped to API error responses.
/// </summary>
/// <remarks>
/// For explicitly mapped subclasses, <see cref="Exception.Message"/> and <see cref="ErrorCode"/>
/// are returned directly to external API clients in ProblemDetails responses and must remain
/// client-safe. Never include stack traces, SQL or database errors, secrets, internal diagnostics,
/// or cross-tenant existence hints in client-facing messages or error codes; place internal
/// diagnostic details in <see cref="Exception.InnerException"/> and server-side logs only.
/// </remarks>
public abstract class AppException : Exception
{
    /// <summary>
    /// Optional machine-readable error code that may be returned to API clients when non-empty
    /// on explicitly mapped 4xx application exceptions.
    /// </summary>
    public string? ErrorCode { get; }

    protected AppException(string message, string? errorCode = null)
        : base(message)
    {
        ErrorCode = errorCode;
    }

    protected AppException(string message, Exception? innerException, string? errorCode = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
    }
}

