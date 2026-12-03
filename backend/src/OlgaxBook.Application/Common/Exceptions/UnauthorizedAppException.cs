namespace OlgaxBook.Application.Common.Exceptions;

public sealed class UnauthorizedAppException : AppException
{
    public const string DefaultMessage = "Authentication is required to access this resource.";

    public UnauthorizedAppException()
        : base(DefaultMessage)
    {
    }

    public UnauthorizedAppException(string message, string? errorCode = null)
        : base(message, errorCode)
    {
    }

    public UnauthorizedAppException(string message, Exception? innerException, string? errorCode = null)
        : base(message, innerException, errorCode)
    {
    }
}

