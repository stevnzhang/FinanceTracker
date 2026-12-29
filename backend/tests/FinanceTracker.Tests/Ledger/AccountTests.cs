using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Tests.Platform;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Ledger;

public class AccountTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Created_account_is_returned_and_listed()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var request = LedgerApi.NewAccount() with { Type = AccountType.CreditCard, Class = AccountClass.Liability };

        var created = await api.CreateAccountAsync(request);

        Assert.Equal(request.Name, created.Name);
        Assert.Equal(AccountClass.Liability, created.Class);
        Assert.Equal("USD", created.Currency);
        var listed = await api.GetFromJsonAsync<List<AccountResponse>>("/api/accounts", LedgerApi.Json);
        Assert.Contains(listed!, a => a.Id == created.Id);
    }

    [Fact]
    public async Task R19_Creating_again_with_the_same_id_returns_the_same_account()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var request = LedgerApi.NewAccount();

        await api.CreateAccountAsync(request);
        var retried = await api.SendAsync(HttpMethod.Post, "/api/accounts", request);

        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        await using var db = fixture.CreateDb();
        Assert.Equal(1, await db.Set<Account>().CountAsync(a => a.Id == request.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Name_is_required(string name)
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        await api.SendRefusedAsync(HttpMethod.Post, "/api/accounts", LedgerApi.NewAccount(name), "name");
    }

    [Fact]
    public async Task Names_are_unique_ignoring_case()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var first = await api.CreateAccountAsync();

        await api.SendRefusedAsync(HttpMethod.Post, "/api/accounts", LedgerApi.NewAccount(first.Name.ToUpperInvariant()), "name");
    }

    [Fact]
    public async Task Accounts_can_share_a_name_when_their_last_4_digits_differ()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var alone = await api.CreateAccountAsync(LedgerApi.NewAccount() with { LastFour = "1234" });
        Assert.Equal(alone.Name, alone.Label);

        var second = await api.CreateAccountAsync(LedgerApi.NewAccount(alone.Name.ToUpperInvariant()) with { LastFour = "5678" });
        var noDigits = await api.CreateAccountAsync(LedgerApi.NewAccount(alone.Name));

        Assert.Equal($"{second.Name} ••5678", second.Label);
        Assert.Equal(alone.Name, noDigits.Label);
        var listed = await ListAsync(api);
        Assert.Equal($"{alone.Name} ••1234", listed.Single(a => a.Id == alone.Id).Label);
        await api.SendRefusedAsync(HttpMethod.Post, "/api/accounts", LedgerApi.NewAccount(alone.Name) with { LastFour = "5678" }, "name");
        await api.SendRefusedAsync(HttpMethod.Post, "/api/accounts", LedgerApi.NewAccount(alone.Name), "name");
        await api.SendRefusedAsync(HttpMethod.Put, $"/api/accounts/{second.Id}", second.ToUpdate() with { LastFour = "1234" }, "name");
    }

    [Fact]
    public async Task Accounts_keep_the_order_you_give_them_and_new_ones_go_last()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var first = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Zebra")));
        var last = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Apple")));
        var ids = (await ListAsync(api)).Select(a => a.Id).ToList();
        Assert.Equal([first.Id, last.Id], ids[^2..]);

        List<Guid> moved = [last.Id, .. ids[..^1]];
        (await api.SendAsync(HttpMethod.Put, "/api/accounts/order", new ReorderAccountsRequest(moved))).EnsureSuccessStatusCode();

        Assert.Equal(moved, (await ListAsync(api)).Select(a => a.Id));
        await api.SendRefusedAsync(HttpMethod.Put, "/api/accounts/order", new ReorderAccountsRequest(moved[1..]), "ids");
        await api.SendRefusedAsync(HttpMethod.Put, "/api/accounts/order", new ReorderAccountsRequest([.. moved[1..], moved[1]]), "ids");
    }

    private static async Task<List<AccountResponse>> ListAsync(HttpClient api) =>
        (await api.GetFromJsonAsync<List<AccountResponse>>("/api/accounts", LedgerApi.Json))!;

    [Fact]
    public async Task R18_Only_USD_accounts_for_now()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        await api.SendRefusedAsync(HttpMethod.Post, "/api/accounts", LedgerApi.NewAccount() with { Currency = "EUR" }, "currency");
    }

    [Fact]
    public async Task R34_An_account_not_tracked_by_transactions_can_count_as_saving()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Savings"), countsAsSaving: true, TrackedBy.Balance));

        Assert.True(savings.CountsAsSaving);
        Assert.Equal(TrackedBy.Balance, savings.TrackedBy);
    }

    [Fact]
    public async Task Update_changes_the_details()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var newName = LedgerApi.Unique("Everyday");

        var updated = await api.SendOkAsync<AccountResponse>(HttpMethod.Put, $"/api/accounts/{account.Id}",
            account.ToUpdate() with { Name = newName, Institution = null, ManualOnly = true });

        Assert.Equal(newName, updated.Name);
        Assert.Null(updated.Institution);
        Assert.True(updated.ManualOnly);
    }

    [Fact]
    public async Task R20_An_account_tracked_by_transactions_starts_with_its_opening_balance()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var opening = (await api.CategoriesAsync()).Single(c => c.Role == CategoryRole.OpeningBalance);

        var visa = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Visa"), openingBalance: -150.00m) with
        {
            Type = AccountType.CreditCard, Class = AccountClass.Liability,
        });

        Assert.Equal((-150.00m, LedgerApi.OpeningDate), (visa.OpeningBalance!.Value, visa.OpeningDate!.Value));
        var transaction = Assert.Single(await api.TransactionsAsync(visa.Id));
        Assert.Equal((-150.00m, LedgerApi.OpeningDate), (transaction.Amount, transaction.Date));
        Assert.Equal(opening.Id, Assert.Single(transaction.Lines).CategoryId);
    }

    [Fact]
    public async Task R20_Only_accounts_tracked_by_transactions_have_an_opening_balance()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        await api.SendRefusedAsync(HttpMethod.Post, "/api/accounts", LedgerApi.NewAccount() with { OpeningBalance = null }, "openingBalance");
        await api.SendRefusedAsync(HttpMethod.Post, "/api/accounts", LedgerApi.NewAccount() with { OpeningDate = null }, "openingDate");
        await api.SendRefusedAsync(HttpMethod.Post, "/api/accounts",
            LedgerApi.NewAccount(trackedBy: TrackedBy.Balance) with { OpeningBalance = 10.00m }, "openingBalance");
    }

    [Fact]
    public async Task R20_Changing_the_opening_balance_changes_its_transaction()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync(LedgerApi.NewAccount(openingBalance: 2000.00m));

        var updated = await api.SendOkAsync<AccountResponse>(HttpMethod.Put, $"/api/accounts/{account.Id}",
            account.ToUpdate() with { OpeningBalance = 2100.00m, OpeningDate = new DateOnly(2026, 12, 30) });

        Assert.Equal((2100.00m, new DateOnly(2026, 12, 30)), (updated.OpeningBalance!.Value, updated.OpeningDate!.Value));
        var transaction = Assert.Single(await api.TransactionsAsync(account.Id));
        Assert.Equal((2100.00m, 2100.00m), (transaction.Amount, Assert.Single(transaction.Lines).Amount));
    }

    [Fact]
    public async Task An_account_with_transactions_must_stay_tracked_by_them()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (used, unused) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(used.Id, -5.00m));
        UpdateAccountRequest ToBalance(AccountResponse a) => a.ToUpdate() with { TrackedBy = TrackedBy.Balance, OpeningBalance = null, OpeningDate = null };

        await api.SendRefusedAsync(HttpMethod.Put, $"/api/accounts/{used.Id}", ToBalance(used), "trackedBy");
        var switched = await api.SendOkAsync<AccountResponse>(HttpMethod.Put, $"/api/accounts/{unused.Id}", ToBalance(unused));

        Assert.Null(switched.OpeningBalance);
        Assert.Empty(await api.TransactionsAsync(unused.Id));
    }

    [Fact]
    public async Task R26_An_account_can_be_archived_only_when_its_balance_is_zero()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync(LedgerApi.NewAccount(openingBalance: 100.00m));

        await api.SendRefusedAsync(HttpMethod.Post, $"/api/accounts/{account.Id}/archive", new { }, "id");
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -100.00m));
        var archived = await api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{account.Id}/archive");

        Assert.True(archived.Archived);
        Assert.DoesNotContain((await api.GetFromJsonAsync<List<AccountResponse>>("/api/accounts", LedgerApi.Json))!, a => a.Id == account.Id);
        await api.SendRefusedAsync(HttpMethod.Post, "/api/transactions", LedgerApi.NewTransaction(account.Id, -1.00m), "accountId");
        var restored = await api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{account.Id}/restore");
        Assert.False(restored.Archived);
    }

    [Theory]
    [InlineData("0042", "0042")]
    [InlineData(" ", null)]
    [InlineData(null, null)]
    public async Task Last_four_digits_are_optional(string? typed, string? saved)
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        var created = await api.CreateAccountAsync(LedgerApi.NewAccount() with { LastFour = typed });

        Assert.Equal(saved, created.LastFour);
        var updated = await api.SendOkAsync<AccountResponse>(HttpMethod.Put, $"/api/accounts/{created.Id}", created.ToUpdate() with { LastFour = "9876" });
        Assert.Equal("9876", updated.LastFour);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345")]
    [InlineData("12a4")]
    [InlineData("١٢٣٤")]
    public async Task Last_four_digits_must_be_exactly_four_digits(string typed)
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        await api.SendRefusedAsync(HttpMethod.Post, "/api/accounts", LedgerApi.NewAccount() with { LastFour = typed }, "lastFour");
    }

    [Fact]
    public async Task An_account_with_only_its_opening_balance_can_be_deleted_and_its_name_reused()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync(LedgerApi.NewAccount(openingBalance: 100.00m));
        Assert.False(account.HasHistory);
        Assert.False((await api.GetFromJsonAsync<AccountResponse>($"/api/accounts/{account.Id}", LedgerApi.Json))!.HasHistory);

        var response = await api.SendAsync(HttpMethod.Delete, $"/api/accounts/{account.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(HttpMethod.Get, $"/api/accounts/{account.Id}")).StatusCode);
        await using var db = fixture.CreateDb();
        Assert.False(await db.Set<Transaction>().AnyAsync(t => t.AccountId == account.Id));
        await api.CreateAccountAsync(LedgerApi.NewAccount(account.Name));
    }

    [Fact]
    public async Task An_account_with_transactions_can_only_be_archived_not_deleted()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync();
        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Savings"), countsAsSaving: true, TrackedBy.Balance));

        await api.CreateTransferAsync(checking.Id, savings.Id, 5.00m);

        var listed = await api.GetFromJsonAsync<List<AccountResponse>>("/api/accounts", LedgerApi.Json);
        Assert.True(listed!.Single(a => a.Id == checking.Id).HasHistory);
        Assert.True(listed!.Single(a => a.Id == savings.Id).HasHistory);
        await api.SendRefusedAsync(HttpMethod.Delete, $"/api/accounts/{checking.Id}", new { }, "id");
        await api.SendRefusedAsync(HttpMethod.Delete, $"/api/accounts/{savings.Id}", new { }, "id");
    }

    [Fact]
    public async Task Unknown_account_is_not_found()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        var response = await api.SendAsync(HttpMethod.Put, $"/api/accounts/{Guid.NewGuid()}",
            new UpdateAccountRequest("Nope", AccountType.Checking, AccountClass.Asset, null, false, false, TrackedBy.Balance, null, null));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
