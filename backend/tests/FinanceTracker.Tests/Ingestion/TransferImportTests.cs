using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ingestion.Features.ImportFiles;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransfers;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using FinanceTracker.Tests.Reporting;

namespace FinanceTracker.Tests.Ingestion;

/// <summary>The steps every imported transfer test starts with; the tests are in three classes so they run in parallel</summary>
public abstract class TransferImportTestBase(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    protected ApiFixture Fixture { get; } = fixture;

    protected const string Name = "bank.csv";

    protected static string Token() => new(Enumerable.Range(0, 9).Select(_ => (char)('A' + Random.Shared.Next(26))).ToArray());

    protected static string NewHeader() => ImportApi.Header(Guid.NewGuid().ToString("N")[..8]);

    protected sealed record Arranged(HttpClient Api, AccountResponse Checking, AccountResponse Visa, AccountResponse Savings, string CheckingHeader, string VisaHeader);

    protected async Task<Arranged> ArrangeAsync()
    {
        var api = await Fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync();
        var visa = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Visa")) with { Type = AccountType.CreditCard, Class = AccountClass.Liability });
        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Savings"), countsAsSaving: true, TrackedBy.Balance));
        return new Arranged(api, checking, visa, savings, NewHeader(), NewHeader());
    }

    protected static Task<ImportResponse> ImportAsync(HttpClient api, Guid accountId, string header, params string[] rows) =>
        api.ImportAsync([(Name, ImportApi.File(header, rows))], [ImportApi.Choose(Name, accountId)]);

    protected static async Task<InboxResponse> InboxAsync(HttpClient api) =>
        (await api.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;

    protected static async Task<List<InboxItem>> WaitingAsync(HttpClient api, Guid accountId)
    {
        var inbox = await InboxAsync(api);
        return inbox.NeedsYou.Concat(inbox.LooksRight).Where(i => i.AccountId == accountId).ToList();
    }

    protected static async Task<InboxItem> OneWaitingAsync(HttpClient api, Guid accountId, string description) =>
        (await WaitingAsync(api, accountId)).Single(i => i.Description == description);

    protected static async Task<List<TransactionResponse>> ChangedAsync(HttpClient api, Guid accountId) =>
        (await api.TransactionsAsync(accountId)).Where(t => t.Date.Year == 2055).ToList();

    protected static Task<ConfirmResponse> ConfirmAsync(HttpClient api, params ConfirmItem[] items) =>
        api.SendOkAsync<ConfirmResponse>(HttpMethod.Post, "/api/inbox/confirm", new ConfirmRequest([.. items]));

    protected static async Task UndoConfirmAsync(HttpClient api, ConfirmResponse r) =>
        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, "/api/inbox/confirm/undo",
            new UndoConfirmRequest(r.TransactionIds, r.CreatedPayeeIds, r.UsualChanges, r.BankNameChanges, r.Transfers))).StatusCode);

    protected static async Task UndoImportAsync(HttpClient api, Guid batchId) =>
        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/imports/{batchId}/undo")).StatusCode);

    protected static async Task<BankRecordStatus?> StatusAsync(HttpClient api, Guid transactionId)
    {
        var response = await api.GetAsync($"/api/transactions/{transactionId}/bank-record");
        return response.StatusCode == HttpStatusCode.OK ? (await response.Content.ReadFromJsonAsync<BankRecordResponse>(LedgerApi.Json))!.Status : null;
    }

    protected static string NewPayee() => LedgerApi.Unique("Card Payment");

    protected static async Task<Guid> TransferCategoryIdAsync(HttpClient api) =>
        (await api.CategoriesAsync()).Single(c => c.Role == CategoryRole.Transfer).Id;

    protected static (Guid, Guid?, bool) ConfirmedTransferShape(Guid id, Guid? other, bool created) => (id, other, created);

    protected static (Guid, Guid?, bool) Shape(ConfirmedTransferDto t) => (t.TransactionId, t.OtherTransactionId, t.Created);

    protected static string SuggestionReasonOf(InboxItem item) => item.Reason.ToString();

    protected static async Task<List<InboxItem>> InboxLooksRightAsync(HttpClient api, Guid accountId) =>
        (await InboxAsync(api)).LooksRight.Where(i => i.AccountId == accountId).ToList();

    // A transfer whose two sides came from their banks on different days, each between two other entries on its day
    protected static async Task<(TransactionResponse Out, TransactionResponse In, string[] Before)> PairedOnTwoDaysAsync(Arranged a)
    {
        var (checkingDay, visaDay) = (new DateOnly(2055, 3, 10), new DateOnly(2055, 3, 12));
        await a.Api.CreateTransactionAsync(LedgerApi.NewTransaction(a.Checking.Id, -1.00m, date: checkingDay));
        await a.Api.CreateTransactionAsync(LedgerApi.NewTransaction(a.Checking.Id, -5.00m, date: checkingDay));
        await a.Api.CreateTransactionAsync(LedgerApi.NewTransaction(a.Visa.Id, -2.00m, date: visaDay));
        var text = Token();
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"3/10/2055,{text} PMT,-300.00,a");
        await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"3/12/2055,{text} THANKS,300.00,b");
        await ConfirmAsync(a.Api, new ConfirmItem((await OneWaitingAsync(a.Api, a.Checking.Id, $"{text} PMT")).TransactionId, NewPayee(), null, a.Visa.Id));
        await a.Api.CreateTransactionAsync(LedgerApi.NewTransaction(a.Checking.Id, -3.00m, date: checkingDay));
        await a.Api.CreateTransactionAsync(LedgerApi.NewTransaction(a.Visa.Id, -4.00m, date: visaDay));
        return ((await ChangedAsync(a.Api, a.Checking.Id)).Single(t => t.Amount == -300.00m),
            (await ChangedAsync(a.Api, a.Visa.Id)).Single(t => t.Amount == 300.00m), await PlacesAsync(a));
    }

    // Both accounts' entries in saved order, each with its date
    protected static async Task<string[]> PlacesAsync(Arranged a) =>
        [.. (await ChangedAsync(a.Api, a.Checking.Id)).Concat(await ChangedAsync(a.Api, a.Visa.Id)).Select(t => $"{t.Date:M/d} {t.Amount:0}")];

    protected static Task<MoveTransactionResponse> MoveAsync(HttpClient api, Guid id, MoveTransactionRequest to) =>
        api.SendOkAsync<MoveTransactionResponse>(HttpMethod.Post, $"/api/transactions/{id}/move", to);
}

