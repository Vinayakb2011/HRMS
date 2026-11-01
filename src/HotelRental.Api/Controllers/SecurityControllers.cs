using HotelRental.Application.Auditing;
using HotelRental.Application.Auth;
using HotelRental.Application.Security;
using HotelRental.Contracts.Audit;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelRental.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize(Policy = Permissions.UsersManage)]
public sealed class UsersController(IUserManagementService users) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<UserResponse>> Search([FromQuery] UserQuery query, CancellationToken cancellationToken) =>
        users.SearchAsync(query, cancellationToken);

    [HttpPost]
    public async Task<ActionResult<UserResponse>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await users.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, user);
    }

    [HttpPut("{id:guid}/roles")]
    public Task<UserResponse> UpdateRoles(Guid id, UpdateUserRolesRequest request, CancellationToken cancellationToken) =>
        users.UpdateRolesAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/enable")]
    public Task<UserResponse> Enable(Guid id, CancellationToken cancellationToken) => users.SetActiveAsync(id, true, cancellationToken);

    [HttpPost("{id:guid}/disable")]
    public Task<UserResponse> Disable(Guid id, CancellationToken cancellationToken) => users.SetActiveAsync(id, false, cancellationToken);

    [HttpPost("{id:guid}/reset-password")]
    public Task<UserResponse> ResetPassword(Guid id, ResetUserPasswordRequest request, CancellationToken cancellationToken) =>
        users.ResetPasswordAsync(id, request, cancellationToken);

    [HttpPost("{id:guid}/unlock")]
    public Task<UserResponse> Unlock(Guid id, CancellationToken cancellationToken) => users.UnlockAsync(id, cancellationToken);

    [HttpGet("roles")]
    public IReadOnlyList<string> GetRoles() => Roles.All;
}

[ApiController]
[Route("api/v1/audit-logs")]
[Authorize(Policy = Permissions.AuditView)]
public sealed class AuditLogsController(IAuditLogQueryService auditLogs) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AuditLogResponse>> Search([FromQuery] AuditLogQuery query, CancellationToken cancellationToken) =>
        auditLogs.SearchAsync(query, cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<AuditLogResponse> Get(Guid id, CancellationToken cancellationToken) => auditLogs.GetAsync(id, cancellationToken);
}
