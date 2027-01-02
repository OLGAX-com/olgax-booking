using System.Net;
using System.Net.Mail;
using System.Text;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Validation;

namespace OlgaxBook.Application.Modules.Platform.Auth;

/// <summary>
/// Orchestrates optional post-registration email verification tokens, confirmation,
/// and anti-enumeration resend requests without introducing external package dependencies.
/// </summary>
public sealed class EmailVerificationService : IEmailVerificationService
{
    public const string InvalidTokenMessage =
        "This verification link is invalid or has expired.";

    public const string GenericResendMessage =
        "If an unverified account exists for that email, a verification link has been sent.";

    public const string VerifiedMessage =
        "Your email address has been verified.";

    public const string AlreadyVerifiedMessage =
        "Your email address is already verified.";

    private const int MaxEmailLength = 256;

    private readonly IEmailVerificationStore _store;
    private readonly IEmailSender _emailSender;
    private readonly string _frontendBaseUrl;

    public EmailVerificationService(
        IEmailVerificationStore store,
        IEmailSender emailSender,
        EmailVerificationOptions? options = null)
    {
        _store = store;
        _emailSender = emailSender;
        _frontendBaseUrl = string.IsNullOrWhiteSpace(options?.FrontendBaseUrl)
            ? "http://localhost:5173"
            : options.FrontendBaseUrl.TrimEnd('/');
    }

    public async Task SendForNewUserAsync(
        Guid userId,
        string fullName,
        string email,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await SendVerificationEmailInternalAsync(userId, fullName, email, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Verification is optional post-registration; never fail registration if email delivery fails.
        }
    }

    public async Task<EmailVerificationResponse> VerifyAsync(
        VerifyEmailRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            throw AppValidationException.ForField("request", "Request body is required.");
        }

        var errors = new ValidationErrorBuilder();
        if (request.UserId == Guid.Empty)
        {
            errors.Add("userId", "A valid user ID is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Token))
        {
            errors.Add("token", "Verification token is required.");
        }

        errors.ThrowIfHasErrors();

        var rawToken = DecodeBase64Url(request.Token.Trim());
        if (string.IsNullOrEmpty(rawToken))
        {
            throw AppValidationException.ForField("token", InvalidTokenMessage);
        }

        var user = await _store.FindByIdAsync(request.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            throw AppValidationException.ForField("token", InvalidTokenMessage);
        }

        if (user.EmailConfirmed)
        {
            return new EmailVerificationResponse(
                Verified: true,
                AlreadyVerified: true,
                Message: AlreadyVerifiedMessage);
        }

        var confirmed = await _store.ConfirmEmailAsync(user.Id, rawToken, cancellationToken);
        if (!confirmed)
        {
            throw AppValidationException.ForField("token", InvalidTokenMessage);
        }

        return new EmailVerificationResponse(
            Verified: true,
            AlreadyVerified: false,
            Message: VerifiedMessage);
    }

    public async Task<ResendVerificationResponse> ResendAsync(
        ResendVerificationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            throw AppValidationException.ForField("request", "Request body is required.");
        }

        var errors = new ValidationErrorBuilder();
        ValidateEmail(errors, request.Email);
        errors.ThrowIfHasErrors();

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _store.FindByEmailAsync(normalizedEmail, cancellationToken);

        if (user is not null && user.IsActive && !user.EmailConfirmed)
        {
            try
            {
                await SendVerificationEmailInternalAsync(
                    user.Id,
                    user.FullName,
                    user.Email,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Keep anti-enumeration response consistent even if SMTP is transiently unavailable.
            }
        }

        return new ResendVerificationResponse(GenericResendMessage);
    }

    private async Task SendVerificationEmailInternalAsync(
        Guid userId,
        string fullName,
        string email,
        CancellationToken cancellationToken)
    {
        var rawToken = await _store.GenerateEmailConfirmationTokenAsync(userId, cancellationToken);
        if (string.IsNullOrEmpty(rawToken))
        {
            return;
        }

        var encodedToken = EncodeBase64Url(rawToken);
        // Use a URL fragment so verification tokens are not logged by web servers or Referer headers.
        var verificationUrl = $"{_frontendBaseUrl}/verify-email#userId={userId}&token={encodedToken}";
        var safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(fullName) ? "there" : fullName.Trim());
        var safeUrl = WebUtility.HtmlEncode(verificationUrl);

        var htmlBody = $"""
            <div style="font-family: Inter, system-ui, -apple-system, sans-serif; color: #131b2e; line-height: 1.6; max-width: 560px; margin: 0 auto;">
              <h2 style="color: #005c55; margin-bottom: 12px;">Verify your Olgax Book email</h2>
              <p>Hi {safeName},</p>
              <p>Thanks for creating your Olgax Book account. Confirm your email address by clicking the button below:</p>
              <p style="margin: 24px 0;">
                <a href="{safeUrl}" style="background-color: #005c55; color: #ffffff; padding: 12px 20px; border-radius: 8px; text-decoration: none; font-weight: 600; display: inline-block;">
                  Verify Email Address
                </a>
              </p>
              <p style="font-size: 13px; color: #6e7977;">
                Or copy and paste this link into your browser:<br />
                <a href="{safeUrl}" style="color: #0f766e; word-break: break-all;">{safeUrl}</a>
              </p>
              <p style="font-size: 13px; color: #6e7977;">
                This verification link expires in 24 hours. If you did not create an account, you can safely ignore this email.
              </p>
            </div>
            """;

        await _emailSender.SendAsync(
            new EmailMessage(
                email,
                "Verify your Olgax Book email address",
                htmlBody),
            cancellationToken);
    }

    public static string EncodeBase64Url(string rawToken)
    {
        var bytes = Encoding.UTF8.GetBytes(rawToken);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public static string? DecodeBase64Url(string encodedToken)
    {
        if (string.IsNullOrWhiteSpace(encodedToken))
        {
            return null;
        }

        var normalized = encodedToken
            .Replace('-', '+')
            .Replace('_', '/');

        switch (normalized.Length % 4)
        {
            case 2:
                normalized += "==";
                break;
            case 3:
                normalized += "=";
                break;
            case 1:
                return null;
        }

        try
        {
            var bytes = Convert.FromBase64String(normalized);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static void ValidateEmail(ValidationErrorBuilder errors, string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            errors.Add("email", "Email address is required.");
            return;
        }

        var trimmed = email.Trim();
        if (trimmed.Length > MaxEmailLength)
        {
            errors.Add("email", $"Email address must not exceed {MaxEmailLength} characters.");
            return;
        }

        if (trimmed.Any(char.IsWhiteSpace)
            || !MailAddress.TryCreate(trimmed, out var parsed)
            || !string.Equals(parsed.Address, trimmed, StringComparison.OrdinalIgnoreCase)
            || !parsed.Host.Contains('.', StringComparison.Ordinal))
        {
            errors.Add("email", "Please provide a valid email address.");
        }
    }
}
