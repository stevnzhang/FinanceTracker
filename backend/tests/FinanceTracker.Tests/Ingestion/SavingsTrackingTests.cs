using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransfers;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using FinanceTracker.Tests.Reporting;

namespace FinanceTracker.Tests.Ingestion;

/// <summary>A savings account that was tracked by its balance starts being tracked by transactions; the database is shared, so each test has its own year</summary>
public class SavingsTrackingTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private const string Name = "bank.csv";

    private sealed record Arranged(HttpClient Api, AccountResponse Checking, AccountResponse Savings, string CheckingHeader, string SavingsHeader);

    private static string NewHeader() => ImportApi.Header(Guid.NewGuid().ToString("N")[..8]);

    private static string Token() => new(Enumerable.Range(0, 9).Select(_ => (char)('A' + Random.Shared.Next(26))).ToArray());

    private async Task<Arranged> ArrangeAsync()
    {
        var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync();
        var savings = await api.CreateAccountAsync(
            LedgerApi.NewAccount(LedgerApi.Unique("Savings"), countsAsSaving: true, TrackedBy.Balance) with { Type = AccountType.Savings });
        return new Arranged(api, checking, savings, NewHeader(), NewHeader());
    }

    private static Task<AccountResponse> TrackAsync(Arranged a, decimal balance, DateOnly date) =>
        a.Api.SendOkAsync<AccountResponse>(HttpMethod.Put, $"/api/accounts/{a.Savings.Id}",
            a.Savings.ToUpdate() with { TrackedBy = TrackedBy.Transactions, OpeningBalance = balance, OpeningDate = date });

    private static Task ImportAsync(HttpClient api, Guid accountId, string header, params string[] rows) =>
        api.ImportAsync([(Name, ImportApi.File(header, rows))], [ImportApi.Choose(Name, accountId)]);

    private static async Task<List<InboxItem>> WaitingAsync(HttpClient api, Guid accountId)
    {
        var inbox = (await api.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;
        return inbox.NeedsYou.Concat(inbox.LooksRight).Where(i => i.AccountId == accountId).ToList();
    }

    private static async Task<ConfirmResponse> ConfirmTransferAsync(HttpClient api, Guid accountId, Guid otherId)
    {
        var item = Assert.Single(await WaitingAsync(api, accountId));
        return await api.SendOkAsync<ConfirmResponse>(HttpMethod.Post, "/api/inbox/confirm",
            new ConfirmRequest([new ConfirmItem(item.TransactionId, LedgerApi.Unique("Move"), null, otherId)]));
    }

    private static async Task UndoConfirmAsync(HttpClient api, ConfirmResponse r) =>
        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, "/api/inbox/confirm/undo",
            new UndoConfirmRequest(r.TransactionIds, r.CreatedPayeeIds, r.UsualChanges, r.BankNameChanges, r.Transfers))).StatusCode);

    private static async Task UndoImportAsync(HttpClient api, Guid accountId) =>
        Assert.Equal(HttpStatusCode.NoContent,
            (await api.SendAsync(HttpMethod.Post, $"/api/imports/{Assert.Single(await api.BatchesAsync(accountId)).Id}/undo")).StatusCode);

    private static async Task<List<TransactionResponse>> ListAsync(HttpClient api, Guid accountId, int year) =>
        (await api.TransactionsAsync(accountId)).Where(t => t.Date.Year == year && t.TransferAccountId is not null).ToList();

    private static async Task<decimal> BalanceAsync(HttpClient api, Guid accountId, DateOnly asOf) =>
        (await api.TransactionsAsync(accountId)).Where(t => t.Date <= asOf).Sum(t => t.Amount);

    [Fact]
    public async Task R44_Starting_to_track_adds_the_side_of_every_confirmed_transfer_and_changes_no_total()
    {
        var a = await ArrangeAsync();
        var (from, to) = (new DateOnly(2061, 1, 1), new DateOnly(2061, 12, 31));
        var older = await a.Api.CreateTransferAsync(a.Checking.Id, a.Savings.Id, 500, new DateOnly(2061, 3, 5));
        var sameDay = await a.Api.CreateTransferAsync(a.Savings.Id, a.Checking.Id, 40, new DateOnly(2061, 4, 1));
        var later = await a.Api.CreateTransferAsync(a.Checking.Id, a.Savings.Id, 25, new DateOnly(2061, 4, 9));
        var deleted = await a.Api.CreateTransferAsync(a.Checking.Id, a.Savings.Id, 9, new DateOnly(2061, 4, 2));
        Assert.Equal(HttpStatusCode.NoContent, (await a.Api.SendAsync(HttpMethod.Delete, $"/api/transfers/{deleted.Id}")).StatusCode);
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"3/20/2061,{Token()} TO SAV,-70.00,a");
        var before = await a.Api.SummaryAsync(from, to);

        var savings = await TrackAsync(a, 1000, new DateOnly(2061, 4, 1));

        var sides = await ListAsync(a.Api, a.Savings.Id, 2061);
        Assert.Equal(
            [(older.Id, new DateOnly(2061, 3, 5), 500m), (sameDay.Id, new DateOnly(2061, 4, 1), -40m), (later.Id, new DateOnly(2061, 4, 9), 25m)],
            sides.OrderBy(t => t.Date).Select(t => (t.TransferGroupId!.Value, t.Date, t.Amount)));
        Assert.All(sides, t => Assert.Equal(a.Checking.Id, t.TransferAccountId));
        // The start moved before the oldest transfer, keeping the balance entered for April 1
        Assert.Equal((new DateOnly(2061, 3, 4), 540m), (savings.OpeningDate!.Value, savings.OpeningBalance!.Value));
        Assert.Equal(1000m, await BalanceAsync(a.Api, a.Savings.Id, new DateOnly(2061, 4, 1)));
        var after = await a.Api.SummaryAsync(from, to);
        Assert.Equal((before.Income, before.Spending, before.Saved), (after.Income, after.Spending, after.Saved));
        // Each side sits right after its other side in the day
        var own = (await ListAsync(a.Api, a.Checking.Id, 2061)).Single(t => t.TransferGroupId == older.Id);
        Assert.Equal(own.DayOrder + 1, sides.Single(t => t.TransferGroupId == older.Id).DayOrder);
    }

    [Fact]
    public async Task R44_A_transfer_note_and_an_archived_other_side_come_along()
    {
        var a = await ArrangeAsync();
        await a.Api.SendOkAsync<TransferResponse>(HttpMethod.Post, "/api/transfers",
            new CreateTransferRequest(Guid.NewGuid(), a.Checking.Id, a.Savings.Id, new DateOnly(2062, 3, 5), 100, "Rainy day"));
        await a.Api.SendOkAsync<TransferResponse>(HttpMethod.Post, "/api/transfers",
            new CreateTransferRequest(Guid.NewGuid(), a.Savings.Id, a.Checking.Id, new DateOnly(2062, 3, 6), 100, null));
        await a.Api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{a.Checking.Id}/archive");

        await TrackAsync(a, 10, new DateOnly(2062, 4, 1));

        var sides = await ListAsync(a.Api, a.Savings.Id, 2062);
        Assert.Equal([(100m, "Rainy day"), (-100m, null)], sides.OrderBy(t => t.Date).Select(t => (t.Amount, t.Notes)));
    }

    [Fact]
    public async Task R44_Restoring_a_transfer_deleted_before_adds_its_missing_side()
    {
        var a = await ArrangeAsync();
        var transfer = await a.Api.CreateTransferAsync(a.Checking.Id, a.Savings.Id, 80, new DateOnly(2063, 3, 5));
        Assert.Equal(HttpStatusCode.NoContent, (await a.Api.SendAsync(HttpMethod.Delete, $"/api/transfers/{transfer.Id}")).StatusCode);
        await TrackAsync(a, 10, new DateOnly(2063, 1, 1));
        Assert.Empty(await ListAsync(a.Api, a.Savings.Id, 2063));

        var restored = await a.Api.SendOkAsync<TransferResponse>(HttpMethod.Post, $"/api/transfers/{transfer.Id}/restore");

        Assert.Equal(2, restored.Legs.Count);
        Assert.Equal((80m, transfer.Id), (await ListAsync(a.Api, a.Savings.Id, 2063)).Select(t => (t.Amount, t.TransferGroupId!.Value)).Single());
    }

    [Fact]
    public async Task R44_Undoing_an_earlier_confirm_removes_the_side_added_since()
    {
        var a = await ArrangeAsync();
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"3/5/2064,{Token()} TO SAV,-70.00,a");
        var receipt = await ConfirmTransferAsync(a.Api, a.Checking.Id, a.Savings.Id);
        await TrackAsync(a, 10, new DateOnly(2064, 1, 1));

        await UndoConfirmAsync(a.Api, receipt);

        Assert.Empty(await ListAsync(a.Api, a.Savings.Id, 2064));
        Assert.Single(await WaitingAsync(a.Api, a.Checking.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task R44_Undoing_the_confirm_or_the_checking_import_keeps_a_savings_record_that_merged_in(bool undoImport)
    {
        var a = await ArrangeAsync();
        var year = undoImport ? 2065 : 2066;
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"3/5/{year},{Token()} TO SAV,-70.00,a");
        var receipt = await ConfirmTransferAsync(a.Api, a.Checking.Id, a.Savings.Id);
        await TrackAsync(a, 10, new DateOnly(year, 1, 1));
        await ImportAsync(a.Api, a.Savings.Id, a.SavingsHeader, $"3/7/{year},{Token()} FROM CHK,70.00,b");
        Assert.Empty(await WaitingAsync(a.Api, a.Savings.Id));

        if (undoImport)
            await UndoImportAsync(a.Api, a.Checking.Id);
        else
            await UndoConfirmAsync(a.Api, receipt);

        var waiting = Assert.Single(await WaitingAsync(a.Api, a.Savings.Id));
        Assert.Equal((new DateOnly(year, 3, 7), 70m), (waiting.Date, waiting.Amount));
        Assert.Empty(await ListAsync(a.Api, a.Savings.Id, year));
        Assert.Empty(await ListAsync(a.Api, a.Checking.Id, year));
    }

    [Fact]
    public async Task R44_Undoing_the_checking_import_removes_the_side_added_since()
    {
        var a = await ArrangeAsync();
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"3/5/2067,{Token()} TO SAV,-70.00,a");
        await ConfirmTransferAsync(a.Api, a.Checking.Id, a.Savings.Id);
        await TrackAsync(a, 10, new DateOnly(2067, 1, 1));

        await UndoImportAsync(a.Api, a.Checking.Id);

        Assert.Empty(await ListAsync(a.Api, a.Savings.Id, 2067));
    }

    [Fact]
    public async Task R44_A_savings_import_merges_into_the_added_sides_and_only_the_rest_waits()
    {
        var a = await ArrangeAsync();
        await a.Api.CreateTransferAsync(a.Checking.Id, a.Savings.Id, 500, new DateOnly(2068, 3, 5));
        await TrackAsync(a, 1000, new DateOnly(2068, 1, 1));
        var interest = $"{Token()} INTEREST";

        await ImportAsync(a.Api, a.Savings.Id, a.SavingsHeader, $"3/8/2068,{Token()} FROM CHK,500.00,a", $"3/31/2068,{interest},1.25,b");

        Assert.Equal(interest, Assert.Single(await WaitingAsync(a.Api, a.Savings.Id)).Description);
        Assert.Equal((new DateOnly(2068, 3, 5), 500m), (await ListAsync(a.Api, a.Savings.Id, 2068)).Select(t => (t.Date, t.Amount)).Single());
    }

    [Fact]
    public async Task R44_A_savings_row_confirmed_first_links_to_the_waiting_checking_row()
    {
        var a = await ArrangeAsync();
        await TrackAsync(a, 1000, new DateOnly(2069, 1, 1));
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"3/5/2069,{Token()} TO SAV,-70.00,a");
        await ImportAsync(a.Api, a.Savings.Id, a.SavingsHeader, $"3/6/2069,{Token()} FROM CHK,70.00,b");

        var receipt = await ConfirmTransferAsync(a.Api, a.Savings.Id, a.Checking.Id);

        Assert.False(Assert.Single(receipt.Transfers).Created);
        Assert.Empty(await WaitingAsync(a.Api, a.Checking.Id));
        Assert.Single(await ListAsync(a.Api, a.Checking.Id, 2069));
        Assert.Single(await ListAsync(a.Api, a.Savings.Id, 2069));
    }

    [Fact]
    public async Task R44_History_imported_after_the_starting_date_adds_to_the_entered_balance()
    {
        var a = await ArrangeAsync();
        await a.Api.CreateTransferAsync(a.Checking.Id, a.Savings.Id, 500, new DateOnly(2070, 3, 5));
        await TrackAsync(a, 1000, new DateOnly(2070, 2, 28));
        await ImportAsync(a.Api, a.Savings.Id, a.SavingsHeader, $"3/5/2070,{Token()} FROM CHK,500.00,a", $"3/31/2070,{Token()} INTEREST,1.25,b");
        var interest = Assert.Single(await WaitingAsync(a.Api, a.Savings.Id));
        var income = await a.Api.CreateCategoryAsync(LedgerApi.NewCategory(kind: CategoryKind.Income));
        await a.Api.SendOkAsync<ConfirmResponse>(HttpMethod.Post, "/api/inbox/confirm",
            new ConfirmRequest([new ConfirmItem(interest.TransactionId, LedgerApi.Unique("Bank"), income.Id, null)]));

        Assert.Equal(1000m, await BalanceAsync(a.Api, a.Savings.Id, new DateOnly(2070, 2, 28)));
        Assert.Equal(1501.25m, await BalanceAsync(a.Api, a.Savings.Id, new DateOnly(2070, 12, 31)));
    }
}
