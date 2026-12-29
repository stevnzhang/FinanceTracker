using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Api.Modules.Ledger.Features.ManageRules;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;
using FinanceTracker.Api.Modules.Reporting.Features.AccountBalances;
using FinanceTracker.Api.Modules.Reporting.Features.PeriodSummary;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Ingestion;

/// <summary>A pretend Plaid and the steps every bank test starts with; the tests are in several classes so they run in parallel</summary>
public abstract class BankConnectionTestBase(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    protected ApiFixture Fixture { get; } = fixture;

    protected const string Token = "access-sandbox-test-token";

    /// <summary>Answers as Plaid would with one checking account, and keeps what was sent</summary>
    protected sealed class FakePlaid : HttpMessageHandler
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
        public object? SecondAccount { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (TimesOut) throw new TaskCanceledException();
            Calls.Add((request.RequestUri!.AbsoluteUri, await request.Content!.ReadAsStringAsync(cancellationToken)));
            var json = Status != HttpStatusCode.OK ? $$"""{"error_code":"{{ErrorCode}}"}""" : request.RequestUri.AbsolutePath switch
            {
                "/link/token/create" => """{"link_token":"link-sandbox-1"}""",
                "/accounts/get" => JsonSerializer.Serialize(new { accounts = SecondAccount is null ? new[] { Account } : [Account, SecondAccount] }),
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
        public static object Charge(string id, decimal amount, string date = "2027-01-05", bool pending = false, string? purchased = null, string text = "BLUE BOTTLE COFFEE", string? merchant = null, string? category = null, string account = "plaid-checking", string? pendingId = null) => new
        {
            transaction_id = id, account_id = account, amount, date, authorized_date = purchased,
            name = "Blue Bottle", original_description = text, pending, pending_transaction_id = pendingId, merchant_name = merchant,
            personal_finance_category = category is null ? null : new { primary = "UNUSED", detailed = category },
        };

        /// <summary>What the next sync reports, replacing what the last one did</summary>
        public void Next(object[]? added = null, object[]? modified = null, string[]? removed = null)
        {
            Added.Clear(); Modified.Clear(); Removed.Clear();
            Added.AddRange(added ?? []); Modified.AddRange(modified ?? []); Removed.AddRange(removed ?? []);
        }
    }

    protected async Task<(WebApplicationFactory<Program> App, HttpClient Browser, string Database)> StartAsync(FakePlaid plaid, bool keys = true, string environment = "")
    {
        var database = await Fixture.CopyDatabaseAsync();
        var app = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Default", database);
            host.UseSetting("Plaid:ClientId", keys ? "test-client" : "");
            host.UseSetting("Plaid:Secret", keys ? "test-secret" : "");
            host.UseSetting("Plaid:Environment", environment);
            host.ConfigureTestServices(services =>
                services.AddHttpClient<PlaidClient>().ConfigurePrimaryHttpMessageHandler(() => plaid));
        });
        return (app, Fixture.CreateSignedInBrowser(app), database);
    }

    protected sealed record Setup(WebApplicationFactory<Program> App, HttpClient Browser, Guid AccountId, Guid BankAccountId, FakePlaid Plaid);

    /// <summary>A connected bank whose account is matched with one of yours, after a first sync of the charges given</summary>
    protected async Task<Setup> MatchedAsync(params object[] charges)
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

    protected static async Task SyncAsync(Setup s) => (await s.Browser.PostAsync("/api/bank-connections/sync", null)).EnsureSuccessStatusCode();

    protected static async Task<BankConnectionsResponse> ListAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<BankConnectionsResponse>("/api/bank-connections", LedgerApi.Json))!;

    protected static async Task<InboxResponse> WaitingAsync(Setup s) =>
        (await s.Browser.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;

    protected static async Task<BankInboxResponse> BankInboxAsync(Setup s) =>
        (await s.Browser.GetFromJsonAsync<BankInboxResponse>("/api/bank-connections/inbox", LedgerApi.Json))!;

    protected static async Task<List<InboxItem>> ItemsAsync(Setup s)
    {
        var inbox = await WaitingAsync(s);
        return [.. inbox.NeedsYou, .. inbox.LooksRight];
    }

    protected static async Task ConfirmAsync(HttpClient browser, InboxItem item, Guid categoryId) =>
        (await browser.PostAsJsonAsync("/api/inbox/confirm", new ConfirmRequest([new(item.TransactionId, item.PayeeName, categoryId)]))).EnsureSuccessStatusCode();

    protected static object Checking(decimal balance, string mask = "4411") => new
    {
        account_id = "plaid-checking", name = "Total Checking", mask, type = "depository", subtype = "checking", balances = new { current = balance },
    };

    protected static async Task<decimal> BalanceAsync(HttpClient browser, Guid accountId) =>
        (await browser.TransactionsAsync(accountId)).Sum(t => t.Amount);

    protected static object Payment(string id, decimal amount, string date = "2027-01-05") =>
        FakePlaid.Charge(id, amount, date, text: "CHASE CARD AUTOPAY", category: "LOAN_PAYMENTS_CREDIT_CARD_PAYMENT");

    protected static object OnCard(string id, decimal amount, string date = "2027-01-07", string? category = null) =>
        FakePlaid.Charge(id, amount, date, text: "PAYMENT THANK YOU", category: category, account: "plaid-card");

    /// <summary>A connected bank with a checking account and a card, after a first sync of the charges given</summary>
    protected async Task<(Setup Setup, Guid CardId)> CheckingAndCardAsync(params object[] charges)
    {
        var plaid = new FakePlaid
        {
            Account = Checking(1000m),
            SecondAccount = new { account_id = "plaid-card", name = "Freedom", mask = "9911", type = "credit", subtype = "credit card", balances = new { current = 0m } },
        };
        plaid.Next(charges);
        var (app, browser, _) = await StartAsync(plaid);
        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();
        var accounts = (await ListAsync(browser)).Connections.Single().Accounts;
        var (checking, card) = (accounts.Single(a => a.Mask == "4411"), accounts.Single(a => a.Mask == "9911"));
        return (new(app, browser, checking.AccountId!.Value, checking.Id, plaid), card.AccountId!.Value);
    }

    protected static async Task<HttpResponseMessage> DisconnectAsync(HttpClient browser) =>
        await browser.DeleteAsync($"/api/bank-connections/{(await ListAsync(browser)).Connections.Single().Id}");
}

/// <summary>Connecting a bank and the Plaid settings</summary>
public class BankConnectionTests(ApiFixture fixture) : BankConnectionTestBase(fixture)
{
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

