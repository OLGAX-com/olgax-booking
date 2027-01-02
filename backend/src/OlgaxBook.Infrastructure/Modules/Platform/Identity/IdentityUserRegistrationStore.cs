using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using Npgsql;

using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Modules.Platform.Identity;

/// <summary>
/// Persists new global user accounts through ASP.NET Core Identity
/// (<see cref="UserManager{TUser}"/>) using salted PBKDF2 password hashing.
/// </summary>
public sealed class IdentityUserRegistrationStore : IUserRegistrationStore
{
    private const string DuplicateEmailMessage =
        "An account with this email address already exists.";

    private const string DuplicateEmailErrorCode = "EMAIL_ALREADY_EXISTS";

    private readonly UserManager<ApplicationUser> _userManager;

    public IdentityUserRegistrationStore(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<UserResponse> RegisterAsync(
        string fullName,
        string normalizedEmail,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var existingUser = await _userManager.FindByEmailAsync(normalizedEmail);
        if (existingUser is not null)
        {
            throw new ConflictException(DuplicateEmailMessage, DuplicateEmailErrorCode);
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = normalizedEmail,
            Email = normalizedEmail,
            FullName = fullName,
            IsActive = true
        };

        IdentityResult result;
        try
        {
            result = await _userManager.CreateAsync(user, password);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException(DuplicateEmailMessage, ex, DuplicateEmailErrorCode);
        }

        if (!result.Succeeded)
        {
            if (result.Errors.Any(error =>
                    string.Equals(error.Code, "DuplicateEmail", StringComparison.Ordinal)
                    || string.Equals(error.Code, "DuplicateUserName", StringComparison.Ordinal)))
            {
                throw new ConflictException(DuplicateEmailMessage, DuplicateEmailErrorCode);
            }

            var validationErrors = new ValidationErrorBuilder();
            foreach (var error in result.Errors)
            {
                var field = error.Code.StartsWith("Password", StringComparison.Ordinal)
                    ? "password"
                    : error.Code is "InvalidEmail" or "InvalidUserName"
                        ? "email"
                        : "request";

                validationErrors.Add(field, error.Description);
            }

            validationErrors.ThrowIfHasErrors();
        }

        return new UserResponse(
            user.Id,
            user.FullName,
            user.Email!,
            user.IsActive,
            user.CreatedAt,
            user.EmailConfirmed);
    }
}
