using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace FinanceTracker.Tests.Platform;

/// <summary>Real PostgreSQL 18 in Docker plus the app; each test class gets its own copy of one migrated database, so classes run in parallel</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private const string TemplateName = "template_app";
    private static readonly Uri BaseAddress = new("https://localhost");

    // One container for the whole run, which Testcontainers removes once the run ends
    private static readonly Lazy<Task<Server>> Shared = new(StartServerAsync);

    private Server _server = null!;

    public WebApplicationFactory<Program> App { get; private set; } = null!;
    public string ConnectionString { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _server = await Shared.Value;
        ConnectionString = await CopyDatabaseAsync();
        App = CreateApp(ConnectionString);
    }

    private static async Task<Server> StartServerAsync()
    {
        // Every database keeps a few idle connections open, more in total than the default limit of 100
        var container = new PostgreSqlBuilder("postgres:18").WithCommand("-c", "max_connections=1000").Build();
        await container.StartAsync();
        var admin = container.GetConnectionString();

        // Without pooling nothing stays connected to the template, which would block copying it
        var template = new Npgsql.NpgsqlConnectionStringBuilder(await CreateDatabaseAsync(admin, TemplateName)) { Pooling = false }.ConnectionString;
        await using var app = CreateApp(template);
        using var browser = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = BaseAddress }); // starts the app, which runs the migrations
        await using var db = NewDb(template);
        const string password = "test ledger password";
        await FinanceTracker.Api.Platform.Auth.PasswordReset.SetPasswordAsync(db, password, TimeProvider.System);
        var signIn = await browser.PostAsJsonAsync("/api/auth/sign-in", new { password, keepSignedIn = false });
        signIn.EnsureSuccessStatusCode();

        FinanceTracker.Tests.Ledger.LedgerApi.MiscCategoryId =
            await db.Set<FinanceTracker.Api.Modules.Ledger.Domain.Category>().Where(c => c.Name == "Misc").Select(c => c.Id).SingleAsync();
        return new Server(admin, signIn.Headers.GetValues("Set-Cookie").Single());
    }

    private static WebApplicationFactory<Program> CreateApp(string connectionString, params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Default", connectionString);
            foreach (var (key, value) in settings)
                host.UseSetting(key, value);
        });

    /// <summary>A client like one browser with its own cookies, over HTTPS so Secure cookies are sent</summary>
    public HttpClient CreateBrowser() =>
        App.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = BaseAddress });

    /// <summary>A browser that is already signed in</summary>
    public Task<HttpClient> CreateSignedInBrowserAsync() => Task.FromResult(CreateSignedInBrowser(App));

    /// <summary>A browser signed in to an app on a copied database, with the session cookie every copy accepts</summary>
    public HttpClient CreateSignedInBrowser(WebApplicationFactory<Program> app)
    {
        var cookies = new CookieContainer();
        cookies.SetCookies(BaseAddress, _server.SessionCookie);
        return app.CreateDefaultClient(BaseAddress, new RedirectHandler(), new CookieContainerHandler(cookies));
    }

    /// <summary>The app on a new database of its own, signed in, for totals no other test can touch</summary>
    public async Task<(WebApplicationFactory<Program> App, HttpClient Browser)> CreateIsolatedAppAsync()
    {
        var app = ReusedApp.Take(await CopyDatabaseAsync());
        return (app, CreateSignedInBrowser(app));
    }

    /// <summary>The same in an app no other test uses, for tests that stop it, listen to it or need other settings</summary>
    public async Task<(WebApplicationFactory<Program> App, HttpClient Browser)> CreateOwnAppAsync(
        params (string Key, string Value)[] settings)
    {
        var app = CreateApp(await CopyDatabaseAsync(), settings);
        return (app, CreateSignedInBrowser(app));
    }

    /// <summary>A database context for arranging and checking test state</summary>
    public FinanceTracker.Api.Platform.Database.AppDbContext CreateDb(string? connectionString = null) => NewDb(connectionString ?? ConnectionString);

    private static FinanceTracker.Api.Platform.Database.AppDbContext NewDb(string connectionString) =>
        new(new DbContextOptionsBuilder<FinanceTracker.Api.Platform.Database.AppDbContext>().UseNpgsql(connectionString).Options);

    /// <summary>A new empty database for tests that replace or migrate a whole database</summary>
    public Task<string> CreateDatabaseAsync() => CreateDatabaseAsync(_server.ConnectionString, NewName());

    /// <summary>A new database that is already migrated and has a password</summary>
    public Task<string> CopyDatabaseAsync() => CreateDatabaseAsync(_server.ConnectionString, NewName(), $" TEMPLATE {TemplateName}");

    private static string NewName() => "test_" + Guid.NewGuid().ToString("N");

    private static async Task<string> CreateDatabaseAsync(string server, string name, string options = "")
    {
        await using var connection = new Npgsql.NpgsqlConnection(server);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand($"CREATE DATABASE \"{name}\"{options}", connection);
        await command.ExecuteNonQueryAsync();
        return new Npgsql.NpgsqlConnectionStringBuilder(server) { Database = name }.ConnectionString;
    }

    public async Task DisposeAsync() => await App.DisposeAsync();

    private sealed record Server(string ConnectionString, string SessionCookie);
}
