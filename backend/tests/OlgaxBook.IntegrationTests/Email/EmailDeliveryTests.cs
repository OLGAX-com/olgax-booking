
using Microsoft.Extensions.Configuration;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Infrastructure.Modules.Integrations.Email;

namespace OlgaxBook.IntegrationTests.Email;

public class EmailDeliveryTests
{
    [Fact]
    public async Task SendAsync_SendsEmailToMailpit()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Smtp:Host"] = "localhost",
            ["Smtp:Port"] = "1025",
            ["Smtp:FromEmail"] = "no-reply@olgaxbook.local",
            ["Smtp:FromName"] = "Olgax Book",
            ["Smtp:EnableSsl"] = "false"
        };

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        var sender = new SmtpEmailSender(configuration);

        var email = new EmailMessage(
            To: "test@example.com",
            Subject: "Olgax Book SMTP Test",
            HtmlBody: "<h1>Email delivery works!</h1>");

        await sender.SendAsync(email);
    }
}
