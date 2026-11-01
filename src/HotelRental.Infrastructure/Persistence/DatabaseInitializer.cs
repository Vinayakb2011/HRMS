using HotelRental.Application.Security;
using HotelRental.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelRental.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>Applies migrations and idempotent seed data when Database:InitializeOnStartup is enabled.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var configuration = provider.GetRequiredService<IConfiguration>();
        if (!configuration.GetValue("Database:InitializeOnStartup", false))
        {
            return;
        }

        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));
        var db = provider.GetRequiredService<HotelRentalDbContext>();
        logger.LogInformation("Applying database migrations");
        await db.Database.MigrateAsync(cancellationToken);

        var roleManager = provider.GetRequiredService<RoleManager<ApplicationRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new ApplicationRole { Name = role });
            }
        }

        foreach (var seeder in provider.GetServices<IDataSeeder>())
        {
            await seeder.SeedAsync(cancellationToken);
        }

        await BootstrapAdministratorAsync(provider, configuration, logger);
    }

    private static async Task BootstrapAdministratorAsync(IServiceProvider provider, IConfiguration configuration, ILogger logger)
    {
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        if ((await userManager.GetUsersInRoleAsync(Roles.HotelAdministrator)).Count > 0 ||
            (await userManager.GetUsersInRoleAsync(Roles.SuperAdministrator)).Count > 0)
        {
            return;
        }

        var email = configuration["Bootstrap:AdminEmail"];
        var password = configuration["Bootstrap:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No administrator exists. Configure Bootstrap:AdminEmail and Bootstrap:AdminPassword to create one");
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            DisplayName = configuration["Bootstrap:AdminDisplayName"] ?? "Hotel Administrator",
            MustChangePassword = true,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        var created = await userManager.CreateAsync(admin, password);
        if (!created.Succeeded)
        {
            logger.LogError("Bootstrap administrator could not be created: {Errors}",
                string.Join(" ", created.Errors.Select(e => e.Description)));
            return;
        }

        await userManager.AddToRoleAsync(admin, Roles.HotelAdministrator);
        logger.LogWarning("Bootstrap administrator {Email} created; a password change is required at first login", email);
    }
}

public interface IDataSeeder
{
    Task SeedAsync(CancellationToken cancellationToken);
}