        await using var db = Fixture.CreateDb(database);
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
        await using var db = Fixture.CreateDb(database);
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

/// <summary>Matching bank accounts, and which charges count at once or wait</summary>
public class BankConnectionFilingTests(ApiFixture fixture) : BankConnectionTestBase(fixture)
{
    [Fact]
    public async Task R50_a_new_bank_account_gets_one_that_agrees_with_the_bank()
    {
        var plaid = new FakePlaid { Account = Checking(100m) };
        plaid.Next([FakePlaid.Charge("coffee-1", 6.50m), FakePlaid.Charge("pending-1", 3m, pending: true, category: "FOOD_AND_DRINK_COFFEE")]);
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;

        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();

        var bank = (await ListAsync(browser)).Connections.Single();
        var accountId = Assert.Single(bank.Accounts).AccountId!.Value;
        var waiting = (await browser.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;
        await ConfirmAsync(browser, Assert.Single(waiting.NeedsYou), (await browser.CategoryAsync("Misc")).Id);
        Assert.Equal(100m, (await browser.TransactionsAsync(accountId)).Where(t => !t.IsPending).Sum(t => t.Amount));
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
    public async Task R51_a_posted_charge_counts_at_once_and_one_without_a_category_is_also_in_the_inbox()
    {
        var s = await MatchedAsync(FakePlaid.Charge("coffee", 6.50m, category: "FOOD_AND_DRINK_COFFEE"), FakePlaid.Charge("odd", 9m, text: "SQ *ODD THING"));
        await using var _ = s.App;

        var item = Assert.Single(await ItemsAsync(s));
        Assert.Equal((-9m, (Guid?)null), (item.Amount, item.CategoryId));
        var listed = (await s.Browser.TransactionsAsync(s.AccountId)).Where(t => t.BankName != null).OrderBy(t => t.Amount).ToList();
        Assert.Equal([(-9m, null), (-6.50m, (Guid?)(await s.Browser.CategoryAsync("Restaurants")).Id)], listed.Select(t => (t.Amount, t.Lines.Single().CategoryId)));
        Assert.All(listed, t => Assert.NotNull(t.PayeeId));
        var january = await s.Browser.SendOkAsync<PeriodSummaryResponse>(HttpMethod.Get, "/api/reports/summary?from=2027-01-01&to=2027-01-31");
        Assert.Equal(15.50m, january.Spending);

        await ConfirmAsync(s.Browser, item, (await s.Browser.CategoryAsync("Misc")).Id);
        Assert.Empty(await ItemsAsync(s));
        Assert.Equal(2, (await s.Browser.TransactionsAsync(s.AccountId)).Count(t => t.BankName != null));
    }

    [Theory]
    [InlineData("TRANSFER_OUT_OTHER_TRANSFER_OUT", 50, "ONLINE MOVE")]
    [InlineData("TRANSFER_OUT_ACCOUNT_TRANSFER", 50, "ZELLE PAYMENT TO ALEX")]
    [InlineData("TRANSFER_IN_ACCOUNT_TRANSFER", -50, "VENMO CASHOUT")]
    [InlineData(null, -50, "ONLINE MOVE")]
    public async Task R51_what_may_be_a_transfer_and_money_in_without_a_category_wait(string? category, int amount, string text)
    {
        var s = await MatchedAsync(FakePlaid.Charge("move", amount, text: text, category: category));
        await using var _ = s.App;

        Assert.Equal(-amount, Assert.Single(await ItemsAsync(s)).Amount);
        Assert.DoesNotContain(await s.Browser.TransactionsAsync(s.AccountId), t => t.BankName != null);
    }

    [Theory]
    [InlineData("TRANSFER_OUT_ACCOUNT_TRANSFER", 50, "Internal transfer")]
    [InlineData("TRANSFER_IN_SAVINGS", -50, "Internal transfer")]
    [InlineData("LOAN_PAYMENTS_CREDIT_CARD_PAYMENT", 50, "Credit card payment")]
    [InlineData("LOAN_PAYMENTS_OTHER_PAYMENT", 50, "Credit card payment")]
    public async Task R57_a_clear_transfer_or_card_payment_is_filed_by_itself_and_is_not_spending_or_income(string label, int amount, string category)
    {
        var s = await MatchedAsync(FakePlaid.Charge("move", amount, text: "ONLINE MOVE", category: label));
        await using var _ = s.App;

        Assert.Empty(await ItemsAsync(s));
        var filed = Assert.Single(await s.Browser.TransactionsAsync(s.AccountId), t => t.BankName != null);
        Assert.Equal((-amount, (await s.Browser.CategoryAsync(category)).Id, null), (filed.Amount, filed.Lines.Single().CategoryId!.Value, filed.TransferAccountId));
        var january = await s.Browser.SendOkAsync<PeriodSummaryResponse>(HttpMethod.Get, "/api/reports/summary?from=2027-01-01&to=2027-01-31");
        Assert.Equal((0m, 0m), (january.Spending, january.Income));

        var update = new UpdateTransactionRequest(s.AccountId, filed.Date, filed.Amount, filed.PayeeId, null, null, null,
            [new((await s.Browser.CategoryAsync("Misc")).Id, filed.Amount)]);
        await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{filed.Id}", update);
        january = await s.Browser.SendOkAsync<PeriodSummaryResponse>(HttpMethod.Get, "/api/reports/summary?from=2027-01-01&to=2027-01-31");
        Assert.Equal(amount, january.Spending);
    }

    [Fact]
    public async Task R51_a_charge_that_may_be_one_of_two_entries_of_yours_waits_so_it_never_counts_twice()
    {
        var s = await MatchedAsync();
        await using var _ = s.App;
        var misc = (await s.Browser.CategoryAsync("Misc")).Id;
        foreach (var day in new[] { 4, 6 })
            await s.Browser.CreateTransactionAsync(LedgerApi.NewTransaction(s.AccountId, -6.50m, misc, new DateOnly(2027, 1, day)));

        s.Plaid.Next([FakePlaid.Charge("coffee", 6.50m, category: "FOOD_AND_DRINK_COFFEE")]);
        await SyncAsync(s);

        Assert.Single((await WaitingAsync(s)).Merges);
        Assert.DoesNotContain(await s.Browser.TransactionsAsync(s.AccountId), t => t.BankName != null);
    }
}

/// <summary>Categories, payees, card payments and rules on arriving charges</summary>
public class BankConnectionCategoryTests(ApiFixture fixture) : BankConnectionTestBase(fixture)
{
    [Fact]
    public async Task R55_the_category_you_gave_a_payee_beats_the_banks()
    {
        var s = await MatchedAsync(FakePlaid.Charge("sb-1", 6.50m, text: "STARBUCKS 7653", merchant: "Starbucks", category: "FOOD_AND_DRINK_COFFEE"));
        await using var _ = s.App;
        async Task<TransactionResponse> ChargeAsync(decimal amount) => (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.Amount == amount);
        var gifts = (await s.Browser.CategoryAsync("Gifts")).Id;
        var first = await ChargeAsync(-6.50m);

        await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{first.Id}", first.ToUpdate() with { Lines = [new(gifts, -6.50m)] });
        s.Plaid.Next([FakePlaid.Charge("sb-2", 7m, text: "STARBUCKS 0021", merchant: "Starbucks", category: "FOOD_AND_DRINK_COFFEE")]);
        await SyncAsync(s);

        var second = await ChargeAsync(-7m);
        Assert.Equal((first.PayeeId, (Guid?)gifts), (second.PayeeId, second.Lines.Single().CategoryId));
        Assert.Empty(await ItemsAsync(s));
    }

    [Theory]
    [InlineData("INCOME_SALARY", "Paycheck")]
    [InlineData("INCOME_TAX_REFUND", "Other income")]
    [InlineData("INCOME_INTEREST_EARNED", "Interest")]
    [InlineData("BANK_FEES_ATM_FEES", "Fees & interest")]
    [InlineData("TRANSFER_OUT_WITHDRAWAL", "Cash spending")]
    [InlineData("FOOD_AND_DRINK_GROCERIES", "Groceries")]
    [InlineData("FOOD_AND_DRINK_FAST_FOOD", "Restaurants")]
    [InlineData("ENTERTAINMENT_VIDEO_GAMES", "Leisure")]
    [InlineData("ENTERTAINMENT_TV_AND_MOVIES", "Subscriptions")]
    [InlineData("GENERAL_MERCHANDISE_SUPERSTORES", "Shopping")]
    [InlineData("GENERAL_MERCHANDISE_GIFTS_AND_NOVELTIES", "Gifts")]
    [InlineData("HOME_IMPROVEMENT_FURNITURE", "Home")]
    [InlineData("MEDICAL_DENTAL_CARE", "Health")]
    [InlineData("PERSONAL_CARE_HAIR_AND_BEAUTY", "Personal care")]
    [InlineData("GENERAL_SERVICES_EDUCATION", "Education")]
    [InlineData("GENERAL_SERVICES_INSURANCE", "Misc")]
    [InlineData("GOVERNMENT_AND_NON_PROFIT_DONATIONS", "Donations")]
    [InlineData("GOVERNMENT_AND_NON_PROFIT_TAX_PAYMENT", "Taxes")]
    [InlineData("TRANSPORTATION_GAS", "Transportation")]
    [InlineData("TRAVEL_FLIGHTS", "Travel")]
    [InlineData("RENT_AND_UTILITIES_RENT", "Rent")]
    [InlineData("RENT_AND_UTILITIES_WATER", "Utilities")]
    [InlineData("LOAN_PAYMENTS_STUDENT_LOAN_PAYMENT", null)]
    [InlineData("OTHER_OTHER", null)]
    public async Task R55_Plaids_categories_land_on_yours(string detailed, string? expected)
    {
        Assert.Equal(expected, PlaidCategories.NameFor(detailed, "BLUE BOTTLE COFFEE"));
        // The shared database starts with the same categories a new one does, some of them archived
        if (expected is not null)
            Assert.Contains(await (await Fixture.CreateSignedInBrowserAsync()).CategoriesAsync(includeArchived: true), c => c.Name == expected);
    }

    [Fact]
    public async Task R55_the_payee_you_gave_a_charge_is_remembered()
    {
        var s = await MatchedAsync(FakePlaid.Charge("a", 6.50m, text: "TST* BLZ 31", category: "FOOD_AND_DRINK_RESTAURANT"));
        await using var _ = s.App;
        var pizza = await s.Browser.CreatePayeeAsync();
        var first = (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.Amount == -6.50m);

        await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{first.Id}", first.ToUpdate() with { PayeeId = pizza.Id });
        s.Plaid.Next([FakePlaid.Charge("b", 7m, text: "TST* BLZ 31", category: "FOOD_AND_DRINK_RESTAURANT")]);
        await SyncAsync(s);

        Assert.Equal(pizza.Id, (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.Amount == -7m).PayeeId);
    }

    [Fact]
    public async Task R55_undoing_a_category_leaves_the_charge_uncategorized_and_the_payee_without_it()
    {
        var s = await MatchedAsync(FakePlaid.Charge("odd", 9m, text: "ODD THING"));
        await using var _ = s.App;
        var before = (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.Amount == -9m);
        var url = $"/api/transactions/{before.Id}";
        await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, url, before.ToUpdate() with { Lines = [new((await s.Browser.CategoryAsync("Gifts")).Id, -9m)] });

        var undone = await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, url, before.ToUpdate() with { Lines = [new(null, -9m)] });

        Assert.Null(undone.Lines.Single().CategoryId);
        Assert.Null((await s.Browser.PayeesAsync()).Single(p => p.Id == before.PayeeId).DefaultCategoryId);
        Assert.Single(await ItemsAsync(s));
    }

