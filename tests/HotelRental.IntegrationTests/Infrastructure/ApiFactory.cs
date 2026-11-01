using System.Net.Http.Headers;
using System.Net.Http.Json;
using HotelRental.Contracts.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace HotelRental.IntegrationTests.Infrastructure;

public static class TestSettings
{
    public const string JwtSigningKey = "integration-tests-signing-key-0123456789-abcdef";
}

public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminInitialPassword = "Initial-Admin#2026x";
    public const string AdminPassword = "Changed-Admin#2026y";

    private readonly TestDatabase _database = new();
    private string? _adminToken;

    public string ConnectionString => _database.ConnectionString;

    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "hrms-tests", "storage", Guid.NewGuid().ToString("N"));

    public async Task InitializeAsync()
    {
        if (TestDatabase.ServerConnectionString is not null)
        {
            await _database.CreateAsync();
        }
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        if (TestDatabase.ServerConnectionString is not null)
        {
            await _database.DropAsync();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:HotelRental", _database.ConnectionString);
        builder.UseSetting("Jwt:SigningKey", TestSettings.JwtSigningKey);
        builder.UseSetting("Database:InitializeOnStartup", "true");
        builder.UseSetting("Bootstrap:AdminEmail", AdminEmail);
        builder.UseSetting("Bootstrap:AdminPassword", AdminInitialPassword);
        builder.UseSetting("Security:AuthRateLimitPerMinute", "100000");
        builder.UseSetting("Serilog:WriteTo:1:Args:path", Path.Combine(Path.GetTempPath(), "hrms-tests", "api-.log"));
        builder.UseSetting("Storage:RootPath", StorageRoot);
        builder.UseSetting("Storage:MinimumFreeSpaceMegabytes", "1");
        builder.UseSetting("Email:SenderEmail", "accounts@hotel.test");
        builder.UseSetting("App:PublicBaseUrl", "https://hrms.test");
        builder.ConfigureTestServices(ConfigureServices);
    }

    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    /// <summary>HTTPS base address so the Secure refresh cookie is sent back.</summary>
    public HttpClient CreateApiClient(bool handleCookies = true)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = handleCookies,
        });
        client.DefaultRequestHeaders.Add("X-HRMS-Client", "tests");
        return client;
    }

    public async Task<HttpClient> CreateAdminClientAsync()
    {
        var client = CreateApiClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await GetAdminTokenAsync());
        return client;
    }

    public async Task<string> GetAdminTokenAsync()
    {
        if (_adminToken is not null)
        {
            return _adminToken;
        }

        using var client = CreateApiClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(AdminEmail, AdminInitialPassword));
        if (login.IsSuccessStatusCode)
        {
            var initial = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", initial.AccessToken);
            var changed = await client.PostAsJsonAsync("/api/v1/auth/change-password",
                new ChangePasswordRequest(AdminInitialPassword, AdminPassword));
            changed.EnsureSuccessStatusCode();
            _adminToken = (await changed.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken;
        }
        else
        {
            var relogin = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(AdminEmail, AdminPassword));
            relogin.EnsureSuccessStatusCode();
            _adminToken = (await relogin.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken;
        }

        return _adminToken;
    }

    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }
}
