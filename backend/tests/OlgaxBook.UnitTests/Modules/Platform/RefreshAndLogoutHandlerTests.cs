using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Platform.Auth;

namespace OlgaxBook.UnitTests.Modules.Platform;

public sealed class RefreshAndLogoutHandlerTests
{
    private sealed class FakeAccessTokenGenerator : IAccessTokenGenerator
    {
        public int RefreshTokenLifetimeDays => 7;

        public GeneratedAccessToken GenerateAccessToken(Guid userId, string email)
            => new($"new-jwt-for-{userId}", DateTimeOffset.UtcNow.AddMinutes(15));
    }

    private sealed class FakeSessionLifecycleStore : IAuthSessionStore
    {
        public StoredRefreshToken? StoredToken { get; init; }
        public UserResponse? User { get; init; }
        public bool RotateSucceeds { get; init; } = true;

        public Guid? RevokedFamilyId { get; private set; }
        public Guid? RotatedCurrentTokenId { get; private set; }
        public string? NewRotatedTokenHash { get; private set; }

        public Task<UserResponse?> VerifyCredentialsAsync(
            string normalizedEmail,
            string password,
            CancellationToken cancellationToken = default)
            => Task.FromResult<UserResponse?>(null);

        public Task StoreRefreshTokenAsync(
            Guid userId,
            Guid tokenFamilyId,
            string tokenHash,
            DateTimeOffset expiresAtUtc,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<StoredRefreshToken?> GetRefreshTokenByHashAsync(
            string tokenHash,
            CancellationToken cancellationToken = default)
            => Task.FromResult(StoredToken);

        public Task<bool> RotateRefreshTokenAsync(
            Guid currentTokenId,
            Guid userId,
            Guid tokenFamilyId,
            string newTokenHash,
            DateTimeOffset newExpiresAtUtc,
            DateTimeOffset rotatedAtUtc,
            CancellationToken cancellationToken = default)
        {
            RotatedCurrentTokenId = currentTokenId;
            NewRotatedTokenHash = newTokenHash;
            return Task.FromResult(RotateSucceeds);
        }

        public Task RevokeTokenFamilyAsync(
            Guid tokenFamilyId,
            DateTimeOffset revokedAtUtc,
            CancellationToken cancellationToken = default)
        {
            RevokedFamilyId = tokenFamilyId;
            return Task.CompletedTask;
        }

        public Task<UserResponse?> GetUserByIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(User is not null && User.Id == userId ? User : null);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RefreshHandler_WithMissingToken_ThrowsUnauthorized(string? rawToken)
    {
        var handler = new RefreshSessionHandler(
            new FakeSessionLifecycleStore(),
            new FakeAccessTokenGenerator());

        var ex = await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
            handler.HandleAsync(rawToken));

        Assert.Equal("INVALID_REFRESH_TOKEN", ex.ErrorCode);
    }

    [Fact]
    public async Task RefreshHandler_WithUnknownToken_ThrowsUnauthorized()
    {
        var handler = new RefreshSessionHandler(
            new FakeSessionLifecycleStore { StoredToken = null },
            new FakeAccessTokenGenerator());

        var ex = await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
            handler.HandleAsync("unknown-refresh-token"));

        Assert.Equal("INVALID_REFRESH_TOKEN", ex.ErrorCode);
    }

    [Fact]
    public async Task RefreshHandler_WithExpiredToken_ThrowsUnauthorized()
    {
        var userId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var store = new FakeSessionLifecycleStore
        {
            StoredToken = new StoredRefreshToken(
                Guid.NewGuid(),
                userId,
                familyId,
                DateTimeOffset.UtcNow.AddMinutes(-1),
                RevokedAtUtc: null,
                ReplacedByTokenId: null)
        };
        var handler = new RefreshSessionHandler(store, new FakeAccessTokenGenerator());

        var ex = await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
            handler.HandleAsync("expired-token"));

