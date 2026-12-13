using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Platform.Auth;

namespace OlgaxBook.UnitTests.Modules.Platform;

public sealed class RegisterUserHandlerTests
{
    private sealed class FakeUserRegistrationStore : IUserRegistrationStore
    {
        public string? CapturedFullName { get; private set; }
        public string? CapturedNormalizedEmail { get; private set; }
        public string? CapturedPassword { get; private set; }
        public bool ThrowConflict { get; init; }

        public Task<UserResponse> RegisterAsync(
            string fullName,
            string normalizedEmail,
            string password,
            CancellationToken cancellationToken = default)
        {
            if (ThrowConflict)
            {
                throw new ConflictException(
                    "An account with this email address already exists.",
                    "EMAIL_ALREADY_EXISTS");
            }

            CapturedFullName = fullName;
            CapturedNormalizedEmail = normalizedEmail;
            CapturedPassword = password;

            return Task.FromResult(new UserResponse(
                Guid.NewGuid(),
                fullName,
                normalizedEmail,
                IsActive: true,
                CreatedAtUtc: DateTimeOffset.UtcNow));
        }
    }

    [Fact]
    public async Task HandleAsync_WithValidRequest_NormalizesEmailTrimsNameAndReturnsUser()
    {
        var store = new FakeUserRegistrationStore();
        var handler = new RegisterUserHandler(store);

        var response = await handler.HandleAsync(new RegisterUserRequest(
            FullName: "  Nimal Perera  ",
            Email: "  Nimal.Perera@Example.COM ",
            Password: "Password1"));

        Assert.Equal("Nimal Perera", store.CapturedFullName);
        Assert.Equal("nimal.perera@example.com", store.CapturedNormalizedEmail);
        Assert.Equal("Password1", store.CapturedPassword);
        Assert.Equal("Nimal Perera", response.FullName);
        Assert.Equal("nimal.perera@example.com", response.Email);
        Assert.True(response.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_WithMissingFullName_ThrowsValidationException(string fullName)
    {
        var handler = new RegisterUserHandler(new FakeUserRegistrationStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new RegisterUserRequest(fullName, "nimal@example.com", "Password1")));

        Assert.True(ex.Errors.ContainsKey("fullName"));
    }

    [Fact]
    public async Task HandleAsync_WithTooLongFullName_ThrowsValidationException()
    {
        var handler = new RegisterUserHandler(new FakeUserRegistrationStore());
        var tooLongName = new string('A', RegisterUserHandler.MaxFullNameLength + 1);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new RegisterUserRequest(tooLongName, "nimal@example.com", "Password1")));

        Assert.True(ex.Errors.ContainsKey("fullName"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("user@localhost")]
    [InlineData("user name@example.com")]
    public async Task HandleAsync_WithInvalidEmail_ThrowsValidationException(string email)
    {
        var handler = new RegisterUserHandler(new FakeUserRegistrationStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new RegisterUserRequest("Nimal Perera", email, "Password1")));

        Assert.True(ex.Errors.ContainsKey("email"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Short1A")]
    [InlineData("alllowercase1")]
    [InlineData("ALLUPPERCASE1")]
    [InlineData("NoDigitsHere")]
    public async Task HandleAsync_WithWeakPassword_ThrowsValidationException(string password)
    {
        var handler = new RegisterUserHandler(new FakeUserRegistrationStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new RegisterUserRequest("Nimal Perera", "nimal@example.com", password)));

        Assert.True(ex.Errors.ContainsKey("password"));
    }

    [Fact]
    public async Task HandleAsync_AccumulatesAllFieldErrorsInOneException()
    {
        var handler = new RegisterUserHandler(new FakeUserRegistrationStore());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            handler.HandleAsync(new RegisterUserRequest(" ", "bad", "weak")));

        Assert.True(ex.Errors.ContainsKey("fullName"));
        Assert.True(ex.Errors.ContainsKey("email"));
        Assert.True(ex.Errors.ContainsKey("password"));
    }

    [Fact]
    public async Task HandleAsync_WhenStoreThrowsConflict_PropagatesConflictException()
    {
        var handler = new RegisterUserHandler(new FakeUserRegistrationStore { ThrowConflict = true });

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            handler.HandleAsync(new RegisterUserRequest("Nimal Perera", "nimal@example.com", "Password1")));

        Assert.Equal("EMAIL_ALREADY_EXISTS", ex.ErrorCode);
    }
}
