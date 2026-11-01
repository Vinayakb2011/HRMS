using HotelRental.Contracts.Auth;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Users;

namespace HotelRental.Application.Auth;

public sealed record AuthResult(AuthResponse Response, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);

public interface IAuthService
{
    Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
    Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken);
    Task<AuthResult> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken);
    Task<CurrentUserResponse> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Always completes without revealing whether the account exists.</summary>
    Task ForgotPasswordAsync(Contracts.Email.ForgotPasswordRequest request, CancellationToken cancellationToken);

    Task ResetPasswordAsync(Contracts.Email.ResetPasswordRequest request, CancellationToken cancellationToken);
}

public interface IUserManagementService
{
    Task<PagedResult<UserResponse>> SearchAsync(UserQuery query, CancellationToken cancellationToken);
    Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);
    Task<UserResponse> UpdateRolesAsync(Guid userId, UpdateUserRolesRequest request, CancellationToken cancellationToken);
    Task<UserResponse> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken);
    Task<UserResponse> ResetPasswordAsync(Guid userId, ResetUserPasswordRequest request, CancellationToken cancellationToken);
    Task<UserResponse> UnlockAsync(Guid userId, CancellationToken cancellationToken);
}
