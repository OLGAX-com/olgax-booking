
using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Common.Interfaces;

public interface IEmailSender
{
    Task SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken = default);
}
