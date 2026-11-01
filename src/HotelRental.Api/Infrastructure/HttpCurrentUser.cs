using System.Security.Claims;
using HotelRental.Application.Abstractions;
using HotelRental.Domain.Auditing;
using HotelRental.Infrastructure.Identity;

namespace HotelRental.Api.Infrastructure;

internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public Guid? UserId => Guid.TryParse(Principal?.FindFirstValue(HotelRentalClaimTypes.Subject), out var id) ? id : null;
    public string? UserName => Principal?.Identity?.IsAuthenticated == true ? Principal.FindFirstValue(HotelRentalClaimTypes.Name) : null;
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
    public string? CorrelationId => accessor.HttpContext?.TraceIdentifier;
    public string Source => AuditSources.Api;
    public Guid? SchedulerExecutionId => null;

    public bool IsInRole(string role) => Principal?.IsInRole(role) == true;
}

internal static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(HotelRentalClaimTypes.Subject), out var id)
            ? id
            : throw new InvalidOperationException("Authenticated principal has no subject claim.");
}