    [Fact]
    public async Task R55_a_card_payment_you_named_once_becomes_a_transfer_by_itself()
    {
        var s = await MatchedAsync(FakePlaid.Charge("pay-1", 50m, text: "CARD AUTOPAY", category: "TRANSFER_OUT_OTHER_TRANSFER_OUT"));
        await using var _ = s.App;
        var card = await s.Browser.CreateAccountAsync();
        var item = Assert.Single(await ItemsAsync(s));
        (await s.Browser.PostAsJsonAsync("/api/inbox/confirm", new ConfirmRequest([new(item.TransactionId, item.PayeeName, null, card.Id)]))).EnsureSuccessStatusCode();

        s.Plaid.Next([FakePlaid.Charge("pay-2", 60m, text: "CARD AUTOPAY", category: "LOAN_PAYMENTS_CREDIT_CARD_PAYMENT")]);
        await SyncAsync(s);

        Assert.Empty(await ItemsAsync(s));
        Assert.Equal(card.Id, (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.Amount == -60m).TransferAccountId);
        Assert.Contains(await s.Browser.TransactionsAsync(card.Id), t => t.Amount == 60m);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("LOAN_PAYMENTS_CREDIT_CARD_PAYMENT")]
    public async Task R56_a_payment_that_arrives_on_your_card_becomes_a_transfer_by_itself(string? label)
    {
        var (s, card) = await CheckingAndCardAsync(Payment("out", 50m));
        await using var _ = s.App;
        Assert.Empty(await ItemsAsync(s));

        s.Plaid.Next([OnCard("in", -50m, category: label)]);
        await SyncAsync(s);

        Assert.Empty(await ItemsAsync(s));
        var paid = Assert.Single(await s.Browser.TransactionsAsync(s.AccountId), t => t.BankName != null);
        var arrived = Assert.Single(await s.Browser.TransactionsAsync(card), t => t.BankName != null);
        Assert.Equal((-50m, card, 50m, s.AccountId), (paid.Amount, paid.TransferAccountId!.Value, arrived.Amount, arrived.TransferAccountId!.Value));
        Assert.Equal(paid.TransferGroupId, arrived.TransferGroupId);
        var january = await s.Browser.SendOkAsync<PeriodSummaryResponse>(HttpMethod.Get, "/api/reports/summary?from=2027-01-01&to=2027-01-31");
        Assert.Equal((0m, 0m), (january.Spending, january.Income));
    }

    private static async Task<RuleResponse> RuleAsync(
        HttpClient browser, string name, Guid? category = null, string? payee = null, IgnoredFrom ignore = IgnoredFrom.None) =>
        await browser.SendOkAsync<RuleResponse>(HttpMethod.Post, "/api/rules",
            new CreateRuleRequest(Guid.NewGuid(), new(name, null, null, null, category, payee, ignore)));

    private static async Task<TransactionResponse> ChargeOfAsync(Setup s, decimal amount) =>
        (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.Amount == amount);

