namespace OlgaxBook.Application.Common.Exceptions;

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message, string? errorCode = null)
        : base(message, errorCode)
    {
    }

    public NotFoundException(string message, Exception? innerException, string? errorCode = null)
        : base(message, innerException, errorCode)
    {
    }

    public static NotFoundException ForResource(string resourceName, object resourceKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);
        ArgumentNullException.ThrowIfNull(resourceKey);

        return new NotFoundException($"{resourceName} '{resourceKey}' was not found.");
    }
}

