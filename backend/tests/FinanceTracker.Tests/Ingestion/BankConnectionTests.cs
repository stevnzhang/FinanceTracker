using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Ingestion;

[Collection("Api")]
public class BankConnectionTests(ApiFixture fixture)
{
    private const string Token = "access-sandbox-test-token";

    /// <summary>Answers as Plaid would and keeps what was sent</summary>
    private sealed class FakePlaid : HttpMessageHandler
    {
        public List<(string Path, string Body)> Calls { get; } = [];
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add((request.RequestUri!.AbsoluteUri, await request.Content!.ReadAsStringAsync(cancellationToken)));
            var json = Status != HttpStatusCode.OK ? """{"error_code":"INVALID_API_KEYS"}"""
                : request.RequestUri.AbsolutePath == "/link/token/create" ? """{"link_token":"link-sandbox-1"}"""
                : $$"""{"access_token":"{{Token}}","item_id":"item-1"}""";
            return new HttpResponseMessage(Status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }

    private async Task<(WebApplicationFactory<Program> App, HttpClient Browser, string Database)> StartAsync(FakePlaid plaid, bool keys = true)
    {
        var database = await fixture.CreateDatabaseAsync();
        var app = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Default", database);
            host.UseSetting("Plaid:ClientId", keys ? "test-client" : "");
            host.UseSetting("Plaid:Secret", keys ? "test-secret" : "");
            host.ConfigureTestServices(services =>
                services.AddHttpClient<PlaidClient>().ConfigurePrimaryHttpMessageHandler(() => plaid));
        });
        var browser = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        await using (var db = fixture.CreateDb(database))
            await FinanceTracker.Api.Platform.Auth.PasswordReset.SetPasswordAsync(db, "test ledger password", TimeProvider.System);
        (await browser.PostAsJsonAsync("/api/auth/sign-in", new { password = "test ledger password", keepSignedIn = false })).EnsureSuccessStatusCode();
        return (app, browser, database);
    }

    [Fact]
    public async Task A_link_token_asks_for_two_years_of_transactions()
    {
        var plaid = new FakePlaid();
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;

        var response = await browser.PostAsync("/api/bank-connections/link-token", null);

        Assert.Equal("link-sandbox-1", (await response.Content.ReadFromJsonAsync<LinkTokenResponse>(LedgerApi.Json))!.LinkToken);
        var (url, body) = Assert.Single(plaid.Calls);
        Assert.Equal("https://sandbox.plaid.com/link/token/create", url);
        using var sent = JsonDocument.Parse(body);
        Assert.Equal(730, sent.RootElement.GetProperty("transactions").GetProperty("days_requested").GetInt32());
    }

    [Fact]
    public async Task A_connection_keeps_its_token_encrypted_and_out_of_the_change_log_and_exports()
    {
        var (app, browser, database) = await StartAsync(new FakePlaid());
        await using var _ = app;

        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "First Platypus Bank"))).EnsureSuccessStatusCode();

        var list = await browser.GetFromJsonAsync<BankConnectionsResponse>("/api/bank-connections", LedgerApi.Json);
        Assert.True(list!.Configured);
        Assert.Equal("First Platypus Bank", Assert.Single(list.Connections).InstitutionName);

        await using var db = fixture.CreateDb(database);
        var saved = await db.Set<FinanceTracker.Api.Modules.Ingestion.Domain.BankConnection>().SingleAsync();
        Assert.DoesNotContain(Token, saved.ProtectedAccessToken);
        Assert.DoesNotContain(await db.ChangeLog.ToListAsync(), e => e.Field == nameof(saved.ProtectedAccessToken));
        using var zip = new ZipArchive(await browser.GetStreamAsync("/api/export/csv"));
        Assert.DoesNotContain("BankConnections.csv", zip.Entries.Select(e => e.Name));
        Assert.DoesNotContain("ProtectedAccessToken", await browser.GetStringAsync("/api/export/json"));
    }

    [Fact]
    public async Task A_Plaid_error_is_reported_and_nothing_is_saved()
    {
        var (app, browser, database) = await StartAsync(new FakePlaid { Status = HttpStatusCode.BadRequest });
        await using var _ = app;

        var response = await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "First Platypus Bank"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("INVALID_API_KEYS", await response.Content.ReadAsStringAsync());
        await using var db = fixture.CreateDb(database);
        Assert.Empty(await db.Set<FinanceTracker.Api.Modules.Ingestion.Domain.BankConnection>().ToListAsync());
    }

    [Fact]
    public async Task Without_keys_it_says_so_and_calls_nothing()
    {
        var plaid = new FakePlaid();
        var (app, browser, _) = await StartAsync(plaid, keys: false);
        await using var __ = app;

        var list = await browser.GetFromJsonAsync<BankConnectionsResponse>("/api/bank-connections", LedgerApi.Json);
        var response = await browser.PostAsync("/api/bank-connections/link-token", null);

        Assert.False(list!.Configured);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(plaid.Calls);
    }
}
