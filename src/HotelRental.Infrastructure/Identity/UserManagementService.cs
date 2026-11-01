using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Application.Auth;
using HotelRental.Application.Common;
using HotelRental.Application.Security;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Users;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Common;
using HotelRental.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Infrastructure.Identity;

internal sealed class UserManagementService(
    UserManager<ApplicationUser> userManager,
    HotelRentalDbContext db,
    AuthService authService,
    IAuditService auditService,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IUserManagementService
{
    private const string UserEntity = "User";

    public async Task<PagedResult<UserResponse>> SearchAsync(UserQuery query, CancellationToken cancellationToken)
    {
        var users = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            users = users.Where(u => u.Email!.ToLower().Contains(term) || u.DisplayName.ToLower().Contains(term));
        }

        if (query.IsActive is { } isActive)
        {
            users = users.Where(u => u.IsActive == isActive);
        }

        var page = await users.OrderBy(u => u.Email).ToPagedResultAsync(query, cancellationToken);
        var ids = page.Items.Select(u => u.Id).ToList();
        var roleLookup = await (from userRole in db.UserRoles
                                join role in db.Roles on userRole.RoleId equals role.Id
                                where ids.Contains(userRole.UserId)
                                select new { userRole.UserId, role.Name })
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var items = page.Items.Select(u => ToResponse(u, roleLookup.Where(r => r.UserId == u.Id).Select(r => r.Name!).ToList(), now)).ToList();
        return new PagedResult<UserResponse>(items, page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        EnsureCanAssign(request.Roles);
        var user = new ApplicationUser
        {
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            DisplayName = request.DisplayName.Trim(),
            MustChangePassword = true,
            CreatedAt = timeProvider.GetUtcNow(),
        };

        EnsureSucceeded(await userManager.CreateAsync(user, request.TemporaryPassword));
        EnsureSucceeded(await userManager.AddToRolesAsync(user, request.Roles.Distinct()));
        await auditService.WriteAsync(
            new AuditEvent(UserEntity, user.Id.ToString(), AuditActions.Create,
                NewValues: new { user.Email, user.DisplayName, request.Roles }),
            cancellationToken);
        return await GetAsync(user.Id);
    }

    public async Task<UserResponse> UpdateRolesAsync(Guid userId, UpdateUserRolesRequest request, CancellationToken cancellationToken)
    {
        EnsureCanAssign(request.Roles);
        var user = await FindAsync(userId);
        var existing = await userManager.GetRolesAsync(user);
        EnsureCanAssign(existing);
        EnsureNotSelf(userId, "change your own roles");

        EnsureSucceeded(await userManager.RemoveFromRolesAsync(user, existing));
        EnsureSucceeded(await userManager.AddToRolesAsync(user, request.Roles.Distinct()));
        await authService.RevokeAllAsync(user.Id, "Roles changed", cancellationToken);
        await auditService.WriteAsync(
            new AuditEvent(UserEntity, user.Id.ToString(), AuditActions.Update,
                OldValues: new { Roles = existing }, NewValues: new { request.Roles }),
            cancellationToken);
        return await GetAsync(user.Id);
    }

    public async Task<UserResponse> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken)
    {
        var user = await FindAsync(userId);
        EnsureCanAssign(await userManager.GetRolesAsync(user));
        EnsureNotSelf(userId, "disable your own account");

        user.IsActive = isActive;
        EnsureSucceeded(await userManager.UpdateAsync(user));
        if (!isActive)
        {
            await authService.RevokeAllAsync(user.Id, "User disabled", cancellationToken);
        }

        await auditService.WriteAsync(
            new AuditEvent(UserEntity, user.Id.ToString(), isActive ? AuditActions.Enable : AuditActions.Disable),
            cancellationToken);
        return await GetAsync(user.Id);
    }

    public async Task<UserResponse> ResetPasswordAsync(Guid userId, ResetUserPasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await FindAsync(userId);
        EnsureCanAssign(await userManager.GetRolesAsync(user));

        if (await userManager.HasPasswordAsync(user))
        {
            EnsureSucceeded(await userManager.RemovePasswordAsync(user));
        }

        EnsureSucceeded(await userManager.AddPasswordAsync(user, request.TemporaryPassword));
        user.MustChangePassword = true;
        EnsureSucceeded(await userManager.UpdateAsync(user));
        await authService.RevokeAllAsync(user.Id, "Password reset", cancellationToken);
        await auditService.WriteAsync(
            new AuditEvent(UserEntity, user.Id.ToString(), AuditActions.PasswordChange, Reason: "Reset by administrator"),
            cancellationToken);
        return await GetAsync(user.Id);
    }

    public async Task<UserResponse> UnlockAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await FindAsync(userId);
        EnsureSucceeded(await userManager.SetLockoutEndDateAsync(user, null));
        EnsureSucceeded(await userManager.ResetAccessFailedCountAsync(user));
        await auditService.WriteAsync(
            new AuditEvent(UserEntity, user.Id.ToString(), AuditActions.Update, Reason: "Account unlocked"),
            cancellationToken);
        return await GetAsync(user.Id);
    }

    private async Task<UserResponse> GetAsync(Guid userId)
    {
        var user = await FindAsync(userId);
        return ToResponse(user, await userManager.GetRolesAsync(user), timeProvider.GetUtcNow());
    }

    private async Task<ApplicationUser> FindAsync(Guid userId) =>
        await userManager.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException(UserEntity, userId);

    private void EnsureCanAssign(IEnumerable<string> roles)
    {
        if (roles.Contains(Roles.SuperAdministrator) && !currentUser.IsInRole(Roles.SuperAdministrator))
        {
            throw new ForbiddenOperationException("Only a Super Administrator can manage Super Administrator accounts.");
        }
    }

    private void EnsureNotSelf(Guid userId, string operation)
    {
        if (currentUser.UserId == userId)
        {
            throw new BusinessRuleException($"You cannot {operation}.");
        }
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new BusinessRuleException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }

    private static UserResponse ToResponse(ApplicationUser user, IList<string> roles, DateTimeOffset now) =>
        new(user.Id, user.Email ?? string.Empty, user.DisplayName, roles.Order().ToList(), user.IsActive,
            user.LockoutEnd is { } end && end > now, user.MustChangePassword, user.LastLoginAt);
}