/// <summary>Undoing a review as a transfer, or the file it came from</summary>
public class TransferImportUndoTests(ApiFixture fixture) : TransferImportTestBase(fixture)
{
    [Fact]
    public async Task R23_Undoing_a_confirmation_removes_a_created_side_and_puts_a_paired_import_back_in_the_inbox()
    {
        var a = await ArrangeAsync();
        var (created, paired, partner) = (Token(), Token(), Token());
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"9/1/2055,{created} VISA PMT,-40.00,a", $"9/10/2055,{paired} VISA PMT,-60.00,b");
        await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"9/11/2055,{partner} PAYMENT,60.00,c");
        var (first, second) = (await OneWaitingAsync(a.Api, a.Checking.Id, $"{created} VISA PMT"), await OneWaitingAsync(a.Api, a.Checking.Id, $"{paired} VISA PMT"));
        var waitingPartner = await OneWaitingAsync(a.Api, a.Visa.Id, $"{partner} PAYMENT");
        var payee = NewPayee();
        var receipt = await ConfirmAsync(a.Api, new ConfirmItem(first.TransactionId, payee, null, a.Visa.Id), new ConfirmItem(second.TransactionId, payee, null, a.Visa.Id));
        Assert.Equal([true, false], receipt.Transfers.Select(t => t.Created));

        await UndoConfirmAsync(a.Api, receipt);

        Assert.Empty(await ChangedAsync(a.Api, a.Checking.Id));
        Assert.Empty(await ChangedAsync(a.Api, a.Visa.Id));
        Assert.Equal(2, (await WaitingAsync(a.Api, a.Checking.Id)).Count);
        var back = Assert.Single(await WaitingAsync(a.Api, a.Visa.Id));
        Assert.Equal((waitingPartner.TransactionId, new DateOnly(2055, 9, 11), 60.00m), (back.TransactionId, back.Date, back.Amount));
        Assert.DoesNotContain(await a.Api.PayeesAsync(), p => p.Name == payee);
    }

    [Fact]
    public async Task R23_Undoing_a_confirmation_puts_a_created_side_that_took_a_bank_record_back_in_the_inbox()
    {
        var a = await ArrangeAsync();
        var (outgoing, incoming) = (Token(), Token());
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"6/13/2055,{outgoing} VISA PMT,-75.00,a");
        var item = await OneWaitingAsync(a.Api, a.Checking.Id, $"{outgoing} VISA PMT");
        var receipt = await ConfirmAsync(a.Api, new ConfirmItem(item.TransactionId, NewPayee(), null, a.Visa.Id));
        var created = Assert.Single(receipt.Transfers).OtherTransactionId!.Value;
        Assert.Equal(1, (await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"6/15/2055,{incoming} PAYMENT,75.00,b")).Merged);

        await UndoConfirmAsync(a.Api, receipt);

        var back = Assert.Single(await WaitingAsync(a.Api, a.Visa.Id));
        Assert.Equal((created, $"{incoming} PAYMENT", new DateOnly(2055, 6, 15), 75.00m), (back.TransactionId, back.Description, back.Date, back.Amount));
        Assert.Equal(1, (await a.Api.BatchesAsync(a.Visa.Id)).Single().Added);
        Assert.Empty(await ChangedAsync(a.Api, a.Visa.Id));
        Assert.Single(await WaitingAsync(a.Api, a.Checking.Id));
    }

    [Fact]
    public async Task R41_Undoing_an_import_confirmed_as_a_transfer_removes_its_created_side()
    {
        var a = await ArrangeAsync();
        var token = Token();
        var imported = await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"10/1/2055,{token} VISA PMT,-90.00,a");
        var item = await OneWaitingAsync(a.Api, a.Checking.Id, $"{token} VISA PMT");
        await ConfirmAsync(a.Api, new ConfirmItem(item.TransactionId, NewPayee(), null, a.Visa.Id));
        Assert.Single(await ChangedAsync(a.Api, a.Visa.Id));

        await UndoImportAsync(a.Api, imported.Batches.Single().Id);

        Assert.Empty(await ChangedAsync(a.Api, a.Visa.Id));
        Assert.Empty(await ChangedAsync(a.Api, a.Checking.Id));
        Assert.Empty(await WaitingAsync(a.Api, a.Checking.Id));

        Assert.Equal(HttpStatusCode.NoContent, (await a.Api.SendAsync(HttpMethod.Post, $"/api/imports/{imported.Batches.Single().Id}/restore")).StatusCode);

        var back = await OneWaitingAsync(a.Api, a.Checking.Id, $"{token} VISA PMT");
        Assert.Equal(item.TransactionId, back.TransactionId);
        Assert.Empty(await ChangedAsync(a.Api, a.Checking.Id));
        Assert.Empty(await ChangedAsync(a.Api, a.Visa.Id));
    }

    [Fact]
    public async Task R41_Redoing_it_brings_the_row_back_waiting()
    {
        var a = await ArrangeAsync();
        var token = Token();
        var imported = await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"10/2/2055,{token} ROBINHOOD DEBITS,-90.00,a");
        var item = await OneWaitingAsync(a.Api, a.Checking.Id, $"{token} ROBINHOOD DEBITS");
        await ConfirmAsync(a.Api, new ConfirmItem(item.TransactionId, NewPayee(), null, a.Savings.Id));
        var batch = imported.Batches.Single().Id;
        await UndoImportAsync(a.Api, batch);

        Assert.Equal(HttpStatusCode.NoContent, (await a.Api.SendAsync(HttpMethod.Post, $"/api/imports/{batch}/restore")).StatusCode);

        var back = await OneWaitingAsync(a.Api, a.Checking.Id, $"{token} ROBINHOOD DEBITS");
        Assert.Equal((item.TransactionId, -90.00m), (back.TransactionId, back.Amount));
        Assert.Empty(await ChangedAsync(a.Api, a.Checking.Id));
    }

    [Fact]
    public async Task R41_Undoing_an_import_confirmed_as_a_transfer_puts_a_paired_import_back_in_the_Inbox()
    {
        var a = await ArrangeAsync();
        var (outgoing, incoming) = (Token(), Token());
        var checkingBatch = await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"11/3/2055,{outgoing} VISA PMT,-55.00,a");
        await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"11/4/2055,{incoming} PAYMENT,55.00,b");
        var (item, partner) = (await OneWaitingAsync(a.Api, a.Checking.Id, $"{outgoing} VISA PMT"), await OneWaitingAsync(a.Api, a.Visa.Id, $"{incoming} PAYMENT"));
        await ConfirmAsync(a.Api, new ConfirmItem(item.TransactionId, NewPayee(), null, a.Visa.Id));
        Assert.Single(await ChangedAsync(a.Api, a.Visa.Id));

        await UndoImportAsync(a.Api, checkingBatch.Batches.Single().Id);

        Assert.Empty(await ChangedAsync(a.Api, a.Visa.Id));
        var back = Assert.Single(await WaitingAsync(a.Api, a.Visa.Id));
        Assert.Equal((partner.TransactionId, new DateOnly(2055, 11, 4), 55.00m), (back.TransactionId, back.Date, back.Amount));
    }

    [Fact]
    public async Task R41_Undoing_an_import_confirmed_as_a_transfer_puts_a_merged_bank_record_back_in_the_Inbox()
    {
        var a = await ArrangeAsync();
        var (outgoing, incoming) = (Token(), Token());
        var checkingBatch = await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"12/3/2055,{outgoing} VISA PMT,-35.00,a");
        var item = await OneWaitingAsync(a.Api, a.Checking.Id, $"{outgoing} VISA PMT");
        var receipt = await ConfirmAsync(a.Api, new ConfirmItem(item.TransactionId, NewPayee(), null, a.Visa.Id));
        var created = Assert.Single(receipt.Transfers).OtherTransactionId!.Value;
        Assert.Equal(1, (await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"12/6/2055,{incoming} PAYMENT,35.00,b")).Merged);
        Assert.Equal(0, (await a.Api.BatchesAsync(a.Visa.Id)).Single().Added);

        await UndoImportAsync(a.Api, checkingBatch.Batches.Single().Id);

        var back = Assert.Single(await WaitingAsync(a.Api, a.Visa.Id));
        Assert.Equal((created, $"{incoming} PAYMENT", new DateOnly(2055, 12, 6), 35.00m), (back.TransactionId, back.Description, back.Date, back.Amount));
        Assert.Equal(1, (await a.Api.BatchesAsync(a.Visa.Id)).Single().Added);
        Assert.Empty(await ChangedAsync(a.Api, a.Visa.Id));
        Assert.Empty(await ChangedAsync(a.Api, a.Checking.Id));
    }
}

