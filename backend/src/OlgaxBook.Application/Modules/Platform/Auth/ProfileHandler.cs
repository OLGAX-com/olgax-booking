using OlgaxBook.Application.Common.Validation;

namespace OlgaxBook.Application.Modules.Platform.Auth;

public sealed record UpdateProfileRequest(string FullName);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public interface IProfileStore
{
    Task RenameAsync(Guid id, string name, CancellationToken ct);
    Task ChangePasswordAsync(Guid id, string currentPassword, string newPassword, CancellationToken ct);
}

public sealed class ProfileHandler(IGetCurrentUserHandler currentUser, IProfileStore store)
{
    public async Task<UserResponse> UpdateAsync(UpdateProfileRequest request, CancellationToken ct)
    {
        var user = await currentUser.HandleAsync(ct);
        new ValidationErrorBuilder()
            .ValidateRequiredText(request.FullName, "fullName", "Full name", RegisterUserHandler.MaxFullNameLength)
            .ThrowIfHasErrors();

        var name = request.FullName.Trim();
        await store.RenameAsync(user.Id, name, ct);
        return user with { FullName = name };
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await currentUser.HandleAsync(ct);
        var errors = new ValidationErrorBuilder();
        if (string.IsNullOrWhiteSpace(request.CurrentPassword))
        {
            errors.Add("currentPassword", "Enter your current password.");
        }
        RegisterUserHandler.ValidatePassword(errors, request.NewPassword, "newPassword");
        errors.ThrowIfHasErrors();
        await store.ChangePasswordAsync(user.Id, request.CurrentPassword, request.NewPassword, ct);
    }
}
