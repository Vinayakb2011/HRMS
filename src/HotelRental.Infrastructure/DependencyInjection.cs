using HotelRental.Application.Auth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using HotelRental.Infrastructure.Identity;
using HotelRental.Infrastructure.Persistence;
using HotelRental.Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using HotelRental.Application.Abstractions;
using HotelRental.Infrastructure.Storage;
using HotelRental.Infrastructure.Documents;
using HotelRental.Infrastructure.Email;
using HotelRental.Application.Invoices;
using HotelRental.Application.Reports;
using HotelRental.Infrastructure.Persistence.Seeding;
using HotelRental.Infrastructure.Reports;
using Npgsql;

namespace HotelRental.Infrastructure;

public static class DependencyInjection
{
    public const string ReadinessTag = "ready";
    private const string ConnectionStringName = "HotelRental";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Resolved lazily so host and test configuration overrides apply.
        services.AddOptions<DatabaseOptions>()
            .Configure<IConfiguration>((options, configuration) =>
                options.ConnectionString = configuration.GetConnectionString(ConnectionStringName) ?? string.Empty)
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ConnectionString),
                $"ConnectionStrings:{ConnectionStringName} is not configured. Supply it through user secrets or protected deployment configuration.")
            .ValidateOnStart();

        services.AddScoped<AuditSaveChangesInterceptor>();
        services.AddDbContext<HotelRentalDbContext>((serviceProvider, options) =>
            options
                .UseNpgsql(BuildConnectionString(serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString))
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>()));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<HotelRentalDbContext>());

        services.AddHealthChecks()
            .AddDbContextCheck<HotelRentalDbContext>("postgresql", tags: [ReadinessTag])
            .AddCheck<StorageHealthCheck>("document-storage", tags: [ReadinessTag])
            .AddCheck<SchedulerHealthCheck>("scheduler-worker", tags: [ReadinessTag]);

        services.AddOptions<StorageOptions>().BindConfiguration(StorageOptions.SectionName);
        services.AddScoped<IDocumentStorage, FileSystemDocumentStorage>();
        services.AddScoped<IDataSeeder, DefaultDataSeeder>();
        services.AddScoped<IInvoiceNumberAllocator, InvoiceNumberAllocator>();
        services.AddSingleton<IDatabaseErrors, PostgresDatabaseErrors>();
        services.AddSingleton<IQrCodeGenerator, QrCodeGenerator>();
        services.AddOptions<EmailOptions>().BindConfiguration(EmailOptions.SectionName);
        services.AddSingleton<IEmailSender>(sp =>
            string.Equals(sp.GetRequiredService<IOptions<EmailOptions>>().Value.Provider, "Pickup", StringComparison.OrdinalIgnoreCase)
                ? ActivatorUtilities.CreateInstance<PickupDirectoryEmailSender>(sp)
                : ActivatorUtilities.CreateInstance<GmailSmtpEmailSender>(sp));
        services.AddSingleton<IInvoiceDocumentRenderer>(sp =>
        {
            ConfigureQuestPdf(sp);
            return new QuestPdfInvoiceRenderer();
        });
        services.AddSingleton<IReportExporter, XlsxReportExporter>();
        services.AddSingleton<IReportExporter>(sp =>
        {
            ConfigureQuestPdf(sp);
            return new PdfReportExporter();
        });

        return services;
    }

    // QuestPDF Community licence is free only below USD 1M annual revenue; set Pdf:QuestPdfLicense otherwise.
    private static void ConfigureQuestPdf(IServiceProvider services) =>
        QuestPDF.Settings.License = Enum.Parse<QuestPDF.Infrastructure.LicenseType>(
            services.GetRequiredService<IConfiguration>()["Pdf:QuestPdfLicense"] ?? "Community", ignoreCase: true);

    /// <summary>Identity, JWT and authentication services; used by the API only.</summary>
    public static IServiceCollection AddIdentityServices(this IServiceCollection services)
    {
        AddIdentity(services);
        return services;
    }

    internal static string BuildConnectionString(string connectionString)
    {
        if (connectionString.Contains("gss", StringComparison.OrdinalIgnoreCase))
        {
            return connectionString;
        }

        // GSS encryption negotiation can stall ~20 s on domain-joined Windows machines; password auth never needs it.
        return new NpgsqlConnectionStringBuilder(connectionString) { GssEncryptionMode = GssEncryptionMode.Disable }.ConnectionString;
    }

    private static void AddIdentity(IServiceCollection services)
    {
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .Validate(o => o.SigningKey.Length >= 32, "Jwt:SigningKey must be at least 32 characters. Supply it through user secrets or protected configuration.")
            .Validate(o => o.AccessTokenMinutes is > 0 and <= 60, "Jwt:AccessTokenMinutes must be between 1 and 60.")
            .Validate(o => o.RefreshTokenDays is > 0 and <= 30, "Jwt:RefreshTokenDays must be between 1 and 30.")
            .ValidateOnStart();

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequiredUniqueChars = 4;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<HotelRentalDbContext>()
            .AddDefaultTokenProviders();

        var dataProtection = services.AddDataProtection().SetApplicationName("HotelRental");
        services.AddOptions<KeyManagementOptions>().Configure<IConfiguration>((options, configuration) =>
        {
            if (configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
            {
                options.XmlRepository = new Microsoft.AspNetCore.DataProtection.Repositories.FileSystemXmlRepository(
                    new DirectoryInfo(keysPath), Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance);
            }
        });
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(2));

        services.AddScoped<TokenService>();
        services.AddScoped<AuthService>();
        services.AddScoped<IAuthService>(sp => sp.GetRequiredService<AuthService>());
        services.AddScoped<IUserManagementService, UserManagementService>();
    }
}
