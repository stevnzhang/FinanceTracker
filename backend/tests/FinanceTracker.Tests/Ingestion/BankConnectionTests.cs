using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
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

    /// <summary>Answers as Plaid would with one checking account, and keeps what was sent</summary>
    private sealed class FakePlaid : HttpMessageHandler
    {
        public List<(string Path, string Body)> Calls { get; } = [];
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public bool TimesOut { get; set; }
        public string AccessToken { get; set; } = Token;
        public string ErrorCode { get; set; } = "INVALID_API_KEYS";
        public List<object> Added { get; } = [];
        public List<object> Modified { get; } = [];
        public List<string> Removed { get; } = [];
        public string Cursor { get; set; } = "next";
        public object Account { get; set; } = new { account_id = "plaid-checking", name = "Plaid Checking", mask = "0000" };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (TimesOut) throw new TaskCanceledException();
            Calls.Add((request.RequestUri!.AbsoluteUri, await request.Content!.ReadAsStringAsync(cancellationToken)));
            var json = Status != HttpStatusCode.OK ? $$"""{"error_code":"{{ErrorCode}}"}""" : request.RequestUri.AbsolutePath switch
            {
                "/link/token/create" => """{"link_token":"link-sandbox-1"}""",
                "/accounts/get" => JsonSerializer.Serialize(new { accounts = new[] { Account } }),
                "/transactions/sync" => JsonSerializer.Serialize(new
                {
                    added = Added, modified = Modified, removed = Removed.Select(id => new { transaction_id = id }),
                    next_cursor = Cursor, has_more = false, transactions_update_status = "HISTORICAL_UPDATE_COMPLETE",
                }),
                _ => $$"""{"access_token":"{{AccessToken}}","item_id":"item-1"}""",
            };
            return new HttpResponseMessage(Status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }

        /// <summary>Plaid's sign: money out is positive</summary>
        public static object Charge(string id, decimal amount, string date = "2027-01-05", bool pending = false, string? purchased = null, string text = "BLUE BOTTLE COFFEE", string? merchant = null) => new
        {
            transaction_id = id, account_id = "plaid-checking", amount, date, authorized_date = purchased,
            name = "Blue Bottle", original_description = text, pending, merchant_name = merchant,
        };

        /// <summary>What the next sync reports, replacing what the last one did</summary>
        public void Next(object[]? added = null, object[]? modified = null, string[]? removed = null)
        {
            Added.Clear(); Modified.Clear(); Removed.Clear();
            Added.AddRange(added ?? []); Modified.AddRange(modified ?? []); Removed.AddRange(removed ?? []);
        }
    }

    private async Task<(WebApplicationFactory<Program> App, HttpClient Browser, string Database)> StartAsync(FakePlaid plaid, bool keys = true, string environment = "")
    {
        var database = await fixture.CreateDatabaseAsync();
        var app = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Default", database);
            host.UseSetting("Plaid:ClientId", keys ? "test-client" : "");
            host.UseSetting("Plaid:Secret", keys ? "test-secret" : "");
            host.UseSetting("Plaid:Environment", environment);
            host.ConfigureTestServices(services =>
                services.AddHttpClient<PlaidClient>().ConfigurePrimaryHttpMessageHandler(() => plaid));
        });
        var browser = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        await using (var db = fixture.CreateDb(database))
            await FinanceTracker.Api.Platform.Auth.PasswordReset.SetPasswordAsync(db, "test ledger password", TimeProvider.System);
        (await browser.PostAsJsonAsync("/api/auth/sign-in", new { password = "test ledger password", keepSignedIn = false })).EnsureSuccessStatusCode();
        return (app, browser, database);
    }

    [Theory]
    [InlineData("production", "https://production.plaid.com/link/token/create")]
    [InlineData("sandbox", "https://sandbox.plaid.com/link/token/create")]
    public async Task The_setting_picks_which_Plaid_the_keys_go_to(string environment, string expected)
    {
        var plaid = new FakePlaid();
        var (app, browser, _) = await StartAsync(plaid, environment: environment);
        await using var __ = app;

        (await browser.PostAsync("/api/bank-connections/link-token", null)).EnsureSuccessStatusCode();

        Assert.Equal(expected, Assert.Single(plaid.Calls).Path);
    }

    [Fact]
    public async Task A_Plaid_that_never_answers_is_reported_not_crashed_on()
    {
        var (app, browser, _) = await StartAsync(new FakePlaid { TimesOut = true });
        await using var __ = app;

        var response = await browser.PostAsync("/api/bank-connections/link-token", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_mistyped_Plaid_setting_sends_nothing_anywhere()
    {
        var plaid = new FakePlaid();
        var (app, browser, _) = await StartAsync(plaid, environment: "prod");
        await using var __ = app;

        var response = await browser.PostAsync("/api/bank-connections/link-token", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(plaid.Calls);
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

    private sealed record Setup(WebApplicationFactory<Program> App, HttpClient Browser, Guid AccountId, Guid BankAccountId, FakePlaid Plaid);

    /// <summary>A connected bank whose account is matched with one of yours, after a first sync of the charges given</summary>
    private async Task<Setup> MatchedAsync(params object[] charges)
    {
        var plaid = new FakePlaid();
        var (app, browser, _) = await StartAsync(plaid);
        var account = await browser.CreateAccountAsync();
        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();
        var bankAccount = (await ListAsync(browser)).Connections.Single().Accounts.Single().Id;
        plaid.Next(charges);
        (await browser.SendAsync(HttpMethod.Put, $"/api/bank-connections/accounts/{bankAccount}", new MatchBankAccountRequest(account.Id))).EnsureSuccessStatusCode();
        return new(app, browser, account.Id, bankAccount, plaid);
    }

    private static async Task SyncAsync(Setup s) => (await s.Browser.PostAsync("/api/bank-connections/sync", null)).EnsureSuccessStatusCode();

    private static async Task<BankConnectionsResponse> ListAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<BankConnectionsResponse>("/api/bank-connections", LedgerApi.Json))!;

    private static async Task<InboxResponse> WaitingAsync(Setup s) =>
        (await s.Browser.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;

    private static async Task<BankInboxResponse> BankInboxAsync(Setup s) =>
        (await s.Browser.GetFromJsonAsync<BankInboxResponse>("/api/bank-connections/inbox", LedgerApi.Json))!;

    private static async Task<List<InboxItem>> ItemsAsync(Setup s)
    {
        var inbox = await WaitingAsync(s);
        return [.. inbox.NeedsYou, .. inbox.LooksRight];
    }

    private static async Task ConfirmAsync(HttpClient browser, InboxItem item, Guid categoryId) =>
        (await browser.PostAsJsonAsync("/api/inbox/confirm", new ConfirmRequest([new(item.TransactionId, item.PayeeName, categoryId)]))).EnsureSuccessStatusCode();

    private static object Checking(decimal balance, string mask = "4411") => new
    {
        account_id = "plaid-checking", name = "Total Checking", mask, type = "depository", subtype = "checking", balances = new { current = balance },
    };

    private static async Task<decimal> BalanceAsync(HttpClient browser, Guid accountId) =>
        (await browser.TransactionsAsync(accountId)).Sum(t => t.Amount);

    [Fact]
    public async Task R50_a_new_bank_account_gets_one_that_agrees_with_the_bank()
    {
        var plaid = new FakePlaid { Account = Checking(100m) };
        plaid.Next([FakePlaid.Charge("coffee-1", 6.50m), FakePlaid.Charge("pending-1", 3m, pending: true)]);
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;

        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();

        var bank = (await ListAsync(browser)).Connections.Single();
        var accountId = Assert.Single(bank.Accounts).AccountId!.Value;
        var waiting = (await browser.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;
        await ConfirmAsync(browser, Assert.Single(waiting.NeedsYou), (await browser.CategoryAsync("Misc")).Id);
        Assert.Equal(100m, await BalanceAsync(browser, accountId));
    }

    [Fact]
    public async Task R50_your_account_with_the_same_last_4_is_matched_and_keeps_its_own_history()
    {
        var plaid = new FakePlaid { Account = Checking(100m) };
        plaid.Next([FakePlaid.Charge("old", 6.50m, date: "2027-01-05"), FakePlaid.Charge("new", 8m, date: "2027-01-09")]);
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;
        var mine = await browser.CreateAccountAsync(LedgerApi.NewAccount() with { LastFour = "4411" });
        await browser.CreateTransactionAsync(new(Guid.NewGuid(), mine.Id, new DateOnly(2027, 1, 7), -1m, null, null, null, null,
            [new((await browser.CategoryAsync("Misc")).Id, -1m)]));

        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();

        Assert.Equal(mine.Id, (await ListAsync(browser)).Connections.Single().Accounts.Single().AccountId);
        var waiting = (await browser.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;
        Assert.Equal(-8m, Assert.Single(waiting.NeedsYou).Amount);
    }

    [Fact]
    public async Task R51_a_synced_charge_waits_in_the_inbox_until_confirmed()
    {
        var s = await MatchedAsync(FakePlaid.Charge("coffee", 6.50m));
        await using var _ = s.App;

        var item = Assert.Single(await ItemsAsync(s));
        Assert.Equal((-6.50m, (Guid?)null), (item.Amount, item.CategoryId));
        Assert.DoesNotContain(await s.Browser.TransactionsAsync(s.AccountId), t => t.Id == item.TransactionId);

        await ConfirmAsync(s.Browser, item, (await s.Browser.CategoryAsync("Misc")).Id);
        Assert.Contains(await s.Browser.TransactionsAsync(s.AccountId), t => t.Id == item.TransactionId);
    }

    [Fact]
    public async Task R51_a_new_payee_takes_the_merchant_name_the_bank_sends()
    {
        var s = await MatchedAsync(FakePlaid.Charge("sb-1", 6.50m, text: "PURCHASE-SIG STARBUCKS 7653 ODESSA", merchant: "Starbucks"));
        await using var _ = s.App;
        var first = Assert.Single(await ItemsAsync(s));
        Assert.Equal("Starbucks", first.PayeeName);

        await ConfirmAsync(s.Browser, first, (await s.Browser.CategoryAsync("Misc")).Id);
        s.Plaid.Next([FakePlaid.Charge("sb-2", 7m, text: "DEBIT CARD W D STARBUCKS 0021", merchant: "Starbucks")]);
        await SyncAsync(s);

        var second = Assert.Single(await ItemsAsync(s));
        Assert.Equal(("Starbucks", (Guid?)(await s.Browser.CategoryAsync("Misc")).Id), (second.PayeeName, second.CategoryId));
    }

    [Fact]
    public async Task R52_the_banks_balance_sits_beside_yours_with_what_waiting_does_not_explain()
    {
        var today = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime).ToString("yyyy-MM-dd");
        var plaid = new FakePlaid { Account = Checking(100m) };
        plaid.Next([FakePlaid.Charge("coffee-1", 6.50m, date: today)]);
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;
        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();
        async Task<BalanceCheck?> CheckAsync() => (await ListAsync(browser)).Connections.Single().Accounts.Single().Balance;

        Assert.Equal(new BalanceCheck(100m, 106.50m, -6.50m, 0m), await CheckAsync());

        var waiting = (await browser.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;
        await ConfirmAsync(browser, Assert.Single(waiting.NeedsYou), (await browser.CategoryAsync("Misc")).Id);
        plaid.Account = Checking(90m);
        plaid.Next();
        (await browser.PostAsync("/api/bank-connections/sync", null)).EnsureSuccessStatusCode();

        Assert.Equal(new BalanceCheck(90m, 100m, 0m, -10m), await CheckAsync());
    }

    [Fact]
    public async Task R52_what_a_card_owes_is_negative_on_both_sides()
    {
        var plaid = new FakePlaid
        {
            Account = new { account_id = "plaid-checking", name = "Card", mask = "5500", type = "credit", subtype = "credit card", balances = new { current = 40m } },
        };
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;

        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();

        Assert.Equal(new BalanceCheck(-40m, -40m, 0m, 0m), (await ListAsync(browser)).Connections.Single().Accounts.Single().Balance);
    }

    [Fact]
    public async Task R47_a_pending_charge_waits_aside_and_its_posted_one_replaces_it()
    {
        var s = await MatchedAsync(FakePlaid.Charge("pending-1", 6.50m, pending: true));
        await using var _ = s.App;

        var pending = Assert.Single((await BankInboxAsync(s)).Pending);
        Assert.Equal(-6.50m, pending.Amount);
        Assert.Empty(await ItemsAsync(s));
        Assert.Empty(await s.Browser.TransactionsAsync(s.AccountId).ContinueWith(t => t.Result.Where(x => x.Amount == -6.50m).ToList()));

        s.Plaid.Next(added: [FakePlaid.Charge("posted-1", 7.00m)], removed: ["pending-1"]);
        await SyncAsync(s);

        Assert.Empty((await BankInboxAsync(s)).Pending);
        Assert.Equal(-7.00m, Assert.Single(await ItemsAsync(s)).Amount);
    }

    [Fact]
    public async Task R49_a_synced_charge_takes_the_purchase_date_and_your_sign_and_is_added_once()
    {
        var s = await MatchedAsync(
            FakePlaid.Charge("coffee-1", 6.50m, purchased: "2027-01-03"),
            FakePlaid.Charge("coffee-2", 6.50m, purchased: "2027-01-03"));
        await using var _ = s.App;

        await SyncAsync(s);

        var items = await ItemsAsync(s);
        Assert.Equal(2, items.Count);
        Assert.All(items, i => Assert.Equal((new DateOnly(2027, 1, 3), -6.50m, "BLUE BOTTLE COFFEE"), (i.Date, i.Amount, i.Description)));
    }

    [Fact]
    public async Task R49_an_amount_sent_with_stray_decimals_is_taken_to_the_cent()
    {
        var s = await MatchedAsync(FakePlaid.Charge("coffee-1", 6.500000000000001m), FakePlaid.Charge("coffee-2", 7.255m, pending: true));
        await using var _ = s.App;

        Assert.Equal(-6.50m, Assert.Single(await ItemsAsync(s)).Amount);
        Assert.Equal(-7.26m, Assert.Single((await BankInboxAsync(s)).Pending).Amount);
    }

    [Fact]
    public async Task R48_the_banks_new_amount_wins_and_your_category_stays()
    {
        var s = await MatchedAsync(FakePlaid.Charge("coffee-1", 6.50m));
        await using var _ = s.App;
        await ConfirmAsync(s.Browser, Assert.Single(await ItemsAsync(s)), (await s.Browser.CategoryAsync("Misc")).Id);

        s.Plaid.Next(modified: [FakePlaid.Charge("coffee-1", 8.00m)]);
        await SyncAsync(s);

        var transaction = (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.Amount == -8.00m);
        Assert.Equal((await s.Browser.CategoryAsync("Misc")).Id, Assert.Single(transaction.Lines).CategoryId);
        Assert.Empty((await BankInboxAsync(s)).Notices);
    }

    [Fact]
    public async Task R48_a_removed_charge_goes_if_waiting()
    {
        var s = await MatchedAsync(FakePlaid.Charge("coffee-1", 6.50m, text: "ZELLE PAYMENT TO SAM"));
        await using var _ = s.App;

        s.Plaid.Next(removed: ["coffee-1"]);
        await SyncAsync(s);

        Assert.Empty((await WaitingAsync(s)).NeedsYou);
        Assert.Empty((await BankInboxAsync(s)).Notices);
    }

    [Fact]
    public async Task R48_a_removed_charge_you_confirmed_stays_until_you_decide()
    {
        var s = await MatchedAsync(FakePlaid.Charge("coffee-1", 6.50m));
        await using var _ = s.App;
        var item = Assert.Single(await ItemsAsync(s));
        await ConfirmAsync(s.Browser, item, (await s.Browser.CategoryAsync("Misc")).Id);

        s.Plaid.Next(removed: ["coffee-1"]);
        await SyncAsync(s);

        Assert.Equal(BankChange.Removed, Assert.Single((await BankInboxAsync(s)).Notices).Change);
        Assert.Contains(await s.Browser.TransactionsAsync(s.AccountId), t => t.Id == item.TransactionId);
        var removal = await s.Browser.SendOkAsync<BankRemovalResponse>(HttpMethod.Post, $"/api/bank-connections/notices/{item.TransactionId}/delete");
        Assert.DoesNotContain(await s.Browser.TransactionsAsync(s.AccountId), t => t.Id == item.TransactionId);
        (await s.Browser.SendAsync(HttpMethod.Post, $"/api/bank-connections/notices/{item.TransactionId}/delete/undo",
            new BankRestoreRequest(removal.RemovedAt))).EnsureSuccessStatusCode();
        Assert.Contains(await s.Browser.TransactionsAsync(s.AccountId), t => t.Id == item.TransactionId);
    }

    [Fact]
    public async Task An_account_without_everyday_transactions_brings_in_nothing()
    {
        var plaid = new FakePlaid();
        plaid.Next([FakePlaid.Charge("coffee-1", 6.50m)]);
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;

        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();

        Assert.DoesNotContain(plaid.Calls, c => c.Path.EndsWith("/transactions/sync"));
    }

    // Plaid can call the history complete while it still has nothing and no place to resume from
    [Fact]
    public async Task A_sync_that_returns_no_cursor_is_tried_again_rather_than_counted()
    {
        var plaid = new FakePlaid { Cursor = "" };
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;
        var account = await browser.CreateAccountAsync();
        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();
        var bankAccount = (await ListAsync(browser)).Connections.Single().Accounts.Single().Id;

        (await browser.SendAsync(HttpMethod.Put, $"/api/bank-connections/accounts/{bankAccount}", new MatchBankAccountRequest(account.Id))).EnsureSuccessStatusCode();

        Assert.Null((await ListAsync(browser)).Connections.Single().LastSyncedAt);
    }

    private static async Task<HttpResponseMessage> DisconnectAsync(HttpClient browser) =>
        await browser.DeleteAsync($"/api/bank-connections/{(await ListAsync(browser)).Connections.Single().Id}");

    [Fact]
    public async Task R53_disconnecting_ends_the_access_at_Plaid_and_keeps_what_was_synced()
    {
        var plaid = new FakePlaid { Account = Checking(100m) };
        plaid.Next([FakePlaid.Charge("confirmed", 6.50m), FakePlaid.Charge("waiting", 8m), FakePlaid.Charge("pending", 3m, pending: true)]);
        var (app, browser, database) = await StartAsync(plaid);
        await using var _ = app;
        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();
        var account = (await ListAsync(browser)).Connections.Single().Accounts.Single().AccountId!.Value;
        async Task<List<InboxItem>> Waiting()
        {
            var inbox = (await browser.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;
            return [.. inbox.NeedsYou, .. inbox.LooksRight];
        }
        await ConfirmAsync(browser, (await Waiting()).Single(i => i.Amount == -6.50m), (await browser.CategoryAsync("Misc")).Id);
        var balance = await BalanceAsync(browser, account);

        (await DisconnectAsync(browser)).EnsureSuccessStatusCode();

        var (path, body) = plaid.Calls[^1];
        Assert.EndsWith("/item/remove", path);
        using var sent = JsonDocument.Parse(body);
        Assert.Equal(Token, sent.RootElement.GetProperty("access_token").GetString());
        Assert.Empty((await ListAsync(browser)).Connections);
        Assert.Empty((await browser.GetFromJsonAsync<BankInboxResponse>("/api/bank-connections/inbox", LedgerApi.Json))!.Pending);
        Assert.Equal(balance, await BalanceAsync(browser, account));
        Assert.Equal(-8m, Assert.Single(await Waiting()).Amount);
        await using (var db = fixture.CreateDb(database))
            Assert.Equal("", (await db.Set<FinanceTracker.Api.Modules.Ingestion.Domain.BankConnection>().IgnoreQueryFilters().SingleAsync()).ProtectedAccessToken);

        // Connecting the same bank again finds the same account and adds nothing twice
        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-2", "Chase"))).EnsureSuccessStatusCode();
        var again = (await ListAsync(browser)).Connections.Single();
        Assert.Null(again.Problem);
        Assert.Equal(account, again.Accounts.Single().AccountId);
        Assert.Equal(balance, await BalanceAsync(browser, account));
        Assert.Single(await Waiting());
    }

    // A test bank's token is worthless on the live setting, but a real one refused still has access
    [Theory]
    [InlineData("ITEM_NOT_FOUND", "access-production-1", true)]
    [InlineData("INVALID_ACCESS_TOKEN", "access-sandbox-1", true)]
    [InlineData("INVALID_ACCESS_TOKEN", "access-production-1", false)]
    [InlineData("INTERNAL_SERVER_ERROR", "access-sandbox-1", false)]
    public async Task R53_a_bank_is_dropped_only_when_Plaid_no_longer_has_access(string refusal, string token, bool dropped)
    {
        var plaid = new FakePlaid { AccessToken = token };
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;
        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();
        plaid.Status = HttpStatusCode.BadRequest;
        plaid.ErrorCode = refusal;

        var response = await DisconnectAsync(browser);

        Assert.Equal(dropped ? HttpStatusCode.NoContent : HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(dropped ? 0 : 1, (await ListAsync(browser)).Connections.Count);
    }

    [Fact]
    public async Task A_lost_sign_in_is_shown_on_the_bank_and_repaired_with_its_own_token()
    {
        var s = await MatchedAsync();
        await using var _ = s.App;
        s.Plaid.Status = HttpStatusCode.BadRequest;
        s.Plaid.ErrorCode = "ITEM_LOGIN_REQUIRED";

        await SyncAsync(s);
        var bank = (await ListAsync(s.Browser)).Connections.Single();
        Assert.True(bank.NeedsSignIn);

        s.Plaid.Status = HttpStatusCode.OK;
        (await s.Browser.PostAsync($"/api/bank-connections/{bank.Id}/link-token", null)).EnsureSuccessStatusCode();
        using var sent = JsonDocument.Parse(s.Plaid.Calls[^1].Body);
        Assert.Equal(Token, sent.RootElement.GetProperty("access_token").GetString());
        Assert.False(sent.RootElement.TryGetProperty("products", out var unused));
        await SyncAsync(s);
        Assert.False((await ListAsync(s.Browser)).Connections.Single().NeedsSignIn);
    }
}
