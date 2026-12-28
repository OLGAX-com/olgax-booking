using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Email;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Integrations.Email.Events;

public sealed class MemberInvitedEmailHandler
    : IEventHandler<BusinessInvitationCreatedEvent>
{
    private const string DefaultFrontendBaseUrl = "http://localhost:5173";

    private readonly OlgaxBookDbContext _dbContext;
    private readonly IBusinessSettingsReader _settingsReader;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MemberInvitedEmailHandler> _logger;

    public MemberInvitedEmailHandler(
        OlgaxBookDbContext dbContext,
        IBusinessSettingsReader settingsReader,
        IEmailSender emailSender,
        IConfiguration configuration,
        ILogger<MemberInvitedEmailHandler> logger)
    {
        _dbContext = dbContext;
        _settingsReader = settingsReader;
        _emailSender = emailSender;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task HandleAsync(
        BusinessInvitationCreatedEvent @event,
        CancellationToken cancellationToken = default)
    {
        var settings = await _settingsReader.GetEffectiveSettingsAsync(
            @event.BusinessId,
            cancellationToken);

        if (!settings.NotificationPolicies.EmailEnabled)
        {
            _logger.LogInformation(
                "Member invitation email disabled for business {BusinessId}.",
                @event.BusinessId);
            return;
        }

        var invitation = await _dbContext.BusinessInvitations
            .Include(i => i.Business)
            .FirstOrDefaultAsync(
                i => i.Id == @event.InvitationId
                     && i.BusinessId == @event.BusinessId,
                cancellationToken);

        if (invitation is null)
        {
            _logger.LogWarning(
                "Invitation {InvitationId} was not found for member invitation email.",
                @event.InvitationId);
            return;
        }

        var recipient = !string.IsNullOrWhiteSpace(@event.InviteeEmail)
            ? @event.InviteeEmail.Trim()
            : invitation.Email?.Trim();

        if (string.IsNullOrWhiteSpace(recipient) || recipient.Length > 256)
        {
            _logger.LogWarning(
                "Member invitation email skipped because invitation {InvitationId} has a missing or invalid recipient email length.",
                invitation.Id);
            return;
        }

        var notification = new Notification
        {
            BusinessId = invitation.BusinessId,
            Channel = NotificationChannel.Email,
            NotificationType = NotificationType.MemberInvitation,
            Status = NotificationStatus.Pending,
            Recipient = recipient,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _dbContext.Notifications.Add(notification);
        await _dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            var invitationUrl = ResolveInvitationUrl(@event.InvitationUrl, invitation.Id);

            var email = AppointmentEmailTemplates.MemberInvitation(
                recipient,
                invitation.Business.Name,
                invitation.Role.ToString(),
                invitationUrl,
                invitation.ExpiresAt);

            await _emailSender.SendAsync(email, cancellationToken);

            notification.Status = NotificationStatus.Sent;
            notification.SentAt = DateTimeOffset.UtcNow;

            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Member invitation email sent for invitation {InvitationId}.",
                invitation.Id);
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
                    "Failed to save notification failure status for invitation {InvitationId}.",
                    invitation.Id);
            }

            _logger.LogError(
                exception,
                "Failed to send member invitation email for invitation {InvitationId}.",
                invitation.Id);
        }
    }

    private string ResolveInvitationUrl(string? eventInvitationUrl, Guid invitationId)
    {
        if (!string.IsNullOrWhiteSpace(eventInvitationUrl))
        {
            return eventInvitationUrl.Trim();
        }

        var baseUrl = _configuration["App:FrontendBaseUrl"]
            ?? _configuration["Frontend:BaseUrl"]
            ?? DefaultFrontendBaseUrl;

        return $"{baseUrl.TrimEnd('/')}/invitations/accept?invitationId={invitationId}";
    }
}
