using HotelRental.Contracts.Common;

namespace HotelRental.Contracts.Users;

public sealed record UserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    bool IsActive,
    bool IsLockedOut,
    bool MustChangePassword,
    DateTimeOffset? LastLoginAt);

public sealed record CreateUserRequest(string Email, string DisplayName, IReadOnlyList<string> Roles, string TemporaryPassword);

public sealed record UpdateUserRolesRequest(IReadOnlyList<string> Roles);

public sealed record ResetUserPasswordRequest(string TemporaryPassword);

public sealed class UserQuery : PageQuery
{
    public bool? IsActive { get; set; }
}