    [Fact]
    public async Task R63_a_rule_finds_the_banks_text_and_changes_a_reviewed_charge_as_counted()
    {
        var s = await MatchedAsync(FakePlaid.Charge("a", 6.50m, category: "FOOD_AND_DRINK_COFFEE"), FakePlaid.Charge("b", 8m, category: "FOOD_AND_DRINK_COFFEE"),
            FakePlaid.Charge("odd", 9m, text: "SQ *ODD THING"));
        await using var _ = s.App;
        var groceries = (await s.Browser.CategoryAsync("Groceries")).Id;
        var reviewed = await ChargeOfAsync(s, -6.50m);
        await s.Browser.SendOkAsync<ReviewResponse>(HttpMethod.Post, "/api/transactions/review", new ReviewRequest([reviewed.Id], ReviewStatus.Reviewed));
        // Renamed, so only the bank's text still says what the rule looks for
        var other = await s.Browser.SendOkAsync<PayeeResponse>(HttpMethod.Post, "/api/payees", new CreatePayeeRequest(Guid.NewGuid(), "Corner", null));
        await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{reviewed.Id}", reviewed.ToUpdate() with { PayeeId = other.Id });
        var payeesBefore = (await s.Browser.PayeesAsync()).Select(p => (p.Id, p.DefaultCategoryId, string.Join(",", p.BankNames))).Order().ToList();

        var request = new RuleRequest("blue bottle", null, null, null, groceries, null, IgnoredFrom.None);
        var preview = await s.Browser.SendOkAsync<RulePreview>(HttpMethod.Get, $"/api/rules/preview?keyword=blue%20bottle&categoryId={groceries}");
        await RuleAsync(s.Browser, "blue bottle", groceries);

        Assert.Equal((2, 2), (preview.Matches, preview.Changes));
        var changed = (await s.Browser.TransactionsAsync(s.AccountId)).Where(t => t.BankName != null && t.Lines.Single().CategoryId == groceries).ToList();
        Assert.Equal([-8m, -6.50m], changed.Select(t => t.Amount).Order());
        Assert.Equal(ReviewStatus.Reviewed, changed.Single(t => t.Id == reviewed.Id).Review);
        Assert.Equal(ReviewStatus.Unreviewed, changed.Single(t => t.Id != reviewed.Id).Review);
        Assert.Equal(payeesBefore, (await s.Browser.PayeesAsync()).Select(p => (p.Id, p.DefaultCategoryId, string.Join(",", p.BankNames))).Order().ToList());
    }

    [Fact]
    public async Task R64_an_arriving_charge_runs_the_rules_once_and_teaches_nothing()
    {
        var s = await MatchedAsync(FakePlaid.Charge("first", 6.50m, category: "FOOD_AND_DRINK_COFFEE"),
            FakePlaid.Charge("odd-0", 1m, text: "SQ *ODD THING"));
        await using var _ = s.App;
        var (groceries, shopping) = ((await s.Browser.CategoryAsync("Groceries")).Id, (await s.Browser.CategoryAsync("Shopping")).Id);
        await RuleAsync(s.Browser, "blue bottle", groceries, ignore: IgnoredFrom.Budget);
        await RuleAsync(s.Browser, "odd", payee: "Odd Shop");

        s.Plaid.Next([FakePlaid.Charge("second", 8m, category: "FOOD_AND_DRINK_COFFEE"), FakePlaid.Charge("odd", 9m, text: "SQ *ODD THING")]);
        await SyncAsync(s);

        var filed = await ChargeOfAsync(s, -8m);
        Assert.Equal((groceries, IgnoredFrom.Budget, ReviewStatus.Unreviewed), (filed.Lines.Single().CategoryId!.Value, filed.Ignored, filed.Review));
        var payee = (await s.Browser.PayeesAsync()).Single(p => p.Id == filed.PayeeId);
        Assert.NotEqual(groceries, payee.DefaultCategoryId);
        var odd = await ChargeOfAsync(s, -9m);
        var renamed = (await s.Browser.PayeesAsync()).Single(p => p.Id == odd.PayeeId);
        Assert.Equal(("Odd Shop", (Guid?)null, 0), (renamed.Name, renamed.DefaultCategoryId, renamed.BankNames.Count));

        await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{filed.Id}",
            filed.ToUpdate() with { Lines = [new(shopping, -8m)], Ignored = IgnoredFrom.None });
        s.Plaid.Next([]);
        await SyncAsync(s);

        var kept = await ChargeOfAsync(s, -8m);
        Assert.Equal((shopping, IgnoredFrom.None), (kept.Lines.Single().CategoryId!.Value, kept.Ignored));
    }

    [Fact]
    public async Task R64_the_newest_rule_wins_and_a_rule_only_learns_nothing_from_a_new_name()
    {
        var s = await MatchedAsync(FakePlaid.Charge("first", 6.50m));
        await using var _ = s.App;
        var (groceries, shopping) = ((await s.Browser.CategoryAsync("Groceries")).Id, (await s.Browser.CategoryAsync("Shopping")).Id);
        await RuleAsync(s.Browser, "blue", groceries, ignore: IgnoredFrom.Budget);
        await RuleAsync(s.Browser, "bottle", shopping, payee: "Coffee Bar");

        s.Plaid.Next([FakePlaid.Charge("second", 8m)]);
        await SyncAsync(s);

        var filed = await ChargeOfAsync(s, -8m);
        Assert.Equal((shopping, IgnoredFrom.Budget), (filed.Lines.Single().CategoryId!.Value, filed.Ignored));
        var payee = (await s.Browser.PayeesAsync()).Single(p => p.Id == filed.PayeeId);
        Assert.Equal(("Coffee Bar", (Guid?)null, 0), (payee.Name, payee.DefaultCategoryId, payee.BankNames.Count));
    }

    [Fact]
    public async Task R64_a_payment_that_pairs_with_your_card_is_a_transfer_whatever_the_rules_say()
    {
        var (s, card) = await CheckingAndCardAsync(FakePlaid.Charge("seed", 5m, text: "CHASE CARD AUTOPAY"));
        await using var _ = s.App;
        await RuleAsync(s.Browser, "autopay", (await s.Browser.CategoryAsync("Shopping")).Id, ignore: IgnoredFrom.Everything);

        s.Plaid.Next([Payment("out", 50m), OnCard("in", -50m)]);
        await SyncAsync(s);

        var paid = await ChargeOfAsync(s, -50m);
        Assert.Equal((card, IgnoredFrom.None), (paid.TransferAccountId!.Value, paid.Ignored));
    }
}

/// <summary>Reviewed, noteworthy and paired charges</summary>
public class BankConnectionReviewTests(ApiFixture fixture) : BankConnectionTestBase(fixture)
{
    private static async Task<List<TransactionResponse>> WithStatusAsync(HttpClient browser, ReviewStatus status) =>
        (await browser.SendOkAsync<TransactionPage>(HttpMethod.Get, $"/api/transactions/search?review={status}")).Items;

