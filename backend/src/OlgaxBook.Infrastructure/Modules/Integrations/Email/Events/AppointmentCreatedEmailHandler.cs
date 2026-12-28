using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Email;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Integrations.Email.Events;

public sealed class AppointmentCreatedEmailHandler
    : IEventHandler<AppointmentCreatedEvent>
{
    private readonly OlgaxBookDbContext _dbContext;
    private readonly IBusinessSettingsReader _settingsReader;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<AppointmentCreatedEmailHandler> _logger;

    public AppointmentCreatedEmailHandler(
        OlgaxBookDbContext dbContext,
        IBusinessSettingsReader settingsReader,
        IEmailSender emailSender,
        ILogger<AppointmentCreatedEmailHandler> logger)
    {
        _dbContext = dbContext;
        _settingsReader = settingsReader;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task HandleAsync(
        AppointmentCreatedEvent @event,
        CancellationToken cancellationToken = default)
    {
        var settings = await _settingsReader.GetEffectiveSettingsAsync(
            @event.BusinessId,
            cancellationToken);

        var policies = settings.NotificationPolicies;

        if (!policies.EmailEnabled || !policies.SendConfirmationEmail)
        {
            _logger.LogInformation(
                "Appointment confirmation email disabled for business {BusinessId}.",
                @event.BusinessId);

            return;
        }

        var appointment = await _dbContext.Appointments
            .Include(a => a.Business)
            .Include(a => a.BusinessCustomer)
            .Include(a => a.AppointmentServices)
            .FirstOrDefaultAsync(
                a => a.Id == @event.AppointmentId
                     && a.BusinessId == @event.BusinessId,
                cancellationToken);

        if (appointment is null)
        {
            _logger.LogWarning(
                "Appointment {AppointmentId} was not found for confirmation email.",
                @event.AppointmentId);

            return;
        }

        var recipient = appointment.BusinessCustomer?.Email?.Trim();

        if (string.IsNullOrWhiteSpace(recipient) || recipient.Length > 256)
        {
            _logger.LogWarning(
                "Confirmation email skipped because appointment {AppointmentId} has a missing or invalid customer email length.",
                @event.AppointmentId);

            return;
        }

        var notification = new Notification
        {
            BusinessId = appointment.BusinessId,
            AppointmentId = appointment.Id,
            BusinessCustomerId = appointment.BusinessCustomerId,
            Channel = NotificationChannel.Email,
            NotificationType = NotificationType.AppointmentConfirmation,
            Status = NotificationStatus.Pending,
            Recipient = recipient,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _dbContext.Notifications.Add(notification);
        await _dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            var serviceNames = appointment.AppointmentServices
                .OrderBy(s => s.SequenceOrder)
                .Select(s => s.ServiceNameSnapshot)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .ToArray();

            var serviceName = serviceNames.Length > 0
                ? string.Join(", ", serviceNames)
                : "Appointment";

            var email = AppointmentEmailTemplates.Confirmation(
                recipient,
                appointment.BusinessCustomer!.FullName,
                appointment.Business.Name,
                serviceName,
                appointment.StartAt,
                appointment.EndAt,
                appointment.Business.TimeZone);

            await _emailSender.SendAsync(email, cancellationToken);

            notification.Status = NotificationStatus.Sent;
            notification.SentAt = DateTimeOffset.UtcNow;

            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Appointment confirmation email sent for appointment {AppointmentId}.",
                appointment.Id);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            notification.Status = NotificationStatus.Failed;

            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (Exception saveException)
            {
                _logger.LogError(
                    saveException,
                    "Failed to save notification failure status for appointment {AppointmentId}.",
                    appointment.Id);
            }

            _logger.LogError(
                exception,
                "Failed to send appointment confirmation email for appointment {AppointmentId}.",
                appointment.Id);
        }
    }
}