/// <summary>The two sides of a transfer on their own days</summary>
public class TransferImportDayTests(ApiFixture fixture) : TransferImportTestBase(fixture)
{
    [Fact]
    public async Task R30_Dragging_a_transfer_side_within_its_day_leaves_a_side_on_another_day_alone()
    {
        var a = await ArrangeAsync();
        var (outgoing, _, before) = await PairedOnTwoDaysAsync(a);
        Assert.Equal(["3/10 -1", "3/10 -5", "3/10 -300", "3/10 -3", "3/12 -2", "3/12 300", "3/12 -4"], before);
        var first = (await ChangedAsync(a.Api, a.Checking.Id))[0];

        var moved = await MoveAsync(a.Api, outgoing.Id, new MoveTransactionRequest(first.Id, null));
        Assert.Equal(["3/10 -300", "3/10 -1", "3/10 -5", "3/10 -3", "3/12 -2", "3/12 300", "3/12 -4"], await PlacesAsync(a));

        await MoveAsync(a.Api, outgoing.Id, moved.Undo);
        Assert.Equal(before, await PlacesAsync(a));
    }

    [Fact]
    public async Task R30_Undoing_a_drag_to_another_day_puts_both_sides_back_on_their_own_days()
    {
        var a = await ArrangeAsync();
        var (outgoing, incoming, before) = await PairedOnTwoDaysAsync(a);

        foreach (var side in new[] { outgoing, incoming })
        {
            var moved = await MoveAsync(a.Api, side.Id, new MoveTransactionRequest(null, null, new DateOnly(2055, 3, 20)));
            Assert.Equal(["3/10 -1", "3/10 -5", "3/10 -3", "3/20 -300", "3/12 -2", "3/12 -4", "3/20 300"], await PlacesAsync(a));

            await MoveAsync(a.Api, side.Id, moved.Undo);
            Assert.Equal(before, await PlacesAsync(a));
        }
    }

