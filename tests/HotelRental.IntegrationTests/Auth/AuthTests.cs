using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HotelRental.Application.Security;
using HotelRental.Contracts.Auth;
using HotelRental.Contracts.Common;
using HotelRental.Contracts.Users;
using HotelRental.IntegrationTests.Infrastructure;
using Npgsql;

namespace HotelRental.IntegrationTests.Auth;

public sealed class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string UserPassword = "Temporary-Pass#2026";

    [PostgresFact]
    public async Task Login_WithWrongPassword_ReturnsGenericUnauthorized()
    {
        using var client = factory.CreateApiClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(ApiFactory.AdminEmail, "Wrong-Password#1"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Invalid email or password.");
    }

    [PostgresFact]
    public async Task FirstLogin_RequiresPasswordChange_BeforeOtherEndpoints()
    {
        var email = await CreateUserAsync(Roles.ReadOnlyUser);
        using var client = factory.CreateApiClient();

        var login = await LoginAsync(client, email, UserPassword);
        login.User.MustChangePassword.Should().BeTrue();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        (await client.GetAsync("/api/v1/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        var changed = await client.PostAsJsonAsync("/api/v1/auth/change-password",
            new ChangePasswordRequest(UserPassword, "Changed-Pass#2026"));
        changed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await changed.Content.ReadFromJsonAsync<AuthResponse>())!.User.MustChangePassword.Should().BeFalse();
    }

    [PostgresFact]
    public async Task Refresh_RotatesToken_AndReuseOfOldTokenRevokesTheFamily()
    {
        await factory.GetAdminTokenAsync();
        using var client = factory.CreateApiClient(handleCookies: false);
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminPassword));
        var original = RefreshCookie(login);

        var rotated = await RefreshAsync(client, original);
        rotated.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotatedToken = RefreshCookie(rotated);
        rotatedToken.Should().NotBe(original);

        (await RefreshAsync(client, original)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a rotated token was replayed");
        (await RefreshAsync(client, rotatedToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "reuse revokes the whole family");
    }

    [PostgresFact]
    public async Task Refresh_WithoutClientHeader_IsRejected()
    {
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        var response = await client.PostAsync("/api/v1/auth/refresh", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [PostgresFact]
    public async Task Login_LocksAccount_AfterFiveFailedAttempts()
    {
        var email = await CreateUserAsync(Roles.ReadOnlyUser);
        using var client = factory.CreateApiClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "Wrong-Password#1"));
        }

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, UserPassword));
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [PostgresFact]
    public async Task ProtectedEndpoints_EnforceAuthenticationAndPermissions()
    {
        using var anonymous = factory.CreateApiClient();
        (await anonymous.GetAsync("/api/v1/users")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var email = await CreateUserAsync(Roles.ReadOnlyUser);
        using var client = factory.CreateApiClient();
        var login = await LoginAsync(client, email, UserPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        var changed = await client.PostAsJsonAsync("/api/v1/auth/change-password", new ChangePasswordRequest(UserPassword, "Changed-Pass#2026"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await changed.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken);

        (await client.GetAsync("/api/v1/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/v1/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [PostgresFact]
    public async Task AuditLog_RecordsLogin_AndIsAppendOnly()
    {
        using var admin = await factory.CreateAdminClientAsync();

        var logs = await admin.GetFromJsonAsync<PagedResult<HotelRental.Contracts.Audit.AuditLogResponse>>(
            "/api/v1/audit-logs?action=Login&pageSize=5");
        logs!.Items.Should().Contain(log => log.UserName == ApiFactory.AdminEmail);

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE audit_logs SET reason = 'tampered'", connection);
        var tamper = () => command.ExecuteNonQueryAsync();
        (await tamper.Should().ThrowAsync<PostgresException>()).Which.MessageText.Should().Contain("append-only");
    }

    private async Task<string> CreateUserAsync(string role)
    {
        using var admin = await factory.CreateAdminClientAsync();
        var email = $"user-{Guid.NewGuid():N}@test.local";
        var response = await admin.PostAsJsonAsync("/api/v1/users", new CreateUserRequest(email, "Test User", [role], UserPassword));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return email;
    }

    private static async Task<AuthResponse> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        request.Headers.Add("Cookie", $"hrms_refresh={refreshToken}");
        return client.SendAsync(request);
    }

    private static string RefreshCookie(HttpResponseMessage response)
    {
        var header = response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("hrms_refresh=", StringComparison.Ordinal));
        header.Should().Contain("httponly").And.Contain("secure").And.Contain("samesite=strict");
        return header["hrms_refresh=".Length..header.IndexOf(';')];
    }
}
