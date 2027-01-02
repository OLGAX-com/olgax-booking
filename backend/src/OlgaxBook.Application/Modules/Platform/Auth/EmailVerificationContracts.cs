namespace OlgaxBook.Application.Modules.Platform.Auth;

public sealed record EmailVerificationOptions(
    string FrontendBaseUrl = "http://localhost:5173");

public sealed record VerifyEmailRequest(
    Guid UserId,
    string Token);

public sealed record ResendVerificationRequest(
    string Email);

public sealed record EmailVerificationResponse(
    bool Verified,
    bool AlreadyVerified,
    string Message);

public sealed record ResendVerificationResponse(
    string Message);

public sealed record VerificationUserSnapshot(
    Guid Id,
    string FullName,
    string Email,
    bool IsActive,
    bool EmailConfirmed);

public interface IEmailVerificationStore
{
    Task<VerificationUserSnapshot?> FindByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<VerificationUserSnapshot?> FindByEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default);

    Task<string?> GenerateEmailConfirmationTokenAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> ConfirmEmailAsync(
        Guid userId,
        string rawToken,
        CancellationToken cancellationToken = default);
}

public interface IEmailVerificationService
{
    Task SendForNewUserAsync(
        Guid userId,
        string fullName,
        string email,
        CancellationToken cancellationToken = default);

    Task<EmailVerificationResponse> VerifyAsync(
        VerifyEmailRequest request,
        CancellationToken cancellationToken = default);

    Task<ResendVerificationResponse> ResendAsync(
        ResendVerificationRequest request,
        CancellationToken cancellationToken = default);
}
