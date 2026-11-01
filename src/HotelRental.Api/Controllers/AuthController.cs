using HotelRental.Api.Infrastructure;
using HotelRental.Application.Auth;
using HotelRental.Contracts.Auth;
using HotelRental.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HotelRental.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting(RateLimitPolicies.Auth)]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    public const string RefreshCookieName = "hrms_refresh";
    public const string ClientHeaderName = "X-HRMS-Client";

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        SetRefreshCookie(result);
        return result.Response;
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    [EnableRateLimiting(RateLimitPolicies.Session)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken cancellationToken)
    {
        EnsureClientHeader();
        var refreshToken = Request.Cookies[RefreshCookieName];
        if (string.IsNullOrEmpty(refreshToken))
        {
            throw new AuthenticationFailedException("No active session.");
        }

        try
        {
            var result = await authService.RefreshAsync(refreshToken, cancellationToken);
            SetRefreshCookie(result);
            return result.Response;
        }
        catch (AuthenticationFailedException)
        {
            DeleteRefreshCookie();
            throw;
        }
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    [EnableRateLimiting(RateLimitPolicies.Session)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        EnsureClientHeader();
        await authService.LogoutAsync(Request.Cookies[RefreshCookieName], cancellationToken);
        DeleteRefreshCookie();
        return NoContent();
    }

    [HttpPost("change-password")]
    public async Task<ActionResult<AuthResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.ChangePasswordAsync(User.GetUserId(), request, cancellationToken);
        SetRefreshCookie(result);
        return result.Response;
    }

    [HttpGet("me")]
    [EnableRateLimiting(RateLimitPolicies.Session)]
    public Task<CurrentUserResponse> Me(CancellationToken cancellationToken) =>
        authService.GetCurrentUserAsync(User.GetUserId(), cancellationToken);

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(Contracts.Email.ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await authService.ForgotPasswordAsync(request, cancellationToken);
        return Accepted(new { message = "If the account exists, a reset link has been emailed." });
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(Contracts.Email.ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await authService.ResetPasswordAsync(request, cancellationToken);
        return NoContent();
    }

    // Cookie-authenticated endpoints require a custom header, which cross-site forms cannot send.
    private void EnsureClientHeader()
    {
        if (!Request.Headers.ContainsKey(ClientHeaderName))
        {
            throw new ForbiddenOperationException($"The {ClientHeaderName} header is required.");
        }
    }

    private void SetRefreshCookie(AuthResult result) =>
        Response.Cookies.Append(RefreshCookieName, result.RefreshToken, CookieOptions(result.RefreshTokenExpiresAt));

    private void DeleteRefreshCookie() => Response.Cookies.Delete(RefreshCookieName, CookieOptions(null));

    private static CookieOptions CookieOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/v1/auth",
        Expires = expires,
        IsEssential = true,
    };
}
