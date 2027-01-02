using System.Net.Mail;

using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Validation;

namespace OlgaxBook.Application.Modules.Platform.Auth;

/// <summary>
/// Validates and orchestrates global user account registration (M1-F01).
/// </summary>
public sealed class RegisterUserHandler : IRegisterUserHandler
{
    public const int MaxFullNameLength = 200;
    public const int MaxEmailLength = 256;
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;

    private readonly IUserRegistrationStore _store;
    private readonly IEmailVerificationService? _emailVerification;

    public RegisterUserHandler(
        IUserRegistrationStore store,
        IEmailVerificationService? emailVerification = null)
    {
        _store = store;
        _emailVerification = emailVerification;
    }

    public async Task<UserResponse> HandleAsync(
        RegisterUserRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            throw AppValidationException.ForField("request", "Request body is required.");
        }

        var errors = new ValidationErrorBuilder()
            .ValidateRequiredText(request.FullName, "fullName", "Full name", MaxFullNameLength);

        ValidateEmail(errors, request.Email);
        ValidatePassword(errors, request.Password);

        errors.ThrowIfHasErrors();

        var trimmedFullName = request.FullName.Trim();
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var created = await _store.RegisterAsync(
            trimmedFullName,
            normalizedEmail,
            request.Password,
            cancellationToken);

        if (_emailVerification is not null)
        {
            await _emailVerification.SendForNewUserAsync(
                created.Id,
                created.FullName,
                created.Email,
                cancellationToken);
        }

        return created;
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

    internal static void ValidatePassword(ValidationErrorBuilder errors, string? password, string field = "password")
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            errors.Add(field, "Password is required.");
            return;
        }

        if (password.Length < MinPasswordLength)
        {
            errors.Add(field, $"Password must be at least {MinPasswordLength} characters long.");
        }

        if (password.Length > MaxPasswordLength)
        {
            errors.Add(field, $"Password must not exceed {MaxPasswordLength} characters.");
        }

        if (!password.Any(char.IsUpper))
        {
            errors.Add(field, "Password must contain at least one uppercase letter.");
        }

        if (!password.Any(char.IsLower))
        {
            errors.Add(field, "Password must contain at least one lowercase letter.");
        }

        if (!password.Any(char.IsDigit))
        {
            errors.Add(field, "Password must contain at least one digit.");
        }
    }
}
