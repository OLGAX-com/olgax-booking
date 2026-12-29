using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.Integrations.Notifications;

/// <summary>
/// Application use-case contract for listing business notification delivery history
/// and manually resending <c>Failed</c> notifications (<c>M4-F03</c> / <c>T-M4F03-1</c>).
/// </summary>
public interface INotificationService
{
    Task<PagedResponse<NotificationResponse>> ListAsync(
        Guid businessId,
        ListNotificationsQuery query,
        CancellationToken cancellationToken = default);

    Task<NotificationResponse> ResendAsync(
        Guid businessId,
        Guid notificationId,
        CancellationToken cancellationToken = default);
}
