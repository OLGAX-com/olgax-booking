using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Platform;

[Collection(PostgresTestCollection.Name)]
public sealed partial class EmailVerificationEndpointTests(PostgresTestFixture fixture) : IAsyncLifetime
{
    private readonly CapturingEmailSender _emailSender = new();
    private WebApplicationFactory<Program> _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetDatabaseAsync();
        _app = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(_emailSender);
            }));
        _client = _app.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    [Fact]
    public async Task Register_SendsVerificationLink_VerifyEmailConfirmsUser_AndMeReflectsIt()
    {
        var registerResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Nimal Perera", "nimal@example.test", "Password123"));

        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);
        var created = (await registerResponse.Content.ReadFromJsonAsync<UserResponse>())!;
        Assert.False(created.EmailConfirmed);

        var verificationEmail = Assert.Single(_emailSender.Messages);
        Assert.Equal("nimal@example.test", verificationEmail.To);

        var (userId, token) = ExtractVerificationParams(verificationEmail.HtmlBody);
        Assert.Equal(created.Id, userId);

        var verifyResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/verify-email",
            new VerifyEmailRequest(userId, token));

        Assert.Equal(HttpStatusCode.OK, verifyResponse.StatusCode);
        var verifyBody = (await verifyResponse.Content.ReadFromJsonAsync<EmailVerificationResponse>())!;
        Assert.True(verifyBody.Verified);
        Assert.False(verifyBody.AlreadyVerified);

        // Second verification call is idempotent.
        var secondVerify = await _client.PostAsJsonAsync(
            "/api/v1/auth/verify-email",
            new VerifyEmailRequest(userId, token));
        Assert.Equal(HttpStatusCode.OK, secondVerify.StatusCode);
        var secondBody = (await secondVerify.Content.ReadFromJsonAsync<EmailVerificationResponse>())!;
        Assert.True(secondBody.Verified);
        Assert.True(secondBody.AlreadyVerified);

        // Authenticated /me returns emailConfirmed: true.
        var loginResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("nimal@example.test", "Password123"));
        loginResponse.EnsureSuccessStatusCode();
        var loginBody = (await loginResponse.Content.ReadFromJsonAsync<LoginResponse>())!;

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginBody.AccessToken);
        var meResponse = await _client.SendAsync(meRequest);
        meResponse.EnsureSuccessStatusCode();
        var meUser = (await meResponse.Content.ReadFromJsonAsync<UserResponse>())!;
        Assert.True(meUser.EmailConfirmed);
    }

    [Fact]
    public async Task VerifyEmail_InvalidToken_ReturnsBadRequestProblemDetails()
    {
        var registerResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Nimal Perera", "invalid-token@example.test", "Password123"));
        registerResponse.EnsureSuccessStatusCode();
        var created = (await registerResponse.Content.ReadFromJsonAsync<UserResponse>())!;

        var tampered = EmailVerificationService.EncodeBase64Url("not-a-valid-identity-token");
        var verifyResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/verify-email",
            new VerifyEmailRequest(created.Id, tampered));

        Assert.Equal(HttpStatusCode.BadRequest, verifyResponse.StatusCode);
        Assert.Equal("application/problem+json", verifyResponse.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ResendVerification_SendsFreshWorkingToken_AndIsGenericForUnknownEmail()
    {
        var registerResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Ayesha Silva", "ayesha@example.test", "Password123"));
        registerResponse.EnsureSuccessStatusCode();
        var created = (await registerResponse.Content.ReadFromJsonAsync<UserResponse>())!;
        Assert.Single(_emailSender.Messages);

        // Resending for unknown email returns identical generic 200 OK without sending mail.
        var unknownResend = await _client.PostAsJsonAsync(
            "/api/v1/auth/resend-verification",
            new ResendVerificationRequest("nobody@example.test"));
        Assert.Equal(HttpStatusCode.OK, unknownResend.StatusCode);
        var unknownBody = (await unknownResend.Content.ReadFromJsonAsync<ResendVerificationResponse>())!;
        Assert.Equal(EmailVerificationService.GenericResendMessage, unknownBody.Message);
        Assert.Single(_emailSender.Messages);

        // Resending for unverified user sends a fresh working link.
        var resendResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/resend-verification",
            new ResendVerificationRequest("ayesha@example.test"));
        Assert.Equal(HttpStatusCode.OK, resendResponse.StatusCode);
        Assert.Equal(2, _emailSender.Messages.Count);

        var (userId, freshToken) = ExtractVerificationParams(_emailSender.Messages[1].HtmlBody);
        Assert.Equal(created.Id, userId);

        var verifyResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/verify-email",
            new VerifyEmailRequest(userId, freshToken));
        Assert.Equal(HttpStatusCode.OK, verifyResponse.StatusCode);
    }

    [Fact]
    public async Task Login_UnverifiedUser_StillSucceedsBecauseVerificationIsOptional()
    {
        var registerResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Kasun Fernando", "kasun@example.test", "Password123"));
        registerResponse.EnsureSuccessStatusCode();

        var loginResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("kasun@example.test", "Password123"));

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var loginBody = (await loginResponse.Content.ReadFromJsonAsync<LoginResponse>())!;
        Assert.False(loginBody.User.EmailConfirmed);
    }

    private static (Guid UserId, string Token) ExtractVerificationParams(string htmlBody)
    {
        var match = VerificationLinkRegex().Match(htmlBody);
        Assert.True(match.Success, $"Expected verification link in HTML body, got: {htmlBody}");
        return (Guid.Parse(match.Groups["userId"].Value), match.Groups["token"].Value);
    }

    [GeneratedRegex(@"/verify-email#userId=(?<userId>[0-9a-fA-F-]+)&amp;token=(?<token>[A-Za-z0-9\-_]+)")]
    private static partial Regex VerificationLinkRegex();

    private sealed class CapturingEmailSender : IEmailSender
    {
        public List<EmailMessage> Messages { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}
