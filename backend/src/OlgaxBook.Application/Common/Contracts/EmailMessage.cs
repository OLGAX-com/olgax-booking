
namespace OlgaxBook.Application.Common.Contracts;

public sealed record EmailMessage(
    string To,
    string Subject,
    string HtmlBody);
