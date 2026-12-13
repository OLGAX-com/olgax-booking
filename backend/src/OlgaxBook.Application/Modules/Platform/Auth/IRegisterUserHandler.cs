namespace OlgaxBook.Application.Modules.Platform.Auth;

public interface IRegisterUserHandler
{
    Task<UserResponse> HandleAsync(
        RegisterUserRequest request,
        CancellationToken cancellationToken = default);
}