    [Fact]
    public async Task R30_A_transfer_side_dropped_next_to_its_other_side_joins_it_on_that_day()
    {
        var a = await ArrangeAsync();
        var (outgoing, incoming, before) = await PairedOnTwoDaysAsync(a);

        var moved = await MoveAsync(a.Api, outgoing.Id, new MoveTransactionRequest(incoming.Id, null));
        Assert.Equal(["3/10 -1", "3/10 -5", "3/10 -3", "3/12 -300", "3/12 -2", "3/12 300", "3/12 -4"], await PlacesAsync(a));

        await MoveAsync(a.Api, outgoing.Id, moved.Undo);
        Assert.Equal(before, await PlacesAsync(a));
    }

    [Fact]
    public async Task R30_Editing_a_transfer_keeps_each_sides_date_unless_the_date_changes()
    {
        var a = await ArrangeAsync();
        var (outgoing, _, before) = await PairedOnTwoDaysAsync(a);
        var url = $"/api/transfers/{outgoing.TransferGroupId}";
        var edit = new UpdateTransferRequest(a.Checking.Id, a.Visa.Id, null, 300.00m, "December card");

        await a.Api.SendOkAsync<UpdateTransferResponse>(HttpMethod.Put, url, edit);
        Assert.Equal(before, await PlacesAsync(a));

        var moved = await a.Api.SendOkAsync<UpdateTransferResponse>(HttpMethod.Put, url, edit with { Date = new DateOnly(2055, 3, 20) });
        Assert.All(moved.Transfer.Legs, l => Assert.Equal(new DateOnly(2055, 3, 20), l.Date));

        var undone = await a.Api.SendOkAsync<UpdateTransferResponse>(HttpMethod.Put, url, moved.Undo);
        Assert.Equal([new DateOnly(2055, 3, 10), new DateOnly(2055, 3, 12)], undone.Transfer.Legs.Select(l => l.Date));
        Assert.All(undone.Transfer.Legs, l => Assert.Equal("December card", l.Notes));
    }

