using System.Collections.Concurrent;
using FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Platform;

/// <summary>
/// The app on a database of its own. Starting one compiles every endpoint again, which took most of the test run, so disposing it
/// keeps it running for a later test, which gets it with a new database, new settings and its own pretend bank
/// </summary>
public sealed class ReusedApp : WebApplicationFactory<Program>
{
    private const string Database = "ConnectionStrings:Default";
    private static readonly ConcurrentBag<ReusedApp> Idle = [];

    private Dictionary<string, string> _settings = [];
    private HttpMessageHandler? _bank;

    private ReusedApp() { }

    /// <summary>Without a bank no Plaid keys are set, and nothing is ever sent to the real one</summary>
    public static ReusedApp Take(string connectionString, HttpMessageHandler? bank = null, bool keys = false, string environment = "")
    {
        var reused = Idle.TryTake(out var idle);
        var app = idle ?? new ReusedApp();
        app._bank = bank;
        app._settings = new()
        {
            [Database] = connectionString,
            ["Plaid:ClientId"] = keys ? "test-client" : "",
            ["Plaid:Secret"] = keys ? "test-secret" : "",
            ["Plaid:Environment"] = environment,
        };
        if (reused)
        {
            var configuration = app.Services.GetRequiredService<IConfiguration>();
            foreach (var (key, value) in app._settings)
                configuration[key] = value;
        }
        return app;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        foreach (var (key, value) in _settings)
            builder.UseSetting(key, value);
        builder.ConfigureTestServices(services =>
            services.AddHttpClient<PlaidClient>().ConfigurePrimaryHttpMessageHandler(() => new CurrentBank(this)));
    }

    public override ValueTask DisposeAsync()
    {
        _bank = null;
        Idle.Add(this);
        return ValueTask.CompletedTask;
    }

    private sealed class CurrentBank(ReusedApp app) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            new HttpMessageInvoker(app._bank ?? throw new InvalidOperationException("This test has no pretend bank"), disposeHandler: false)
                .SendAsync(request, cancellationToken);
    }
}
