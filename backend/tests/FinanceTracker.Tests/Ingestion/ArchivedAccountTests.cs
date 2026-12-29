using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Ingestion;

/// <summary>An archived account keeps its zero balance whatever is undone</summary>
public class ArchivedAccountTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private const string Name = "bank.csv";
    private static readonly DateOnly Day = new(2061, 3, 5);

    private static async Task ImportAsync(HttpClient api, Guid accountId, params string[] rows) =>
        await api.ImportAsync([(Name, ImportApi.File(ImportApi.Header(Guid.NewGuid().ToString("N")[..8]), rows))], [ImportApi.Choose(Name, accountId)]);

    private static async Task<List<Guid>> WaitingAsync(HttpClient api, Guid accountId)
    {
        var inbox = (await api.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;
        return inbox.NeedsYou.Concat(inbox.LooksRight).Where(i => i.AccountId == accountId).Select(i => i.TransactionId).ToList();
    }

    private static Task<ConfirmResponse> ConfirmAsync(HttpClient api, ConfirmItem item) =>
        api.SendOkAsync<ConfirmResponse>(HttpMethod.Post, "/api/inbox/confirm", new ConfirmRequest([item]));

    private static Task<AccountResponse> ArchiveAsync(HttpClient api, Guid id) =>
        api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{id}/archive");

    private static async Task<decimal> BalanceAsync(HttpClient api, Guid id) => (await api.TransactionsAsync(id)).Sum(t => t.Amount);

    private static async Task RefusedAsync(HttpClient api, string url, object? body = null)
    {
        var response = await api.SendAsync(HttpMethod.Post, url, body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("archived", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task R26_Archiving_removes_the_imports_still_waiting_and_restoring_brings_them_back()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        await ImportAsync(api, account.Id, "3/5/2061,ARCHIVEDONE,-40.00,a", "3/5/2061,ARCHIVEDTWO,-7.00,b");
        var waiting = await WaitingAsync(api, account.Id);
        Assert.Equal(2, waiting.Count);

        await ArchiveAsync(api, account.Id);

        Assert.Empty(await WaitingAsync(api, account.Id));
        Assert.Equal(HttpStatusCode.BadRequest, (await api.SendAsync(HttpMethod.Post, "/api/inbox/confirm",
            new ConfirmRequest([new(waiting[0], LedgerApi.Unique("Shop"), LedgerApi.MiscCategoryId)]))).StatusCode);

        await api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{account.Id}/restore");
        Assert.Equal(waiting.Order(), (await WaitingAsync(api, account.Id)).Order());
    }

    [Fact]
    public async Task R26_An_import_left_waiting_in_an_account_archived_before_cant_be_confirmed()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        await ImportAsync(api, account.Id, "3/5/2061,ARCHIVEDFIVE,-40.00,a");
        var waiting = (await WaitingAsync(api, account.Id)).Single();
        await using (var db = fixture.CreateDb())
            await db.Database.ExecuteSqlAsync($"""UPDATE "Accounts" SET "ArchivedAt" = now() WHERE "Id" = {account.Id}""");

        await RefusedAsync(api, "/api/inbox/confirm", new ConfirmRequest([new(waiting, LedgerApi.Unique("Shop"), LedgerApi.MiscCategoryId)]));
    }

    [Fact]
    public async Task R26_Undoing_an_import_or_a_confirm_is_refused_while_the_account_is_archived()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        await ImportAsync(api, account.Id, "3/5/2061,ARCHIVEDTHREE,-40.00,a");
        var confirmed = await ConfirmAsync(api, new((await WaitingAsync(api, account.Id)).Single(), LedgerApi.Unique("Shop"), LedgerApi.MiscCategoryId));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, 40.00m, date: Day.AddDays(30)));
        await ArchiveAsync(api, account.Id);
        var batch = (await api.BatchesAsync(account.Id)).Single();

        await RefusedAsync(api, $"/api/imports/{batch.Id}/undo");
        await RefusedAsync(api, "/api/inbox/confirm/undo", confirmed);

        Assert.Equal(0m, await BalanceAsync(api, account.Id));
        Assert.Single(await api.BatchesAsync(account.Id));
    }

    [Fact]
    public async Task R26_Undoing_an_import_is_refused_while_its_transfers_other_account_is_archived()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, savings) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        await ImportAsync(api, checking.Id, "3/5/2061,ARCHIVEDFOUR,-60.00,a");
        await ConfirmAsync(api, new((await WaitingAsync(api, checking.Id)).Single(), "Savings", null, savings.Id));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(savings.Id, -60.00m, date: Day.AddDays(30)));
        await ArchiveAsync(api, savings.Id);
        var batch = (await api.BatchesAsync(checking.Id)).Single();

        await RefusedAsync(api, $"/api/imports/{batch.Id}/undo");

        Assert.Equal(0m, await BalanceAsync(api, savings.Id));
        Assert.Equal(-60.00m, await BalanceAsync(api, checking.Id));
    }

    [Fact]
    public async Task An_amount_too_large_to_store_is_refused_with_a_reason()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();

        var response = await api.PostFilesAsync("/api/imports",
            [(Name, ImportApi.File(ImportApi.Header(Guid.NewGuid().ToString("N")[..8]), "3/5/2061,ACCOUNT NUMBER,-1234567890123,a"))],
            [ImportApi.Choose(Name, account.Id)]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("too large", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task R22_A_bank_record_never_merges_into_a_balance_adjustment()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync(LedgerApi.NewAccount(openingBalance: 100.00m) with { OpeningDate = new DateOnly(2020, 1, 1) });
        await api.SendOkAsync<AdjustmentResponse>(HttpMethod.Post, $"/api/accounts/{account.Id}/adjust", new AdjustBalanceRequest(Guid.NewGuid(), 87.60m));
        var today = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);

        await ImportAsync(api, account.Id, FormattableString.Invariant($"{today:M/d/yyyy},ADJUSTCOFFEE,-12.40,a"));

        Assert.Single(await WaitingAsync(api, account.Id));
    }
}
