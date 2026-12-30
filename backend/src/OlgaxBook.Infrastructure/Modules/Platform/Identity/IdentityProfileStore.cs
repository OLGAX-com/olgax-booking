using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Infrastructure.Persistence;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Modules.Platform.Identity;

public sealed class IdentityProfileStore(UserManager<ApplicationUser> users, OlgaxBookDbContext db) : IProfileStore
{
    private async Task<ApplicationUser> LoadAsync(Guid id, CancellationToken ct)
    {
        var user = await users.Users.SingleOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new UnauthorizedAppException();
        if (!user.IsActive)
        {
            throw new ForbiddenException("Your account is suspended or inactive.");
        }
        return user;
    }

    public async Task RenameAsync(Guid id, string name, CancellationToken ct)
    {
        var user = await LoadAsync(id, ct);
        user.FullName = name;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        EnsureSuccess(await users.UpdateAsync(user), "fullName");
    }

    public async Task ChangePasswordAsync(Guid id, string currentPassword, string newPassword, CancellationToken ct)
    {
        var user = await LoadAsync(id, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = DateTimeOffset.UtcNow;
        user.UpdatedAt = now;
        var result = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        EnsureSuccess(result, "newPassword");
        await db.RefreshTokens.Where(t => t.UserId == id && t.RevokedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(t => t.RevokedAt, now), ct);
        await transaction.CommitAsync(ct);
    }

    private static void EnsureSuccess(IdentityResult result, string field)
    {
        if (result.Succeeded) return;
        var error = result.Errors.First();
        if (error.Code == "ConcurrencyFailure")
            throw new ConflictException("Your account changed. Reload the page and try again.");
        if (error.Code == "PasswordMismatch")
            throw AppValidationException.ForField("currentPassword", "Current password is incorrect.");
        throw AppValidationException.ForField(field, error.Description);
    }
}