    [Fact]
    public async Task R30_Restoring_a_deleted_transfer_puts_each_side_back_in_its_own_day()
    {
        var a = await ArrangeAsync();
        var (outgoing, _, before) = await PairedOnTwoDaysAsync(a);
        var url = $"/api/transfers/{outgoing.TransferGroupId}";

        await a.Api.SendAsync(HttpMethod.Delete, url);
        await a.Api.SendOkAsync<TransferResponse>(HttpMethod.Post, $"{url}/restore");

        Assert.Equal(before, await PlacesAsync(a));
    }
}

/// <summary>Reviewing imports as transfers</summary>
public class TransferImportTests(ApiFixture fixture) : TransferImportTestBase(fixture)
{
    [Fact]
    public async Task R23_Confirming_as_a_transfer_to_an_account_tracked_by_transactions_creates_its_side_waiting_for_its_bank()
    {
        var a = await ArrangeAsync();
        var token = Token();
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"5/6/2055,{token} VISA PMT,-200.00,a");
        var item = await OneWaitingAsync(a.Api, a.Checking.Id, $"{token} VISA PMT");
        var transfer = await TransferCategoryIdAsync(a.Api);
        // Visa takes imports, so its own entry waits for its bank
        await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"5/20/2055,{Token()} COFFEE,-4.00,b");

        var receipt = await ConfirmAsync(a.Api, new ConfirmItem(item.TransactionId, NewPayee(), null, a.Visa.Id));

        var own = Assert.Single(await ChangedAsync(a.Api, a.Checking.Id));
        var created = Assert.Single(await ChangedAsync(a.Api, a.Visa.Id));
        Assert.Equal((item.TransactionId, -200.00m, new DateOnly(2055, 5, 6), a.Visa.Id, (Guid?)null), (own.Id, own.Amount, own.Date, own.TransferAccountId!.Value, own.PayeeId));
        Assert.Equal((200.00m, new DateOnly(2055, 5, 6), a.Checking.Id), (created.Amount, created.Date, created.TransferAccountId!.Value));
        Assert.NotNull(own.TransferGroupId);
        Assert.Equal(own.TransferGroupId, created.TransferGroupId);
        Assert.All(new[] { own, created }, t => Assert.Equal(transfer, Assert.Single(t.Lines).CategoryId));
        Assert.Equal((BankRecordStatus.FromBank, BankRecordStatus.Waiting), (await StatusAsync(a.Api, own.Id), await StatusAsync(a.Api, created.Id)));
        Assert.Equal(ConfirmedTransferShape(item.TransactionId, created.Id, true), Shape(Assert.Single(receipt.Transfers)));
        Assert.DoesNotContain(await WaitingAsync(a.Api, a.Visa.Id), i => i.Amount == 200.00m);
        var day = await a.Api.SummaryAsync(new DateOnly(2055, 5, 6), new DateOnly(2055, 5, 6));
        Assert.Equal((0m, 0m, 0m), (day.Income, day.Spending, day.Saved));
    }

    [Fact]
    public async Task R23_Confirming_as_a_transfer_pairs_with_a_waiting_import_there()
    {
        var a = await ArrangeAsync();
        var (outgoing, farther, closer) = (Token(), Token(), Token());
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"5/10/2055,{outgoing} VISA PMT,-300.00,a");
        await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"5/7/2055,{farther} PAYMENT,300.00,b", $"5/12/2055,{closer} PAYMENT,300.00,c");
        var item = await OneWaitingAsync(a.Api, a.Checking.Id, $"{outgoing} VISA PMT");
        var near = await OneWaitingAsync(a.Api, a.Visa.Id, $"{closer} PAYMENT");

        var receipt = await ConfirmAsync(a.Api, new ConfirmItem(item.TransactionId, NewPayee(), null, a.Visa.Id));

        Assert.Equal((item.TransactionId, near.TransactionId, false), Shape(Assert.Single(receipt.Transfers)));
        var paired = Assert.Single(await ChangedAsync(a.Api, a.Visa.Id));
        Assert.Equal((near.TransactionId, new DateOnly(2055, 5, 12), 300.00m, a.Checking.Id), (paired.Id, paired.Date, paired.Amount, paired.TransferAccountId!.Value));
        Assert.Equal((await ChangedAsync(a.Api, a.Checking.Id)).Single().TransferGroupId, paired.TransferGroupId);
        Assert.Equal(BankRecordStatus.FromBank, await StatusAsync(a.Api, paired.Id));
        Assert.Equal($"{farther} PAYMENT", Assert.Single(await WaitingAsync(a.Api, a.Visa.Id)).Description);
    }

    [Fact]
    public async Task R23_A_note_goes_on_both_sides_of_a_transfer_and_an_undo_leaves_it_on_the_reviewed_row()
    {
        var a = await ArrangeAsync();
        var (alone, outgoing, near) = (Token(), Token(), Token());
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"5/6/2055,{alone} VISA PMT,-200.00,a", $"6/10/2055,{outgoing} VISA PMT,-300.00,b");
        await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"6/12/2055,{near} PAYMENT,300.00,c");
        var first = await OneWaitingAsync(a.Api, a.Checking.Id, $"{alone} VISA PMT");
        var second = await OneWaitingAsync(a.Api, a.Checking.Id, $"{outgoing} VISA PMT");

        var receipt = await ConfirmAsync(a.Api,
            new ConfirmItem(first.TransactionId, NewPayee(), null, a.Visa.Id, Notes: "May bill"), new ConfirmItem(second.TransactionId, NewPayee(), null, a.Visa.Id, Notes: "June bill"));

        Assert.Equal(["May bill", "June bill"], (await ChangedAsync(a.Api, a.Visa.Id)).OrderBy(t => t.Date).Select(t => t.Notes));
        Assert.Equal(["May bill", "June bill"], (await ChangedAsync(a.Api, a.Checking.Id)).OrderBy(t => t.Date).Select(t => t.Notes));

        await a.Api.SendAsync(HttpMethod.Post, "/api/inbox/confirm/undo",
            new UndoConfirmRequest(receipt.TransactionIds, receipt.CreatedPayeeIds, receipt.UsualChanges, receipt.BankNameChanges, receipt.Transfers));
        Assert.Equal("June bill", (await OneWaitingAsync(a.Api, a.Checking.Id, $"{outgoing} VISA PMT")).Notes);
        Assert.Null((await OneWaitingAsync(a.Api, a.Visa.Id, $"{near} PAYMENT")).Notes);
    }

    [Fact]
    public async Task R23_A_note_on_the_second_side_reviewed_together_goes_on_the_first_too()
    {
        var a = await ArrangeAsync();
        var (outgoing, incoming) = (Token(), Token());
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"5/10/2055,{outgoing} VISA PMT,-300.00,a");
        await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"5/12/2055,{incoming} PAYMENT,300.00,b");
        var from = await OneWaitingAsync(a.Api, a.Checking.Id, $"{outgoing} VISA PMT");
        var to = await OneWaitingAsync(a.Api, a.Visa.Id, $"{incoming} PAYMENT");

        await ConfirmAsync(a.Api, new ConfirmItem(from.TransactionId, NewPayee(), null, a.Visa.Id), new ConfirmItem(to.TransactionId, NewPayee(), null, a.Checking.Id, Notes: "May bill"));

        Assert.Equal("May bill", Assert.Single(await ChangedAsync(a.Api, a.Checking.Id)).Notes);
        Assert.Equal("May bill", Assert.Single(await ChangedAsync(a.Api, a.Visa.Id)).Notes);
    }

    [Fact]
    public async Task R23_A_waiting_import_outside_five_days_or_with_another_amount_is_not_paired()
    {
        var a = await ArrangeAsync();
        var (outgoing, late, other) = (Token(), Token(), Token());
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"5/10/2055,{outgoing} VISA PMT,-300.00,a");
        await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"5/16/2055,{late} PAYMENT,300.00,b", $"5/10/2055,{other} PAYMENT,301.00,c");
        var item = await OneWaitingAsync(a.Api, a.Checking.Id, $"{outgoing} VISA PMT");

        var receipt = await ConfirmAsync(a.Api, new ConfirmItem(item.TransactionId, NewPayee(), null, a.Visa.Id));

        var transfer = Assert.Single(receipt.Transfers);
        Assert.True(transfer.Created);
        Assert.Equal(2, (await WaitingAsync(a.Api, a.Visa.Id)).Count);
        Assert.Equal(transfer.OtherTransactionId, Assert.Single(await ChangedAsync(a.Api, a.Visa.Id)).Id);
    }

    [Fact]
    public async Task R23_Confirm_all_with_both_sides_makes_one_transfer()
    {
        var a = await ArrangeAsync();
        var (tokenA, tokenB) = (Token(), Token());
        var (checkingSide, visaSide) = (NewPayee(), NewPayee());
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"1/9/2055,{tokenA} VISA PMT,-100.00,a");
        await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"1/10/2055,{tokenB} PAYMENT,100.00,b");
        var first = await OneWaitingAsync(a.Api, a.Checking.Id, $"{tokenA} VISA PMT");
        var second = await OneWaitingAsync(a.Api, a.Visa.Id, $"{tokenB} PAYMENT");
        var teaching = await ConfirmAsync(a.Api,
            new ConfirmItem(first.TransactionId, checkingSide, null, a.Visa.Id), new ConfirmItem(second.TransactionId, visaSide, null, a.Checking.Id));
        Assert.Single(teaching.Transfers);

        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"2/9/2055,{tokenA} VISA PMT,-250.00,c");
        await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"2/10/2055,{tokenB} PAYMENT,250.00,d");
        var inbox = await InboxAsync(a.Api);
        var (outgoing, incoming) = (inbox.LooksRight.Single(i => i.AccountId == a.Checking.Id), inbox.LooksRight.Single(i => i.AccountId == a.Visa.Id));
        Assert.Equal((a.Visa.Id, null, SuggestionReasonOf(outgoing)), (outgoing.TransferAccountId!.Value, outgoing.CategoryId, "UsualForPayee"));
        Assert.Equal((a.Checking.Id, null, SuggestionReasonOf(incoming)), (incoming.TransferAccountId!.Value, incoming.CategoryId, "UsualForPayee"));

        var receipt = await ConfirmAsync(a.Api,
            new ConfirmItem(outgoing.TransactionId, outgoing.PayeeName, null, outgoing.TransferAccountId),
            new ConfirmItem(incoming.TransactionId, incoming.PayeeName, null, incoming.TransferAccountId));

        Assert.Equal(2, receipt.Confirmed);
        Assert.Equal((outgoing.TransactionId, incoming.TransactionId, false), Shape(Assert.Single(receipt.Transfers)));
        var february = (await ChangedAsync(a.Api, a.Visa.Id)).Where(t => t.Date.Month == 2).Single();
        Assert.Equal(incoming.TransactionId, february.Id);
        Assert.Equal((await ChangedAsync(a.Api, a.Checking.Id)).Single(t => t.Date.Month == 2).TransferGroupId, february.TransferGroupId);
        Assert.Empty(await WaitingAsync(a.Api, a.Visa.Id));

        await UndoConfirmAsync(a.Api, receipt);

        Assert.Equal(2, (await InboxAsync(a.Api)).LooksRight.Count(i => i.AccountId == a.Checking.Id || i.AccountId == a.Visa.Id));
        Assert.DoesNotContain(await ChangedAsync(a.Api, a.Visa.Id), t => t.Date.Month == 2);
    }

    [Fact]
    public async Task R23_The_other_accounts_import_merges_into_the_created_side()
    {
        var a = await ArrangeAsync();
        var (outgoing, incoming) = (Token(), Token());
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"6/3/2055,{outgoing} VISA PMT,-75.00,a");
        var item = await OneWaitingAsync(a.Api, a.Checking.Id, $"{outgoing} VISA PMT");
        var receipt = await ConfirmAsync(a.Api, new ConfirmItem(item.TransactionId, NewPayee(), null, a.Visa.Id));
        var created = Assert.Single(receipt.Transfers).OtherTransactionId!.Value;

        var imported = await ImportAsync(a.Api, a.Visa.Id, a.VisaHeader, $"6/5/2055,{incoming} PAYMENT,75.00,b");

        Assert.Equal(1, imported.Merged);
        var leg = Assert.Single(await ChangedAsync(a.Api, a.Visa.Id));
        Assert.Equal((created, new DateOnly(2055, 6, 3), 75.00m, a.Checking.Id), (leg.Id, leg.Date, leg.Amount, leg.TransferAccountId!.Value));
        Assert.NotNull(leg.TransferGroupId);
        Assert.Equal(BankRecordStatus.FromBank, await StatusAsync(a.Api, leg.Id));
        Assert.Empty(await WaitingAsync(a.Api, a.Visa.Id));
    }

    [Fact]
    public async Task R42_A_transfer_to_an_account_tracked_by_its_balance_records_only_this_side()
    {
        var a = await ArrangeAsync();
        var token = Token();
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"7/1/2055,{token} ROBINHOOD DEBITS,-1000.00,a");
        var item = await OneWaitingAsync(a.Api, a.Checking.Id, $"{token} ROBINHOOD DEBITS");

        var receipt = await ConfirmAsync(a.Api, new ConfirmItem(item.TransactionId, NewPayee(), null, a.Savings.Id));

        Assert.Equal((item.TransactionId, (Guid?)null, false), Shape(Assert.Single(receipt.Transfers)));
        var leg = Assert.Single(await ChangedAsync(a.Api, a.Checking.Id));
        Assert.Equal((-1000.00m, a.Savings.Id), (leg.Amount, leg.TransferAccountId!.Value));
        Assert.Empty(await ChangedAsync(a.Api, a.Savings.Id));
        var day = await a.Api.SummaryAsync(new DateOnly(2055, 7, 1), new DateOnly(2055, 7, 1));
        Assert.Equal((0m, 0m, 1000.00m), (day.Income, day.Spending, day.Saved));

        await UndoConfirmAsync(a.Api, receipt);

        Assert.Empty(await ChangedAsync(a.Api, a.Checking.Id));
        Assert.Single(await WaitingAsync(a.Api, a.Checking.Id));
    }

    [Fact]
    public async Task R42_The_payee_learns_the_transfer_and_the_next_import_looks_right()
    {
        var a = await ArrangeAsync();
        var token = Token();
        var payee = NewPayee();
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"8/1/2055,{token} ROBINHOOD DEBITS,-1000.00,a");
        var first = await OneWaitingAsync(a.Api, a.Checking.Id, $"{token} ROBINHOOD DEBITS");

        await ConfirmAsync(a.Api, new ConfirmItem(first.TransactionId, payee, null, a.Savings.Id));

        var learned = (await a.Api.PayeesAsync()).Single(p => p.Name == payee);
        Assert.Equal((a.Savings.Id, (Guid?)null), (learned.TransferAccountId!.Value, learned.DefaultCategoryId));
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"8/8/2055,{token} ROBINHOOD DEBITS,-500.00,b");
        var next = Assert.Single(await InboxLooksRightAsync(a.Api, a.Checking.Id));
        Assert.Equal((learned.Id, payee, a.Savings.Id, (Guid?)null), (next.PayeeId, next.PayeeName, next.TransferAccountId!.Value, next.CategoryId));
        Assert.Equal("UsualForPayee", next.Reason.ToString());
    }

    [Fact]
    public async Task R33_A_payee_switches_between_a_category_and_a_transfer_account_and_undo_restores_it()
    {
        var a = await ArrangeAsync();
        var food = await a.Api.CreateCategoryAsync();
        var (one, two) = (Token(), Token());
        var payee = NewPayee();
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"8/20/2055,{one} DEBITS,-10.00,a", $"8/21/2055,{two} DEBITS,-20.00,b");
        var (first, second) = (await OneWaitingAsync(a.Api, a.Checking.Id, $"{one} DEBITS"), await OneWaitingAsync(a.Api, a.Checking.Id, $"{two} DEBITS"));
        await ConfirmAsync(a.Api, new ConfirmItem(first.TransactionId, payee, null, a.Savings.Id));
        Assert.Equal(a.Savings.Id, (await a.Api.PayeesAsync()).Single(p => p.Name == payee).TransferAccountId);

        var receipt = await ConfirmAsync(a.Api, new ConfirmItem(second.TransactionId, payee, food.Id));

        var asCategory = (await a.Api.PayeesAsync()).Single(p => p.Name == payee);
        Assert.Equal((food.Id, (Guid?)null), (asCategory.DefaultCategoryId, asCategory.TransferAccountId));
        var change = Assert.Single(receipt.UsualChanges);
        Assert.Equal((asCategory.Id, (Guid?)null, (Guid?)a.Savings.Id), (change.PayeeId, change.PreviousCategoryId, change.PreviousTransferAccountId));

        await UndoConfirmAsync(a.Api, receipt);

        var restored = (await a.Api.PayeesAsync()).Single(p => p.Name == payee);
        Assert.Equal(((Guid?)null, (Guid?)a.Savings.Id), (restored.DefaultCategoryId, restored.TransferAccountId));
    }

    [Fact]
    public async Task R23_A_transfer_is_refused_without_exactly_one_of_a_category_and_an_account_or_with_a_bad_account()
    {
        var a = await ArrangeAsync();
        var food = await a.Api.CreateCategoryAsync();
        await ImportAsync(a.Api, a.Checking.Id, a.CheckingHeader, $"4/2/2055,{Token()} A,-5.00,a");
        var item = Assert.Single(await WaitingAsync(a.Api, a.Checking.Id));
        var archived = await a.Api.CreateAccountAsync();
        await a.Api.SendOkAsync<AccountResponse>(HttpMethod.Post, $"/api/accounts/{archived.Id}/archive");
        var url = "/api/inbox/confirm";

        Assert.Equal("Pick a category or an account", await a.Api.SendRefusedAsync(HttpMethod.Post, url,
            new ConfirmRequest([new ConfirmItem(item.TransactionId, "Shop", food.Id, a.Visa.Id)]), "categoryId"));
        await a.Api.SendRefusedAsync(HttpMethod.Post, url, new ConfirmRequest([new ConfirmItem(item.TransactionId, "Shop", null, null)]), "categoryId");
        Assert.Equal("Pick another account", await a.Api.SendRefusedAsync(HttpMethod.Post, url,
            new ConfirmRequest([new ConfirmItem(item.TransactionId, "Shop", null, a.Checking.Id)]), "transferAccountId"));
        Assert.Equal("This account is archived; restore it first", await a.Api.SendRefusedAsync(HttpMethod.Post, url,
            new ConfirmRequest([new ConfirmItem(item.TransactionId, "Shop", null, archived.Id)]), "transferAccountId"));
        await a.Api.SendRefusedAsync(HttpMethod.Post, url, new ConfirmRequest([new ConfirmItem(item.TransactionId, "Shop", null, Guid.NewGuid())]), "transferAccountId");

        Assert.Single(await WaitingAsync(a.Api, a.Checking.Id));
        Assert.Empty(await ChangedAsync(a.Api, a.Visa.Id));
    }
}
