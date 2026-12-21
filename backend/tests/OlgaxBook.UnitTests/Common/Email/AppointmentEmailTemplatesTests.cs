
using OlgaxBook.Application.Common.Email;

namespace OlgaxBook.UnitTests.Common.Email;

public class AppointmentEmailTemplatesTests
{
    [Fact]
    public void Confirmation_ConvertsUtcTimeToBusinessTimeZone()
    {
        // Arrange: 10:00 AM UTC = 3:30 PM in Sri Lanka.
        var startAt = new DateTimeOffset(
            2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

        var endAt = startAt.AddHours(1);

        // Act
        var email = AppointmentEmailTemplates.Confirmation(
            to: "test@example.com",
            customerName: "Test Customer",
            businessName: "Test Business",
            serviceName: "Consultation",
            startAt: startAt,
            endAt: endAt,
            timeZoneId: "Asia/Colombo");

        // Assert
        Assert.Contains("03:30", email.HtmlBody);
        Assert.Contains("04:30", email.HtmlBody);
    }
}
