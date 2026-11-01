using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HotelRental.IntegrationTests.Health;

public sealed class HealthEndpointTests
{
    // Nothing listens on port 1, so readiness fails without a real PostgreSQL server.
    private const string UnreachableDatabase =
        "Host=127.0.0.1;Port=1;Database=hotel_rental;Username=hotel_rental;Timeout=2";

    [Fact]
    public async Task Live_ReturnsOk_WithoutDatabaseConnectivity()
    {
        await using var factory = CreateFactory(UnreachableDatabase);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Ready_ReturnsServiceUnavailable_WhenDatabaseIsUnreachable()
    {
        await using var factory = CreateFactory(UnreachableDatabase);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Startup_Fails_WhenConnectionStringIsMissing()
    {
        await using var factory = CreateFactory(connectionString: null);

        var exception = Record.Exception(() => factory.CreateClient());

        Assert.NotNull(exception);
        Assert.Contains("ConnectionStrings:HotelRental", exception.ToString());
    }

    // The Testing environment keeps developer user secrets out of the test host.
    private static WebApplicationFactory<Program> CreateFactory(string? connectionString) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:HotelRental", connectionString);
            builder.UseSetting("Jwt:SigningKey", HotelRental.IntegrationTests.Infrastructure.TestSettings.JwtSigningKey);
            builder.UseSetting("Database:InitializeOnStartup", "false");
        });
}
