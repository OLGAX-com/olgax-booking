using Microsoft.AspNetCore.Identity;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Modules.Platform.Identity;

/// <summary>
/// ASP.NET Core Identity backing store for email confirmation tokens and status updates.
/// Reuses the existing <c>asp_net_users.email_confirmed</c> column without schema changes.
/// </summary>
public sealed class IdentityEmailVerificationStore : IEmailVerificationStore
{
    private readonly UserManager<ApplicationUser> _userManager;

    public IdentityEmailVerificationStore(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<VerificationUserSnapshot?> FindByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await _userManager.FindByIdAsync(userId.ToString());
        return user is null ? null : MapSnapshot(user);
    }

    public async Task<VerificationUserSnapshot?> FindByEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await _userManager.FindByEmailAsync(normalizedEmail);
        return user is null ? null : MapSnapshot(user);
    }

    public async Task<string?> GenerateEmailConfirmationTokenAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return null;
        }

        return await _userManager.GenerateEmailConfirmationTokenAsync(user);
    }

    public async Task<bool> ConfirmEmailAsync(
        Guid userId,
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return false;
        }

        var result = await _userManager.ConfirmEmailAsync(user, rawToken);
        return result.Succeeded;
    }

    private static VerificationUserSnapshot MapSnapshot(ApplicationUser user) =>
        new(
            user.Id,
            user.FullName,
            user.Email!,
            user.IsActive,
            user.EmailConfirmed);
}