    [Fact]
    public async Task R58_a_charge_the_app_filed_is_unreviewed_until_you_check_change_or_skip_it()
    {
        var s = await MatchedAsync(FakePlaid.Charge("coffee", 6.50m, category: "FOOD_AND_DRINK_COFFEE"), FakePlaid.Charge("tea", 4m, category: "FOOD_AND_DRINK_COFFEE"),
            FakePlaid.Charge("cake", 5m, category: "FOOD_AND_DRINK_COFFEE"), FakePlaid.Charge("odd", 9m, text: "SQ *ODD THING"));
        await using var _ = s.App;
        Assert.Equal([-9m, -6.50m, -5m, -4m], (await WithStatusAsync(s.Browser, ReviewStatus.Unreviewed)).Select(t => t.Amount).Order());

        await ConfirmAsync(s.Browser, Assert.Single(await ItemsAsync(s)), (await s.Browser.CategoryAsync("Misc")).Id);
        var charges = (await s.Browser.TransactionsAsync(s.AccountId)).Where(t => t.BankName != null).ToDictionary(t => t.Amount);
        var coffee = charges[-6.50m];
        await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{coffee.Id}", new UpdateTransactionRequest(
            coffee.AccountId, coffee.Date, coffee.Amount, coffee.PayeeId, null, null, null, [new((await s.Browser.CategoryAsync("Gifts")).Id, coffee.Amount)]));
        await s.Browser.SendOkAsync<ReviewResponse>(HttpMethod.Post, "/api/transactions/review", new ReviewRequest([charges[-4m].Id], ReviewStatus.Reviewed));
        var before = await s.Browser.SendOkAsync<PeriodSummaryResponse>(HttpMethod.Get, "/api/reports/summary?from=2027-01-01&to=2027-01-31");
        await s.Browser.SendOkAsync<ReviewResponse>(HttpMethod.Post, "/api/transactions/review", new ReviewRequest([charges[-5m].Id], ReviewStatus.Skipped));

        Assert.Empty(await WithStatusAsync(s.Browser, ReviewStatus.Unreviewed));
        Assert.Equal([-5m], (await WithStatusAsync(s.Browser, ReviewStatus.Skipped)).Select(t => t.Amount));
        Assert.Equal([-9m, -6.50m, -4m], (await WithStatusAsync(s.Browser, ReviewStatus.Reviewed)).Where(t => t.BankName != null).Select(t => t.Amount).Order());
        Assert.Equal(before.Spending, (await s.Browser.SendOkAsync<PeriodSummaryResponse>(HttpMethod.Get, "/api/reports/summary?from=2027-01-01&to=2027-01-31")).Spending);
    }

    [Fact]
    public async Task R58_marking_one_side_of_a_transfer_marks_both_and_reports_what_each_was()
    {
        var (s, card) = await CheckingAndCardAsync(Payment("out", 50m), OnCard("in", -50m));
        await using var _ = s.App;
        var paid = Assert.Single(await s.Browser.TransactionsAsync(s.AccountId), t => t.TransferAccountId != null);
        Assert.Equal(ReviewStatus.Unreviewed, paid.Review);

        var receipt = await s.Browser.SendOkAsync<ReviewResponse>(HttpMethod.Post, "/api/transactions/review", new ReviewRequest([paid.Id], ReviewStatus.Reviewed));

        Assert.Equal(ReviewStatus.Reviewed, Assert.Single(await s.Browser.TransactionsAsync(card), t => t.TransferAccountId != null).Review);
        var was = Assert.Single(receipt.Previous);
        Assert.Equal((ReviewStatus.Unreviewed, 2), (was.Status, was.Ids.Count));
    }

    [Fact]
    public async Task R58_a_reviewed_payment_stays_reviewed_when_its_other_side_arrives()
    {
        var (s, card) = await CheckingAndCardAsync(Payment("out", 50m));
        await using var _ = s.App;
        var paid = Assert.Single(await s.Browser.TransactionsAsync(s.AccountId), t => t.BankName != null);
        await s.Browser.SendOkAsync<ReviewResponse>(HttpMethod.Post, "/api/transactions/review", new ReviewRequest([paid.Id], ReviewStatus.Reviewed));

        s.Plaid.Next([OnCard("in", -50m)]);
        await SyncAsync(s);

        Assert.Equal((s.AccountId, ReviewStatus.Reviewed),
            (await s.Browser.TransactionsAsync(card)).Where(t => t.BankName != null).Select(t => (t.TransferAccountId!.Value, t.Review)).Single());
    }

    [Fact]
    public async Task R58_your_own_entries_are_reviewed_and_every_match_can_be_ticked()
    {
        var api = await Fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var misc = (await api.CategoryAsync("Misc")).Id;
        foreach (var amount in new[] { -1m, -2m })
            await api.CreateTransactionAsync(new(Guid.NewGuid(), account.Id, new DateOnly(2027, 1, 7), amount, null, null, null, null, [new(misc, amount)]));

        var ids = await api.SendOkAsync<List<Guid>>(HttpMethod.Get, $"/api/transactions/search/ids?accountId={account.Id}&categoryId={misc}&review=Reviewed");
        Assert.Equal(2, ids.Count);

        await api.SendRefusedAsync(HttpMethod.Post, "/api/transactions/review", new ReviewRequest([], ReviewStatus.Skipped), "ids");
    }

    private static async Task<List<(decimal Amount, NoteworthyReason Reason)>> NoteworthyAsync(HttpClient browser, string today = "2027-01-20") =>
        (await browser.SendOkAsync<NoteworthyResponse>(HttpMethod.Get, $"/api/transactions/noteworthy?today={today}"))
            .Items.Select(i => (i.Transaction.Amount, i.Reason)).ToList();

    [Fact]
    public async Task R59_only_charges_out_of_the_ordinary_are_noteworthy()
    {
        const string coffee = "FOOD_AND_DRINK_COFFEE", shop = "GENERAL_MERCHANDISE_OTHER_GENERAL_MERCHANDISE";
        var s = await MatchedAsync(
            FakePlaid.Charge("old-1", 60m, "2026-11-10", text: "CORNER SHOP", category: shop),
            FakePlaid.Charge("old-2", 80m, "2026-12-10", text: "CORNER SHOP", category: shop),
            FakePlaid.Charge("rent-1", 900m, "2026-12-08", text: "BIRCH HOUSING", category: "RENT_AND_UTILITIES_RENT"),
            FakePlaid.Charge("rent-2", 900m, "2027-01-08", text: "BIRCH HOUSING", category: "RENT_AND_UTILITIES_RENT"),
            FakePlaid.Charge("double", 140m, "2027-01-09", text: "CORNER SHOP", category: shop),
            FakePlaid.Charge("large", 160.01m, "2027-01-10", text: "CORNER SHOP", category: shop),
            FakePlaid.Charge("small", 99.99m, "2027-01-11", text: "NEW CAFE", category: coffee),
            FakePlaid.Charge("first", 100m, "2027-01-12", text: "ACME BIKES", category: shop),
            FakePlaid.Charge("odd", 9m, "2027-01-13", text: "SQ *ODD THING"),
            FakePlaid.Charge("card", 500m, "2027-01-14", text: "CARD AUTOPAY", category: "LOAN_PAYMENTS_CREDIT_CARD_PAYMENT"),
            FakePlaid.Charge("interest", -200m, "2027-01-15", text: "INTEREST PAID", category: "INCOME_INTEREST_EARNED"),
            FakePlaid.Charge("pay", -3000m, "2027-01-16", text: "EMPLOYER PAYROLL", category: "INCOME_WAGES"),
            FakePlaid.Charge("zelle", 20m, "2027-01-17", text: "ZELLE PAYMENT TO ALEX", category: coffee));
        await using var _ = s.App;

        Assert.Equal([(-20m, NoteworthyReason.Zelle), (3000m, NoteworthyReason.Payday), (-9m, NoteworthyReason.NoCategory),
            (-100m, NoteworthyReason.NewPayee), (-160.01m, NoteworthyReason.LargerThanUsual)], await NoteworthyAsync(s.Browser));
    }

    [Fact]
    public async Task R59_cards_look_back_14_days_and_leave_out_what_you_marked()
    {
        var s = await MatchedAsync(FakePlaid.Charge("old", 200m, "2027-01-06", text: "SHOP ONE", category: "FOOD_AND_DRINK_COFFEE"),
            FakePlaid.Charge("edge", 201m, "2027-01-07", text: "SHOP TWO", category: "FOOD_AND_DRINK_COFFEE"),
            FakePlaid.Charge("new", 202m, "2027-01-20", text: "SHOP THREE", category: "FOOD_AND_DRINK_COFFEE"));
        await using var _ = s.App;
        Assert.Equal([-202m, -201m], (await NoteworthyAsync(s.Browser)).Select(i => i.Amount));

        var charges = (await s.Browser.TransactionsAsync(s.AccountId)).ToDictionary(t => t.Amount, t => t.Id);
        await s.Browser.SendOkAsync<ReviewResponse>(HttpMethod.Post, "/api/transactions/review", new ReviewRequest([charges[-202m]], ReviewStatus.Skipped));

        var left = await s.Browser.SendOkAsync<NoteworthyResponse>(HttpMethod.Get, "/api/transactions/noteworthy?today=2027-01-20");
        Assert.Equal([-201m], left.Items.Select(i => i.Transaction.Amount));
        Assert.Equal(2, left.Unreviewed);
    }

    [Fact]
    public async Task R56_a_payment_that_could_go_two_ways_waits_for_you()
    {
        var (s, _) = await CheckingAndCardAsync(Payment("out-1", 50m), Payment("out-2", 50m, "2027-01-06"), OnCard("in", -50m));
        await using var __ = s.App;

        Assert.Equal([50m], (await ItemsAsync(s)).Select(i => i.Amount));
        Assert.DoesNotContain(await s.Browser.TransactionsAsync(s.AccountId), t => t.TransferAccountId != null);
    }

    [Fact]
    public async Task R56_a_named_payment_and_its_labeled_arrival_on_the_same_day_are_one_transfer()
    {
        var (s, card) = await CheckingAndCardAsync(FakePlaid.Charge("out-1", 40m, text: "MOVE TO FREEDOM", category: "TRANSFER_OUT_OTHER_TRANSFER_OUT"));
        await using var _ = s.App;
        var item = Assert.Single(await ItemsAsync(s));
        (await s.Browser.PostAsJsonAsync("/api/inbox/confirm", new ConfirmRequest([new(item.TransactionId, item.PayeeName, null, card)]))).EnsureSuccessStatusCode();

        s.Plaid.Next([FakePlaid.Charge("out-2", 50m, "2027-01-20", text: "MOVE TO FREEDOM", category: "TRANSFER_OUT_OTHER_TRANSFER_OUT"),
            OnCard("in-2", -50m, "2027-01-20", "LOAN_PAYMENTS_CREDIT_CARD_PAYMENT")]);
        await SyncAsync(s);

        Assert.Equal(s.AccountId, Assert.Single(await s.Browser.TransactionsAsync(card), t => t.Amount == 50m).TransferAccountId);
    }

    [Theory]
    [InlineData(-50, "2027-01-11", null)]
    [InlineData(-49, "2027-01-07", null)]
    [InlineData(-50, "2027-01-07", "GENERAL_MERCHANDISE_OTHER_GENERAL_MERCHANDISE")]
    public async Task R56_another_amount_a_later_day_or_a_refund_is_not_the_payment(int amount, string date, string? category)
    {
        var (s, _) = await CheckingAndCardAsync(Payment("out", 50m), OnCard("in", amount, date, category));
        await using var __ = s.App;

        Assert.Contains(await s.Browser.TransactionsAsync(s.AccountId), t => t.Amount == -50m);
        Assert.DoesNotContain(await s.Browser.TransactionsAsync(s.AccountId), t => t.TransferAccountId != null);
    }
}

