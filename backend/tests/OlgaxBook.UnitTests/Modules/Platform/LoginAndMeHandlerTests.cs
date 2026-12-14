using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Platform.Auth;

namespace OlgaxBook.UnitTests.Modules.Platform;

public sealed class LoginAndMeHandlerTests
{
    private sealed class FakeCurrentUser(Guid? userId, bool isAuthenticated = true) : ICurrentUser
    {
        public Guid? UserId { get; } = userId;
        public string? Email { get; } = userId.HasValue ? "user@olgax.test" : null;
        public bool IsAuthenticated { get; } = isAuthenticated;
    }

    private sealed class FakeAccessTokenGenerator : IAccessTokenGenerator
    {
        public int RefreshTokenLifetimeDays => 7;

        public GeneratedAccessToken GenerateAccessToken(Guid userId, string email)
            => new($"jwt-for-{userId}", DateTimeOffset.UtcNow.AddMinutes(15));
    }

    private sealed class FakeAuthSessionStore(UserResponse? user, bool credentialsValid = true)
        : IAuthSessionStore
    {
        public string? StoredTokenHash { get; private set; }
        public Guid? StoredUserId { get; private set; }

        public Task<UserResponse?> VerifyCredentialsAsync(
            string normalizedEmail,
            string password,
            CancellationToken cancellationToken = default)
        {
            if (!credentialsValid || user is null || !string.Equals(user.Email, normalizedEmail, StringComparison.Ordinal))
            {
                return Task.FromResult<UserResponse?>(null);
            }

            return Task.FromResult<UserResponse?>(user);
        }

        public Task StoreRefreshTokenAsync(
            Guid userId,
            Guid tokenFamilyId,
            string tokenHash,
            DateTimeOffset expiresAtUtc,
            CancellationToken cancellationToken = default)
        {
            StoredUserId = userId;
            StoredTokenHash = tokenHash;
            return Task.CompletedTask;
        }

        public Task<StoredRefreshToken?> GetRefreshTokenByHashAsync(
            string tokenHash,
            CancellationToken cancellationToken = default)
            => Task.FromResult<StoredRefreshToken?>(null);

        public Task<bool> RotateRefreshTokenAsync(
            Guid currentTokenId,
            Guid userId,
            Guid tokenFamilyId,
            string newTokenHash,
            DateTimeOffset newExpiresAtUtc,
            DateTimeOffset rotatedAtUtc,
            CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task RevokeTokenFamilyAsync(
            Guid tokenFamilyId,
            DateTimeOffset revokedAtUtc,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<UserResponse?> GetUserByIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            if (user is not null && user.Id == userId)
            {
                return Task.FromResult<UserResponse?>(user);
            }

            return Task.FromResult<UserResponse?>(null);
        }
    }

    [Fact]
    public async Task LoginHandler_WithEmptyFields_ThrowsValidationException()
    {
        var handler = new LoginHandler(
            new FakeAuthSessionStore(null),
            new FakeAccessTokenGenerator());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new LoginRequest(" ", "")));

        Assert.True(ex.Errors.ContainsKey("email"));
        Assert.True(ex.Errors.ContainsKey("password"));
    }

    [Fact]
    public async Task LoginHandler_WithUnknownOrInvalidCredentials_ThrowsGenericUnauthorized()
    {
        var activeUser = new UserResponse(Guid.NewGuid(), "Nimal", "nimal@olgax.test", true, DateTimeOffset.UtcNow);
        var handler = new LoginHandler(
            new FakeAuthSessionStore(activeUser, credentialsValid: false),
            new FakeAccessTokenGenerator());

        var ex = await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
            handler.HandleAsync(new LoginRequest("nimal@olgax.test", "WrongPass1")));

        Assert.Equal("INVALID_CREDENTIALS", ex.ErrorCode);
    }

    [Fact]
    public async Task LoginHandler_WithSuspendedUser_ThrowsForbidden()
    {
        var suspendedUser = new UserResponse(Guid.NewGuid(), "Nimal", "nimal@olgax.test", IsActive: false, DateTimeOffset.UtcNow);
        var handler = new LoginHandler(
            new FakeAuthSessionStore(suspendedUser, credentialsValid: true),
            new FakeAccessTokenGenerator());

        var ex = await Assert.ThrowsAsync<ForbiddenException>(() =>
            handler.HandleAsync(new LoginRequest("nimal@olgax.test", "Password123")));

        Assert.Equal("ACCOUNT_SUSPENDED", ex.ErrorCode);
    }

    [Fact]
    public async Task LoginHandler_WithValidActiveUser_ReturnsJwtAndStoresHashedRefreshToken()
    {
        var user = new UserResponse(Guid.NewGuid(), "Nimal", "nimal@olgax.test", IsActive: true, DateTimeOffset.UtcNow);
        var store = new FakeAuthSessionStore(user, credentialsValid: true);
        var handler = new LoginHandler(store, new FakeAccessTokenGenerator());

        var result = await handler.HandleAsync(new LoginRequest("  NIMAL@OLGAX.TEST ", "Password123"));

        Assert.Equal($"jwt-for-{user.Id}", result.Response.AccessToken);
        Assert.Equal(user, result.Response.User);
        Assert.False(string.IsNullOrWhiteSpace(result.RefreshToken));
        Assert.Equal(user.Id, store.StoredUserId);
        Assert.NotNull(store.StoredTokenHash);
        Assert.Equal(64, store.StoredTokenHash.Length);
        Assert.NotEqual(result.RefreshToken, store.StoredTokenHash);
        Assert.Equal(LoginHandler.ComputeSha256Hex(result.RefreshToken), store.StoredTokenHash);
    }

    [Fact]
    public async Task GetCurrentUserHandler_WhenUnauthenticated_ThrowsUnauthorized()
    {
        var handler = new GetCurrentUserHandler(
            new FakeCurrentUser(null, isAuthenticated: false),
            new FakeAuthSessionStore(null));

        await Assert.ThrowsAsync<UnauthorizedAppException>(() => handler.HandleAsync());
    }

    [Fact]
    public async Task GetCurrentUserHandler_WhenUserSuspended_ThrowsForbidden()
    {
        var userId = Guid.NewGuid();
        var suspendedUser = new UserResponse(userId, "Nimal", "nimal@olgax.test", IsActive: false, DateTimeOffset.UtcNow);
        var handler = new GetCurrentUserHandler(
            new FakeCurrentUser(userId),
            new FakeAuthSessionStore(suspendedUser));

        var ex = await Assert.ThrowsAsync<ForbiddenException>(() => handler.HandleAsync());
        Assert.Equal("ACCOUNT_SUSPENDED", ex.ErrorCode);
    }

    [Fact]
    public async Task GetCurrentUserHandler_WhenActiveUser_ReturnsUserResponse()
    {
        var userId = Guid.NewGuid();
        var activeUser = new UserResponse(userId, "Nimal", "nimal@olgax.test", IsActive: true, DateTimeOffset.UtcNow);
        var handler = new GetCurrentUserHandler(
            new FakeCurrentUser(userId),
            new FakeAuthSessionStore(activeUser));

        var actual = await handler.HandleAsync();

        Assert.Equal(activeUser, actual);
    }
}
