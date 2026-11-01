using HotelRental.Api.Infrastructure;
using HotelRental.Application;
using HotelRental.Infrastructure;
using HotelRental.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "HotelRental.Api"));

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddIdentityServices();
builder.Services.AddApiServices(builder.Configuration);

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

// Request logging wraps the exception handler so it records the final status code.
app.UseCorrelationId();
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSecurityHeaders();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors(ApiServiceCollectionExtensions.CorsPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UsePasswordChangeEnforcement();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(HotelRental.Infrastructure.DependencyInjection.ReadinessTag)
}).AllowAnonymous();

app.Lifetime.ApplicationStarted.Register(() => app.Logger.LogInformation("Hotel Rental API started"));
app.Lifetime.ApplicationStopping.Register(() => app.Logger.LogInformation("Hotel Rental API stopping"));

app.Run();
