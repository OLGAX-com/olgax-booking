using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Notifications;

/// <summary>
/// Persistence contract for business-scoped notification log querying and <c>Q19</c> manual resend transitions.
/// </summary>
public interface INotificationStore
{
    Task<bool> BusinessExistsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<Guid?> GetLinkedStaffMemberIdAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<NotificationResponse>> ListAsync(
        NotificationListFilter filter,
        CancellationToken cancellationToken = default);

    Task<NotificationResendContext?> GetResendContextAsync(
        Guid businessId,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically transitions an existing <c>Failed</c> notification row to <c>Pending</c> (<c>Q19</c>),
    /// returning <c>false</c> if the row is no longer in <see cref="NotificationStatus.Failed"/>.
    /// </summary>
    Task<bool> TryBeginResendAsync(
        Guid businessId,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task<NotificationResponse> CompleteResendAsync(
        Guid businessId,
        Guid notificationId,
        NotificationStatus finalStatus,
        DateTimeOffset? sentAtUtc,
        CancellationToken cancellationToken = default);
}
