
using System.Net;
using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Common.Email;

public static class AppointmentEmailTemplates
{
    public static EmailMessage Confirmation(
        string to, string customerName, string businessName,
        string serviceName, DateTimeOffset startAt,
        DateTimeOffset endAt, string timeZoneId)
        => CreateAppointmentEmail(
            to, customerName, businessName, serviceName,
            startAt, endAt, timeZoneId,
            "Appointment confirmed",
            "Your appointment has been confirmed.",
            "We look forward to seeing you.");

    public static EmailMessage Rescheduled(
        string to, string customerName, string businessName,
        string serviceName, DateTimeOffset startAt,
        DateTimeOffset endAt, string timeZoneId)
        => CreateAppointmentEmail(
            to, customerName, businessName, serviceName,
            startAt, endAt, timeZoneId,
            "Appointment rescheduled",
            "Your appointment has been rescheduled.",
            "Please note your updated appointment time.");

    public static EmailMessage Cancellation(
        string to, string customerName, string businessName,
        string serviceName, DateTimeOffset startAt,
        DateTimeOffset endAt, string timeZoneId)
        => CreateAppointmentEmail(
            to, customerName, businessName, serviceName,
            startAt, endAt, timeZoneId,
            "Appointment cancelled",
            "Your appointment has been cancelled.",
            "Please contact the business if you have questions.");

    public static EmailMessage Reminder(
        string to, string customerName, string businessName,
        string serviceName, DateTimeOffset startAt,
        DateTimeOffset endAt, string timeZoneId)
        => CreateAppointmentEmail(
            to, customerName, businessName, serviceName,
            startAt, endAt, timeZoneId,
            "Appointment reminder",
            "Upcoming appointment reminder.",
            "This is a friendly reminder about your scheduled appointment.");

    public static EmailMessage MemberInvitation(
        string to,
        string businessName,
        string role,
        string invitationUrl,
        DateTimeOffset expiresAt)
    {
        var safeBusiness = WebUtility.HtmlEncode(businessName);
        var safeRole = WebUtility.HtmlEncode(role);
        var safeUrl = WebUtility.HtmlEncode(invitationUrl);

        var html = $"""
            <!DOCTYPE html>
            <html>
            <body style="font-family: Arial, sans-serif; color: #333;">
                <h2>You're invited!</h2>
                <p>You have been invited to join <strong>{safeBusiness}</strong>.</p>
                <p>Your assigned role is: {safeRole}</p>
                <p>
                    <a href="{safeUrl}"
                       style="background: #2563eb; color: white;
                       padding: 12px 20px; text-decoration: none;">
                        Accept Invitation
                    </a>
                </p>
                <p>Invitation expires: {expiresAt:dd MMM yyyy HH:mm} UTC</p>
                <p>If you were not expecting this invitation, you can ignore this email.</p>
                <hr />
                <small>Olgax Book</small>
            </body>
            </html>
            """;

        return new EmailMessage(
            To: to,
            Subject: $"Invitation to join {businessName}",
            HtmlBody: html);
    }

    private static EmailMessage CreateAppointmentEmail(
        string to,
        string customerName,
        string businessName,
        string serviceName,
        DateTimeOffset startAt,
        DateTimeOffset endAt,
        string timeZoneId,
        string subject,
        string heading,
        string message)
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);

        var localStart = TimeZoneInfo.ConvertTime(startAt, timeZone);
        var localEnd = TimeZoneInfo.ConvertTime(endAt, timeZone);

        var html = $"""
            <!DOCTYPE html>
            <html>
            <body style="font-family: Arial, sans-serif; color: #333;">
                <h2>{heading}</h2>
                <p>Hello {WebUtility.HtmlEncode(customerName)},</p>
                <p>{message}</p>
                <h3>Appointment details</h3>
                <p><strong>Business:</strong> {WebUtility.HtmlEncode(businessName)}</p>
                <p><strong>Service:</strong> {WebUtility.HtmlEncode(serviceName)}</p>
                <p><strong>Date:</strong> {localStart:dddd, dd MMMM yyyy}</p>
                <p><strong>Start:</strong> {localStart:hh:mm tt}</p>
                <p><strong>End:</strong> {localEnd:hh:mm tt}</p>
                <p><strong>Time zone:</strong> {WebUtility.HtmlEncode(timeZoneId)}</p>
                <p>Thank you for choosing {WebUtility.HtmlEncode(businessName)}.</p>
                <hr />
                <small>Olgax Book</small>
            </body>
            </html>
            """;

        return new EmailMessage(
            To: to,
            Subject: subject,
            HtmlBody: html);
    }
}