/// <summary>What a later sync changes, and the balances the bank reports</summary>
public class BankConnectionSyncTests(ApiFixture fixture) : BankConnectionTestBase(fixture)
{
    [Fact]
    public async Task R54_a_bank_charges_amount_and_date_are_locked_and_the_rest_is_yours()
    {
        var s = await MatchedAsync(FakePlaid.Charge("coffee", 6.50m, category: "FOOD_AND_DRINK_COFFEE"));
        await using var _ = s.App;
        var charge = (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.BankName != null);
        var misc = (await s.Browser.CategoryAsync("Misc")).Id;
        var url = $"/api/transactions/{charge.Id}";

        await s.Browser.SendRefusedAsync(HttpMethod.Put, url, charge.ToUpdate() with { Amount = -7m, Lines = [new(misc, -7m)] }, "amount");
        await s.Browser.SendRefusedAsync(HttpMethod.Put, url, charge.ToUpdate() with { Date = new DateOnly(2027, 1, 6) }, "date");
        await s.Browser.SendRefusedAsync(HttpMethod.Post, url + "/move", new MoveTransactionRequest(null, null, new DateOnly(2027, 1, 6)), "date");

        var split = await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, url, charge.ToUpdate() with { Notes = "with Sam", Lines = [new(misc, -5m), new(misc, -1.50m)] });
        Assert.Equal(("with Sam", 2), (split.Notes, split.Lines.Count));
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

