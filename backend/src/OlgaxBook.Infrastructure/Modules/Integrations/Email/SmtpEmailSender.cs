using OlgaxBook.Application.Common.Contracts;
using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Configuration;
using OlgaxBook.Application.Common.Interfaces;

namespace OlgaxBook.Infrastructure.Modules.Integrations.Email;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly IConfiguration _configuration;

    public SmtpEmailSender(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken = default)
    {
        var host = _configuration["Smtp:Host"]
            ?? throw new InvalidOperationException("SMTP host is not configured.");

        var port = _configuration.GetValue<int?>("Smtp:Port")
            ?? throw new InvalidOperationException("SMTP port is not configured.");

        var fromEmail = _configuration["Smtp:FromEmail"]
            ?? throw new InvalidOperationException("SMTP sender email is not configured.");

        var fromName = _configuration["Smtp:FromName"] ?? "Olgax Book";
        var enableSsl = _configuration.GetValue<bool>("Smtp:EnableSsl");

        var username = _configuration["Smtp:Username"];
        var password = _configuration["Smtp:Password"];

        using var mailMessage = new MailMessage
        {
            From = new MailAddress(fromEmail, fromName),
            Subject = message.Subject,
            Body = message.HtmlBody,
            IsBodyHtml = true,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8
        };

        mailMessage.To.Add(new MailAddress(message.To));

        using var smtpClient = new SmtpClient(host, port)
        {
            EnableSsl = enableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false
        };

        if (!string.IsNullOrWhiteSpace(username))
        {
            smtpClient.Credentials = new NetworkCredential(
                username,
                password ?? string.Empty);
        }

        await smtpClient.SendMailAsync(mailMessage, cancellationToken);
    }
}
