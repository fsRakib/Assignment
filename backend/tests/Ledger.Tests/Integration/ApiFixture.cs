using Ledger.Api.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

namespace Ledger.Tests.Integration;

/// <summary>
/// Boots the real API against a throw-away PostgreSQL container (needs Docker), so locking,
/// unique indexes and transactions are tested for real rather than mocked.
/// Set TEST_POSTGRES to a connection string to use an existing database instead.
/// </summary>
public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private PostgreSqlContainer? _container;
    private string _connectionString = Environment.GetEnvironmentVariable("TEST_POSTGRES") ?? "";

    /// <summary>Controls "now" for the API so time-dependent rules are deterministic.</summary>
    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.Parse("2026-12-10T06:00:00Z"));

    public async Task InitializeAsync()
    {
        if (_connectionString != "")
        {
            await ResetExternalDatabaseAsync(_connectionString);
        }
        else
        {
            _container = new PostgreSqlBuilder().WithImage("postgres:16-alpine").Build();
            await _container.StartAsync();
            _connectionString = _container.GetConnectionString();
        }
    }

    /// <summary>
    /// Starts every run from an empty schema (branch codes are capped at 999, so test data must
    /// not accumulate). Refuses to touch any database whose name does not contain "test".
    /// </summary>
    private static async Task ResetExternalDatabaseAsync(string connectionString)
    {
        await using var conn = new Npgsql.NpgsqlConnection(connectionString);
        if (!conn.Database!.Contains("test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"TEST_POSTGRES must point at a database with 'test' in its name (got '{conn.Database}').");
        await conn.OpenAsync();
        await using var cmd = new Npgsql.NpgsqlCommand("DROP SCHEMA public CASCADE; CREATE SCHEMA public;", conn);
        await cmd.ExecuteNonQueryAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Postgres", _connectionString);
        builder.UseSetting("Seed:DemoData", "false");   // tests create their own data
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            // Redis is an optimisation only; tests exercise the database path.
            services.RemoveAll<IReadCache>();
            services.AddSingleton<IReadCache, NoCache>();
        });
    }

    public new async Task DisposeAsync()
    {
        if (_container is not null) await _container.DisposeAsync();
    }

    private sealed class NoCache : IReadCache
    {
        public Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan ttl) => factory();
        public Task InvalidateAsync(params string[] keys) => Task.CompletedTask;
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
