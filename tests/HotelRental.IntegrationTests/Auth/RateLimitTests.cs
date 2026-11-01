using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HotelRental.Contracts.Auth;
using HotelRental.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace HotelRental.IntegrationTests.Auth;

public sealed class RateLimitedApiFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Security:AuthRateLimitPerMinute", "4");
        builder.UseSetting("Security:SessionRateLimitPerMinute", "1000");
    }
}

public sealed class RateLimitTests(RateLimitedApiFactory factory) : IClassFixture<RateLimitedApiFactory>
{
    [PostgresFact]
    public async Task CredentialEndpointsAreStrictlyLimited_ButPageLoadRefreshesAreNot()
    {
        using var client = factory.CreateApiClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminInitialPassword));
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await login.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken);
        (await client.PostAsJsonAsync("/api/v1/auth/change-password", new ChangePasswordRequest(ApiFactory.AdminInitialPassword, ApiFactory.AdminPassword)))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            (await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(ApiFactory.AdminEmail, "Wrong-Password#1")))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        (await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminPassword)))
            .StatusCode.Should().Be(HttpStatusCode.TooManyRequests, "the fifth credential attempt in a minute is rejected");

        for (var reload = 0; reload < 10; reload++)
        {
            var refresh = await client.PostAsync("/api/v1/auth/refresh", null);
            refresh.StatusCode.Should().Be(HttpStatusCode.OK, "reloading the application refreshes the session on every page load");
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", (await refresh.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken);
        }

        (await client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