        // Known now, so it is filed without asking
        Assert.Empty(await ItemsAsync(s));
        var charges = (await s.Browser.TransactionsAsync(s.AccountId)).Where(t => t.BankName != null).ToList();
        Assert.Equal(2, charges.Count);
        Assert.Single(charges.Select(t => (t.PayeeId, t.Lines.Single().CategoryId)).Distinct());
    }

    private static async Task<AccountBalancesResponse> BalancesAsync(HttpClient browser, DateOnly asOf) =>
        await browser.SendOkAsync<AccountBalancesResponse>(HttpMethod.Get, $"/api/reports/balances?asOf={asOf:yyyy-MM-dd}");

    [Fact]
    public async Task R52_a_connected_account_shows_the_banks_number_whatever_its_transactions_add_up_to()
    {
        var today = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);
        var plaid = new FakePlaid { Account = Checking(100m) };
        plaid.Next([FakePlaid.Charge("old", 1m, date: $"{today.AddDays(-9):yyyy-MM-dd}"), FakePlaid.Charge("coffee-1", 6.50m, date: $"{today:yyyy-MM-dd}")]);
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;
        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();
        plaid.Account = Checking(90m);
        plaid.Next();
        (await browser.PostAsync("/api/bank-connections/sync", null)).EnsureSuccessStatusCode();
        var account = (await ListAsync(browser)).Connections.Single().Accounts.Single();

        Assert.Equal(90m, account.Balance);
        Assert.Equal((90m, 90m), ((await BalancesAsync(browser, today)).Accounts.Single().Balance, (await BalancesAsync(browser, today.AddDays(20))).NetWorth));
        // An earlier day takes back what has happened since
        Assert.Equal(96.50m, (await BalancesAsync(browser, today.AddDays(-1))).Balance);
        Assert.Empty((await BalancesAsync(browser, today.AddDays(-30))).Accounts);
        await browser.SendRefusedAsync(HttpMethod.Post, $"/api/accounts/{account.AccountId}/adjust", new AdjustBalanceRequest(Guid.NewGuid(), 80m), "balance");

        // Disconnected, it goes back to what its transactions add up to
        (await DisconnectAsync(browser)).EnsureSuccessStatusCode();
        Assert.Equal(100m, (await BalancesAsync(browser, today)).Balance);
    }

    [Fact]
    public async Task R52_what_a_card_owes_is_negative()
    {
        var plaid = new FakePlaid
        {
            Account = new { account_id = "plaid-checking", name = "Card", mask = "5500", type = "credit", subtype = "credit card", balances = new { current = 40m } },
        };
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;

        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();

        Assert.Equal(-40m, (await ListAsync(browser)).Connections.Single().Accounts.Single().Balance);
        Assert.Equal(40m, (await BalancesAsync(browser, DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime))).Owed);
    }

    private static async Task<TransactionResponse?> FromBankAsync(Setup s) =>
        (await s.Browser.TransactionsAsync(s.AccountId)).SingleOrDefault(t => t.BankName != null);

    private static async Task<decimal> SpentInJanuaryAsync(Setup s) =>
        (await s.Browser.SendOkAsync<PeriodSummaryResponse>(HttpMethod.Get, "/api/reports/summary?from=2027-01-01&to=2027-01-31")).Spending;

    private static async Task GiveCategoryAsync(Setup s, TransactionResponse t, Guid categoryId) =>
        await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{t.Id}",
            new UpdateTransactionRequest(s.AccountId, t.Date, t.Amount, t.PayeeId, "Dinner", null, null, [new(categoryId, t.Amount)]));

    [Fact]
    public async Task R47_a_pending_charge_counts_at_once_and_posts_as_the_same_transaction()
    {
        var s = await MatchedAsync(FakePlaid.Charge("pending-1", 40m, pending: true, category: "FOOD_AND_DRINK_COFFEE"));
        await using var _ = s.App;

        var pending = (await FromBankAsync(s))!;
        Assert.Equal((-40m, true), (pending.Amount, pending.IsPending));
        Assert.Equal(40m, await SpentInJanuaryAsync(s));
        var gifts = (await s.Browser.CategoryAsync("Gifts")).Id;
        await GiveCategoryAsync(s, pending, gifts);

        s.Plaid.Next(added: [FakePlaid.Charge("posted-1", 48m, date: "2027-01-06", category: "FOOD_AND_DRINK_COFFEE", pendingId: "pending-1")], removed: ["pending-1"]);
        await SyncAsync(s);
        await SyncAsync(s);

        var posted = (await FromBankAsync(s))!;
        Assert.Equal((pending.Id, -48m, new DateOnly(2027, 1, 6), false), (posted.Id, posted.Amount, posted.Date, posted.IsPending));
        Assert.Equal((gifts, "Dinner"), (posted.Lines.Single().CategoryId!.Value, posted.Notes));
        Assert.Equal(48m, await SpentInJanuaryAsync(s));
    }

    [Fact]
    public async Task R47_a_pending_charge_the_bank_drops_goes_and_one_it_changes_follows()
    {
        var s = await MatchedAsync(FakePlaid.Charge("pending-1", 40m, pending: true, category: "FOOD_AND_DRINK_COFFEE"));
        await using var _ = s.App;

        s.Plaid.Next(modified: [FakePlaid.Charge("pending-1", 45m, pending: true, category: "FOOD_AND_DRINK_COFFEE")]);
        await SyncAsync(s);
        Assert.Equal((-45m, true), ((await FromBankAsync(s))!.Amount, (await FromBankAsync(s))!.IsPending));

        s.Plaid.Next(removed: ["pending-1"]);
        await SyncAsync(s);
        Assert.Null(await FromBankAsync(s));
        Assert.Equal(0m, await SpentInJanuaryAsync(s));
    }

    [Fact]
    public async Task R47_a_posted_charge_the_bank_does_not_link_still_takes_over_the_pending_one_of_the_same_amount()
    {
        var s = await MatchedAsync(FakePlaid.Charge("pending-1", 40m, pending: true, category: "FOOD_AND_DRINK_COFFEE"));
        await using var _ = s.App;
        var pending = (await FromBankAsync(s))!;

        s.Plaid.Next(added: [FakePlaid.Charge("posted-1", 40m, category: "FOOD_AND_DRINK_COFFEE")], removed: ["pending-1"]);
        await SyncAsync(s);

        var posted = (await FromBankAsync(s))!;
        Assert.Equal((pending.Id, false), (posted.Id, posted.IsPending));
    }

    [Fact]
    public async Task R47_a_pending_charge_merges_with_your_own_entry()
    {
        var s = await MatchedAsync();
        await using var _ = s.App;
        var mine = LedgerApi.NewTransaction(s.AccountId, -40m, (await s.Browser.CategoryAsync("Gifts")).Id, new DateOnly(2027, 1, 5));
        await s.Browser.CreateTransactionAsync(mine);

        s.Plaid.Next(added: [FakePlaid.Charge("pending-1", 40m, pending: true)]);
        await SyncAsync(s);

        Assert.Equal((mine.Id, true), ((await FromBankAsync(s))!.Id, (await FromBankAsync(s))!.IsPending));
        Assert.Equal(40m, await SpentInJanuaryAsync(s));
    }

    [Fact]
    public async Task R47_a_pending_card_payment_is_not_spending()
    {
        var s = await MatchedAsync(FakePlaid.Charge("move", 50m, pending: true, text: "ONLINE MOVE", category: "LOAN_PAYMENTS_CREDIT_CARD_PAYMENT"));
        await using var _ = s.App;

        Assert.True((await FromBankAsync(s))!.IsPending);
        Assert.Equal(0m, await SpentInJanuaryAsync(s));
    }

    [Fact]
    public async Task R47_balances_leave_pending_charges_out()
    {
        var today = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);
        var plaid = new FakePlaid { Account = Checking(100m) };
        plaid.Next([FakePlaid.Charge("coffee", 6.50m, date: $"{today.AddDays(-3):yyyy-MM-dd}"), FakePlaid.Charge("dinner", 40m, date: $"{today:yyyy-MM-dd}", pending: true)]);
        var (app, browser, _) = await StartAsync(plaid);
        await using var __ = app;
        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();

        Assert.Equal((100m, 100m), ((await BalancesAsync(browser, today)).Balance, (await BalancesAsync(browser, today.AddDays(-1))).Balance));
    }

    [Fact]
    public async Task R47_matching_the_bank_account_again_brings_its_pending_charge_back_once()
    {
        var s = await MatchedAsync(FakePlaid.Charge("pending-1", 40m, pending: true, category: "FOOD_AND_DRINK_COFFEE"));
        await using var _ = s.App;

        (await s.Browser.SendAsync(HttpMethod.Put, $"/api/bank-connections/accounts/{s.BankAccountId}", new MatchBankAccountRequest(s.AccountId))).EnsureSuccessStatusCode();

        Assert.True((await FromBankAsync(s))!.IsPending);
        Assert.Equal(40m, await SpentInJanuaryAsync(s));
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

        Assert.Equal([-7.26m, -6.50m], (await ItemsAsync(s)).Select(i => i.Amount).Order());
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
    public async Task R48_a_charge_the_bank_removes_goes_by_itself_even_once_reviewed()
    {
        var s = await MatchedAsync(FakePlaid.Charge("coffee-1", 6.50m), FakePlaid.Charge("coffee-2", 7m, category: "FOOD_AND_DRINK_COFFEE"), FakePlaid.Charge("move", 50m, text: "ONLINE MOVE", category: "TRANSFER_OUT_OTHER_TRANSFER_OUT"));
        await using var _ = s.App;
        var savings = await s.Browser.CreateAccountAsync();
        var items = await ItemsAsync(s);
        await ConfirmAsync(s.Browser, items.Single(i => i.Amount == -6.50m), (await s.Browser.CategoryAsync("Misc")).Id);
        var move = items.Single(i => i.Amount == -50m);
        (await s.Browser.PostAsJsonAsync("/api/inbox/confirm", new ConfirmRequest([new(move.TransactionId, move.PayeeName, null, savings.Id)]))).EnsureSuccessStatusCode();
        Assert.Equal(3, (await s.Browser.TransactionsAsync(s.AccountId)).Count(t => t.BankName != null));

        s.Plaid.Next(removed: ["coffee-1", "coffee-2", "move"]);
        await SyncAsync(s);

        Assert.Null((await ListAsync(s.Browser)).Connections.Single().Problem);
        Assert.DoesNotContain(await s.Browser.TransactionsAsync(s.AccountId), t => t.BankName != null);
        // The side made for the transfer goes with it
        Assert.DoesNotContain(await s.Browser.TransactionsAsync(savings.Id), t => t.Amount == 50m);
        Assert.Empty(await ItemsAsync(s));
        Assert.Empty((await BankInboxAsync(s)).Notices);
    }

    [Fact]
    public async Task R48_a_split_whose_amount_the_bank_changes_waits_for_you()
    {
        var s = await MatchedAsync(FakePlaid.Charge("coffee-1", 6.50m, category: "FOOD_AND_DRINK_COFFEE"));
        await using var _ = s.App;
        var charge = (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.BankName != null);
        var misc = (await s.Browser.CategoryAsync("Misc")).Id;
        await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{charge.Id}", charge.ToUpdate() with { Lines = [new(misc, -5m), new(misc, -1.50m)] });

        s.Plaid.Next(modified: [FakePlaid.Charge("coffee-1", 8m)]);
        await SyncAsync(s);

        Assert.Equal(-8m, Assert.Single((await BankInboxAsync(s)).Notices).NewAmount);
        await s.Browser.SendOkAsync<BankRemovalResponse>(HttpMethod.Post, $"/api/bank-connections/notices/{charge.Id}/delete");
        Assert.Empty((await BankInboxAsync(s)).Notices);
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
}

/// <summary>Disconnecting, dropping and repairing a bank</summary>
public class BankConnectionDisconnectTests(ApiFixture fixture) : BankConnectionTestBase(fixture)
{
    [Fact]
    public async Task R53_disconnecting_ends_the_access_at_Plaid_and_keeps_what_was_synced()
    {
        var plaid = new FakePlaid { Account = Checking(100m) };
        plaid.Next([FakePlaid.Charge("confirmed", 6.50m), FakePlaid.Charge("waiting", 8m), FakePlaid.Charge("pending", 3m, pending: true, category: "FOOD_AND_DRINK_COFFEE")]);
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
        var balance = (await browser.TransactionsAsync(account)).Where(t => !t.IsPending).Sum(t => t.Amount);

        (await DisconnectAsync(browser)).EnsureSuccessStatusCode();

        var (path, body) = plaid.Calls[^1];
        Assert.EndsWith("/item/remove", path);
        using var sent = JsonDocument.Parse(body);
        Assert.Equal(Token, sent.RootElement.GetProperty("access_token").GetString());
        Assert.Empty((await ListAsync(browser)).Connections);
        Assert.Equal(balance, await BalanceAsync(browser, account));
        Assert.Equal(-8m, Assert.Single(await Waiting()).Amount);
        await using (var db = Fixture.CreateDb(database))
            Assert.Equal("", (await db.Set<FinanceTracker.Api.Modules.Ingestion.Domain.BankConnection>().IgnoreQueryFilters().SingleAsync()).ProtectedAccessToken);

        // Connecting the same bank again finds the same account and adds nothing twice
        (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-2", "Chase"))).EnsureSuccessStatusCode();
        var again = (await ListAsync(browser)).Connections.Single();
        Assert.Null(again.Problem);
        Assert.Equal(account, again.Accounts.Single().AccountId);
        Assert.Equal(balance, await BalanceAsync(browser, account));
        // The payee confirmed above is known, so its other charge is filed by this sync
        Assert.Empty(await Waiting());
    }

    // Plaid never gives a connection back, and its test banks are free
    [Theory]
    [InlineData("production", 9, 8)]
    [InlineData("sandbox", 10, 10)]
    public async Task Connections_left_count_every_real_bank_ever_connected(string environment, int afterOne, int afterTwo)
    {
        var (app, browser, _) = await StartAsync(new FakePlaid(), environment: environment);
        await using var __ = app;
        async Task ConnectAsync() =>
            (await browser.PostAsJsonAsync("/api/bank-connections", new ConnectBankRequest("public-1", "Chase"))).EnsureSuccessStatusCode();
        Assert.Equal(10, (await ListAsync(browser)).ConnectionsLeft);

        await ConnectAsync();
        Assert.Equal(afterOne, (await ListAsync(browser)).ConnectionsLeft);
        (await DisconnectAsync(browser)).EnsureSuccessStatusCode();
        Assert.Equal(afterOne, (await ListAsync(browser)).ConnectionsLeft);

        await ConnectAsync();
        Assert.Equal(afterTwo, (await ListAsync(browser)).ConnectionsLeft);
        Assert.Equal(environment == "production", (await ListAsync(browser)).Connections.Single().Live);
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
