using Microsoft.Extensions.Configuration;
using Npgsql;

namespace HotelRental.IntegrationTests.Infrastructure;

/// <summary>Creates a throwaway PostgreSQL database per test class on a real server.</summary>
public sealed class TestDatabase
{
    public const string UserSecretsId = "hotelrental-integration-tests";

    public static string? ServerConnectionString { get; } = ResolveServerConnectionString();

    private readonly string _name = $"hrms_test_{Guid.NewGuid():N}";

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task CreateAsync()
    {
        await ExecuteOnServerAsync($"CREATE DATABASE \"{_name}\"");
        ConnectionString = new NpgsqlConnectionStringBuilder(ServerConnectionString)
        {
            Database = _name,
            GssEncryptionMode = GssEncryptionMode.Disable,
        }.ConnectionString;
    }

    public async Task DropAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await ExecuteOnServerAsync($"DROP DATABASE IF EXISTS \"{_name}\" WITH (FORCE)");
    }

    private static async Task ExecuteOnServerAsync(string sql)
    {
        var builder = new NpgsqlConnectionStringBuilder(ServerConnectionString)
        {
            Database = "postgres",
            GssEncryptionMode = GssEncryptionMode.Disable,
        };
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static string? ResolveServerConnectionString() =>
        Environment.GetEnvironmentVariable("HRMS_TEST_SERVER_CONNECTION")
        ?? new ConfigurationBuilder().AddUserSecrets(UserSecretsId).Build()["ConnectionStrings:TestServer"];
}

/// <summary>Skips the test when no PostgreSQL test server is configured.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (TestDatabase.ServerConnectionString is null)
        {
            Skip = "Set HRMS_TEST_SERVER_CONNECTION or the 'ConnectionStrings:TestServer' user secret " +
                   $"(id '{TestDatabase.UserSecretsId}') to run PostgreSQL integration tests.";
        }
    }
}
