using System.Net.Http.Json;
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
        await using var db = CreateDb();
        FinanceTracker.Tests.Ledger.LedgerApi.MiscCategoryId =
            await db.Set<FinanceTracker.Api.Modules.Ledger.Domain.Category>().Where(c => c.Name == "Misc").Select(c => c.Id).SingleAsync();
    }

    /// <summary>A client like one browser with its own cookies, over HTTPS so Secure cookies are sent</summary>
    public HttpClient CreateBrowser() =>
        App.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    /// <summary>A browser that is already signed in</summary>
    public Task<HttpClient> CreateSignedInBrowserAsync() => SignInAsync(App, ConnectionString);

    /// <summary>The app on a new database of its own, signed in, for totals no other test can touch</summary>
    public async Task<(WebApplicationFactory<Program> App, HttpClient Browser)> CreateIsolatedAppAsync(
        params (string Key, string Value)[] settings)
    {
        var connectionString = await CreateDatabaseAsync();
        var app = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Default", connectionString);
            foreach (var (key, value) in settings)
                host.UseSetting(key, value);
        });
        app.CreateClient().Dispose(); // starts the app, which runs the migrations
        return (app, await SignInAsync(app, connectionString));
    }

    private async Task<HttpClient> SignInAsync(WebApplicationFactory<Program> app, string connectionString)
    {
        const string password = "test ledger password";
        await using (var db = CreateDb(connectionString))
            await FinanceTracker.Api.Platform.Auth.PasswordReset.SetPasswordAsync(db, password, TimeProvider.System);

        var browser = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var signIn = await browser.PostAsJsonAsync("/api/auth/sign-in", new { password, keepSignedIn = false });
        signIn.EnsureSuccessStatusCode();
        return browser;
    }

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
