using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Platform.Auth;

namespace OlgaxBook.UnitTests.Modules.Platform;

public sealed class EmailVerificationServiceTests
{
    private static readonly Guid UserId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task VerifyAsync_ValidToken_ConfirmsEmail()
    {
        var rawToken = "CfDJ8+valid/token==";
        var store = new FakeVerificationStore(
            new VerificationUserSnapshot(UserId, "Ayesha Perera", "ayesha@example.test", IsActive: true, EmailConfirmed: false),
            validToken: rawToken);
        var sender = new FakeEmailSender();
        var service = new EmailVerificationService(store, sender);

        var encoded = EmailVerificationService.EncodeBase64Url(rawToken);
        var response = await service.VerifyAsync(new VerifyEmailRequest(UserId, encoded));

        Assert.True(response.Verified);
        Assert.False(response.AlreadyVerified);
        Assert.Equal(EmailVerificationService.VerifiedMessage, response.Message);
        Assert.True(store.Confirmed);
    }

    [Fact]
    public async Task VerifyAsync_AlreadyVerified_ReturnsIdempotentSuccess()
    {
        var store = new FakeVerificationStore(
            new VerificationUserSnapshot(UserId, "Ayesha Perera", "ayesha@example.test", IsActive: true, EmailConfirmed: true),
            validToken: "unused");
        var sender = new FakeEmailSender();
        var service = new EmailVerificationService(store, sender);

        var encoded = EmailVerificationService.EncodeBase64Url("any-token");
        var response = await service.VerifyAsync(new VerifyEmailRequest(UserId, encoded));

        Assert.True(response.Verified);
        Assert.True(response.AlreadyVerified);
        Assert.Equal(EmailVerificationService.AlreadyVerifiedMessage, response.Message);
        Assert.False(store.ConfirmCalled);
    }

    [Fact]
    public async Task VerifyAsync_MalformedToken_ThrowsValidationException()
    {
        var store = new FakeVerificationStore(
            new VerificationUserSnapshot(UserId, "Ayesha Perera", "ayesha@example.test", IsActive: true, EmailConfirmed: false),
            validToken: "real-token");
        var service = new EmailVerificationService(store, new FakeEmailSender());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.VerifyAsync(new VerifyEmailRequest(UserId, "!")));

        Assert.True(ex.Errors.ContainsKey("token"));
    }

    [Fact]
    public async Task VerifyAsync_InvalidOrExpiredToken_ThrowsValidationException()
    {
        var store = new FakeVerificationStore(
            new VerificationUserSnapshot(UserId, "Ayesha Perera", "ayesha@example.test", IsActive: true, EmailConfirmed: false),
            validToken: "real-token");
        var service = new EmailVerificationService(store, new FakeEmailSender());

        var encodedWrong = EmailVerificationService.EncodeBase64Url("expired-token");
        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.VerifyAsync(new VerifyEmailRequest(UserId, encodedWrong)));

        Assert.True(ex.Errors.ContainsKey("token"));
        Assert.Equal(EmailVerificationService.InvalidTokenMessage, ex.Errors["token"][0]);
    }

    [Fact]
    public async Task ResendAsync_UnverifiedActiveUser_SendsVerificationEmailWithFragmentLink()
    {
        var store = new FakeVerificationStore(
            new VerificationUserSnapshot(UserId, "Ayesha Perera", "ayesha@example.test", IsActive: true, EmailConfirmed: false),
            validToken: "fresh-raw-token+1/2=");
        var sender = new FakeEmailSender();
        var service = new EmailVerificationService(
            store,
            sender,
            new EmailVerificationOptions("https://app.olgax.test/"));

        var response = await service.ResendAsync(new ResendVerificationRequest("  AYESHA@example.test "));

        Assert.Equal(EmailVerificationService.GenericResendMessage, response.Message);
        Assert.Single(sender.Messages);
        Assert.Equal("ayesha@example.test", sender.Messages[0].To);
        Assert.Contains($"https://app.olgax.test/verify-email#userId={UserId}&amp;token=", sender.Messages[0].HtmlBody);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task ResendAsync_AlreadyVerifiedOrInactive_SkipsEmailAndReturnsGenericMessage(
        bool isActive,
        bool emailConfirmed)
    {
        var store = new FakeVerificationStore(
            new VerificationUserSnapshot(UserId, "Ayesha Perera", "ayesha@example.test", IsActive: isActive, EmailConfirmed: emailConfirmed),
            validToken: "tok");
        var sender = new FakeEmailSender();
        var service = new EmailVerificationService(store, sender);

        var response = await service.ResendAsync(new ResendVerificationRequest("ayesha@example.test"));

        Assert.Equal(EmailVerificationService.GenericResendMessage, response.Message);
        Assert.Empty(sender.Messages);
    }

    [Fact]
    public async Task ResendAsync_UnknownEmail_ReturnsGenericMessageWithoutSending()
    {
        var store = new FakeVerificationStore(user: null, validToken: "tok");
        var sender = new FakeEmailSender();
        var service = new EmailVerificationService(store, sender);

        var response = await service.ResendAsync(new ResendVerificationRequest("missing@example.test"));

        Assert.Equal(EmailVerificationService.GenericResendMessage, response.Message);
        Assert.Empty(sender.Messages);
    }

    [Fact]
    public async Task SendForNewUserAsync_WhenEmailSenderThrows_DoesNotThrow()
    {
        var store = new FakeVerificationStore(
            new VerificationUserSnapshot(UserId, "Ayesha Perera", "ayesha@example.test", IsActive: true, EmailConfirmed: false),
            validToken: "tok");
        var sender = new FakeEmailSender { ThrowOnSend = true };
        var service = new EmailVerificationService(store, sender);

        await service.SendForNewUserAsync(UserId, "Ayesha Perera", "ayesha@example.test");
    }

    private sealed class FakeVerificationStore : IEmailVerificationStore
    {
        private readonly VerificationUserSnapshot? _user;
        private readonly string _validToken;

        public FakeVerificationStore(VerificationUserSnapshot? user, string validToken)
        {
            _user = user;
            _validToken = validToken;
        }

        public bool ConfirmCalled { get; private set; }
        public bool Confirmed { get; private set; }

        public Task<VerificationUserSnapshot?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_user is not null && _user.Id == userId ? _user : null);

        public Task<VerificationUserSnapshot?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
            Task.FromResult(_user is not null && string.Equals(_user.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase) ? _user : null);

        public Task<string?> GenerateEmailConfirmationTokenAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_user is not null && _user.Id == userId ? _validToken : null);

        public Task<bool> ConfirmEmailAsync(Guid userId, string rawToken, CancellationToken cancellationToken = default)
        {
            ConfirmCalled = true;
            Confirmed = _user is not null && _user.Id == userId && rawToken == _validToken;
            return Task.FromResult(Confirmed);
        }
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public bool ThrowOnSend { get; init; }
        public List<EmailMessage> Messages { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            if (ThrowOnSend)
            {
                throw new InvalidOperationException("SMTP unavailable");
            }

            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}
