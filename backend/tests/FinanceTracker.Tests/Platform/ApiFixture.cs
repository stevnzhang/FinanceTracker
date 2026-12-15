using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace FinanceTracker.Tests.Platform;

/// <summary>Real PostgreSQL 18 in Docker plus the app, shared by the "Api" test collection</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18").Build();

    public WebApplicationFactory<Program> App { get; private set; } = null!;
    public string ConnectionString => _database.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _database.StartAsync();
        App = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            host.UseSetting("ConnectionStrings:Default", ConnectionString));
        App.CreateClient().Dispose(); // starts the app, which runs the migrations
    }

    /// <summary>A client like one browser with its own cookies, over HTTPS so Secure cookies are sent</summary>
    public HttpClient CreateBrowser() =>
        App.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    /// <summary>A database context for arranging and checking test state</summary>
    public FinanceTracker.Api.Platform.Database.AppDbContext CreateDb(string? connectionString = null) =>
        new(new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<FinanceTracker.Api.Platform.Database.AppDbContext>()
            .UseNpgsql(connectionString ?? ConnectionString).Options);

    /// <summary>A new empty database for tests that replace or migrate a whole database</summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var name = "test_" + Guid.NewGuid().ToString("N");
        await using (var connection = new Npgsql.NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new Npgsql.NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
            await command.ExecuteNonQueryAsync();
        }
        return new Npgsql.NpgsqlConnectionStringBuilder(ConnectionString) { Database = name }.ConnectionString;
    }

    public async Task DisposeAsync()
    {
        await App.DisposeAsync();
        await _database.DisposeAsync();
    }
}

[CollectionDefinition("Api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;
