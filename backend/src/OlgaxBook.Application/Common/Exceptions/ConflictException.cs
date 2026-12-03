namespace OlgaxBook.Application.Common.Exceptions;

public sealed class ConflictException : AppException
{
    public ConflictException(string message, string? errorCode = null)
        : base(message, errorCode)
    {
    }

    public ConflictException(string message, Exception? innerException, string? errorCode = null)
        : base(message, innerException, errorCode)
    {
    }
}