        Assert.Equal("REFRESH_TOKEN_EXPIRED", ex.ErrorCode);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task RefreshHandler_WithReusedOrRevokedToken_RevokesFamilyAndThrowsUnauthorized(
        bool isRevoked,
        bool isReplaced)
    {
        var userId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var store = new FakeSessionLifecycleStore
        {
            StoredToken = new StoredRefreshToken(
                Guid.NewGuid(),
                userId,
                familyId,
                DateTimeOffset.UtcNow.AddDays(5),
                isRevoked ? DateTimeOffset.UtcNow.AddMinutes(-5) : null,
                isReplaced ? Guid.NewGuid() : null)
        };
        var handler = new RefreshSessionHandler(store, new FakeAccessTokenGenerator());

        var ex = await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
            handler.HandleAsync("reused-token"));

        Assert.Equal("REFRESH_TOKEN_REUSED", ex.ErrorCode);
        Assert.Equal(familyId, store.RevokedFamilyId);
    }

    [Fact]
    public async Task RefreshHandler_WithSuspendedUser_RevokesFamilyAndThrowsForbidden()
    {
        var userId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var store = new FakeSessionLifecycleStore
        {
            StoredToken = new StoredRefreshToken(
                Guid.NewGuid(),
                userId,
                familyId,
                DateTimeOffset.UtcNow.AddDays(5),
                RevokedAtUtc: null,
                ReplacedByTokenId: null),
            User = new UserResponse(userId, "Nimal", "nimal@olgax.test", IsActive: false, DateTimeOffset.UtcNow)
        };
        var handler = new RefreshSessionHandler(store, new FakeAccessTokenGenerator());

        var ex = await Assert.ThrowsAsync<ForbiddenException>(() =>
            handler.HandleAsync("valid-token"));

        Assert.Equal("ACCOUNT_SUSPENDED", ex.ErrorCode);
        Assert.Equal(familyId, store.RevokedFamilyId);
    }

    [Fact]
    public async Task RefreshHandler_WithValidActiveToken_RotatesTokenHashesNewValueAndIssuesNewJwt()
    {
        var userId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var currentTokenId = Guid.NewGuid();
        var activeUser = new UserResponse(userId, "Nimal", "nimal@olgax.test", IsActive: true, DateTimeOffset.UtcNow);
        var store = new FakeSessionLifecycleStore
        {
            StoredToken = new StoredRefreshToken(
                currentTokenId,
                userId,
                familyId,
                DateTimeOffset.UtcNow.AddDays(5),
                RevokedAtUtc: null,
                ReplacedByTokenId: null),
            User = activeUser
        };
        var handler = new RefreshSessionHandler(store, new FakeAccessTokenGenerator());

        var result = await handler.HandleAsync("valid-token-value");

        Assert.Equal($"new-jwt-for-{userId}", result.Response.AccessToken);
        Assert.Equal(activeUser, result.Response.User);
        Assert.False(string.IsNullOrWhiteSpace(result.RefreshToken));
        Assert.NotEqual("valid-token-value", result.RefreshToken);
        Assert.Equal(currentTokenId, store.RotatedCurrentTokenId);
        Assert.Equal(LoginHandler.ComputeSha256Hex(result.RefreshToken), store.NewRotatedTokenHash);
        Assert.Null(store.RevokedFamilyId);
    }

    [Fact]
    public async Task LogoutHandler_WithRecognizedToken_RevokesTokenFamily()
    {
        var familyId = Guid.NewGuid();
        var store = new FakeSessionLifecycleStore
        {
            StoredToken = new StoredRefreshToken(
                Guid.NewGuid(),
                Guid.NewGuid(),
                familyId,
                DateTimeOffset.UtcNow.AddDays(5),
                RevokedAtUtc: null,
                ReplacedByTokenId: null)
        };
        var handler = new LogoutHandler(store);

        await handler.HandleAsync("valid-refresh-cookie");

        Assert.Equal(familyId, store.RevokedFamilyId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unrecognized-token")]
    public async Task LogoutHandler_WithMissingOrUnknownToken_CompletesIdempotentlyWithoutRevoking(string? token)
    {
        var store = new FakeSessionLifecycleStore { StoredToken = null };
        var handler = new LogoutHandler(store);

        await handler.HandleAsync(token);

        Assert.Null(store.RevokedFamilyId);
    }
}
