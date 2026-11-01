using System.Text.RegularExpressions;
using HotelRental.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;
using Serilog.Context;

namespace HotelRental.Api.Infrastructure;

internal static partial class Middleware
{
    public const string CorrelationHeader = "X-Correlation-ID";

    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var supplied = context.Request.Headers[CorrelationHeader].ToString();
            var correlationId = SafeCorrelationId().IsMatch(supplied) ? supplied : Guid.NewGuid().ToString("N");
            context.TraceIdentifier = correlationId;
            context.Response.Headers[CorrelationHeader] = correlationId;
            using (LogContext.PushProperty("CorrelationId", correlationId))
            {
                await next(context);
            }
        });

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
            headers.CacheControl = "no-store";
            await next(context);
        });

    /// <summary>Blocks every endpoint except the auth endpoints until a required password change is completed.</summary>
    public static IApplicationBuilder UsePasswordChangeEnforcement(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.User.HasClaim(HotelRentalClaimTypes.PasswordChangeRequired, "true") &&
                !context.Request.Path.StartsWithSegments("/api/v1/auth"))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status403Forbidden,
                        Title = "Password change required",
                        Detail = "Change your password before using the application.",
                        Type = "password-change-required",
                    },
                });
                return;
            }

            await next(context);
        });

    [GeneratedRegex("^[A-Za-z0-9-]{8,64}$")]
    private static partial Regex SafeCorrelationId();
}
