namespace OlgaxBook.Application.Common.Exceptions;

public sealed class ForbiddenException : AppException
{
    public const string DefaultMessage = "You do not have permission to perform this action.";

    public ForbiddenException()
        : base(DefaultMessage)
    {
    }

    public ForbiddenException(string message, string? errorCode = null)
        : base(message, errorCode)
    {
    }

    public ForbiddenException(string message, Exception? innerException, string? errorCode = null)
        : base(message, innerException, errorCode)
    {
    }
}

