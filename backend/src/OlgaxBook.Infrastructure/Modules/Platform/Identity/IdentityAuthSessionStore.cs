using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Infrastructure.Persistence;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Modules.Platform.Identity;

/// <summary>
/// Verifies user password hashes through ASP.NET Core Identity and persists hashed
/// refresh tokens to PostgreSQL <c>refresh_tokens</c>.
/// </summary>
public sealed class IdentityAuthSessionStore : IAuthSessionStore
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly OlgaxBookDbContext _dbContext;

    public IdentityAuthSessionStore(
        UserManager<ApplicationUser> userManager,
        OlgaxBookDbContext dbContext)
    {
        _userManager = userManager;
        _dbContext = dbContext;
    }

    public async Task<UserResponse?> VerifyCredentialsAsync(
        string normalizedEmail,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await _userManager.FindByEmailAsync(normalizedEmail);
        if (user is null)
        {
            return null;
        }

        var passwordValid = await _userManager.CheckPasswordAsync(user, password);
        if (!passwordValid)
        {
            return null;
        }

        return new UserResponse(
            user.Id,
            user.FullName,
            user.Email!,
            user.IsActive,
            user.CreatedAt,
            user.EmailConfirmed);
    }

    public async Task StoreRefreshTokenAsync(
        Guid userId,
        Guid tokenFamilyId,
        string tokenHash,
        DateTimeOffset expiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenFamilyId = tokenFamilyId,
            TokenHash = tokenHash,
            ExpiresAt = expiresAtUtc.ToUniversalTime(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        _dbContext.RefreshTokens.Add(refreshToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<StoredRefreshToken?> GetRefreshTokenByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.RefreshTokens
            .AsNoTracking()
            .Where(token => token.TokenHash == tokenHash)
            .Select(token => new StoredRefreshToken(
                token.Id,
                token.UserId,
                token.TokenFamilyId,
                token.ExpiresAt,
                token.RevokedAt,
                token.ReplacedByTokenId))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> RotateRefreshTokenAsync(
        Guid currentTokenId,
        Guid userId,
        Guid tokenFamilyId,
        string newTokenHash,
        DateTimeOffset newExpiresAtUtc,
        DateTimeOffset rotatedAtUtc,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var currentToken = await _dbContext.RefreshTokens
            .FromSqlInterpolated($"SELECT * FROM refresh_tokens WHERE id = {currentTokenId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

        if (currentToken is null
            || currentToken.RevokedAt is not null
            || currentToken.ReplacedByTokenId is not null)
        {
            return false;
        }

        var utcRotatedAt = rotatedAtUtc.ToUniversalTime();
        var newToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenFamilyId = tokenFamilyId,
            TokenHash = newTokenHash,
            ExpiresAt = newExpiresAtUtc.ToUniversalTime(),
            CreatedAt = utcRotatedAt
        };

        _dbContext.RefreshTokens.Add(newToken);
        currentToken.RevokedAt = utcRotatedAt;
        currentToken.ReplacedByToken = newToken;

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    public async Task RevokeTokenFamilyAsync(
        Guid tokenFamilyId,
        DateTimeOffset revokedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var utcRevokedAt = revokedAtUtc.ToUniversalTime();

        var activeTokens = await _dbContext.RefreshTokens
            .Where(token => token.TokenFamilyId == tokenFamilyId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        if (activeTokens.Count == 0)
        {
            return;
        }

        foreach (var token in activeTokens)
        {
            token.RevokedAt = utcRevokedAt;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<UserResponse?> GetUserByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new UserResponse(
                user.Id,
                user.FullName,
                user.Email!,
                user.IsActive,
                user.CreatedAt,
                user.EmailConfirmed))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
