using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ingestion.Features.ImportFiles;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using FinanceTracker.Tests.Reporting;

namespace FinanceTracker.Tests.Ingestion;

public class MergeTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private const string Name = "bank.csv";

    private static string Token() => new(Enumerable.Range(0, 9).Select(_ => (char)('A' + Random.Shared.Next(26))).ToArray());

    private static DateOnly Day(int month, int day) => new(2054, month, day);

    private static (string, string)[] One(string text, string name = Name) => [(name, text)];

    private async Task<(HttpClient Api, Guid AccountId, string Header, CategoryResponse Food)> ArrangeAsync()
    {
        var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        return (api, account.Id, ImportApi.Header(Guid.NewGuid().ToString("N")[..8]), await api.CreateCategoryAsync());
    }

    private static Task<ImportResponse> ImportAsync(HttpClient api, Guid accountId, string header, params string[] rows) =>
        api.ImportAsync(One(ImportApi.File(header, rows)), [ImportApi.Choose(Name, accountId)]);

    private static async Task<TransactionResponse> EntryAsync(
        HttpClient api, Guid accountId, decimal amount, DateOnly date, Guid categoryId, Guid? payeeId = null, string? notes = null) =>
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(accountId, amount, categoryId, date) with { PayeeId = payeeId, Notes = notes });

    private static async Task<InboxResponse> InboxAsync(HttpClient api) =>
        (await api.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;

    private static async Task<List<InboxMerge>> MergesAsync(HttpClient api, Guid accountId) =>
        (await InboxAsync(api)).Merges.Where(m => m.AccountId == accountId).ToList();

    private static async Task<List<InboxItem>> PlainAsync(HttpClient api, Guid accountId)
    {
        var inbox = await InboxAsync(api);
        return inbox.NeedsYou.Concat(inbox.LooksRight).Where(i => i.AccountId == accountId).ToList();
    }

    private static async Task<List<TransactionResponse>> ChangedAsync(HttpClient api, Guid accountId) =>
        (await api.TransactionsAsync(accountId)).Where(t => t.Date.Year == 2054).ToList();

    private static async Task<HttpResponseMessage> BankRecordAsync(HttpClient api, Guid transactionId) =>
        await api.GetAsync($"/api/transactions/{transactionId}/bank-record");

    private static async Task<BankRecordResponse> StatusAsync(HttpClient api, Guid transactionId)
    {
        var response = await BankRecordAsync(api, transactionId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BankRecordResponse>(LedgerApi.Json))!;
    }

    private static Task<MergeResponse> MergeAsync(HttpClient api, Guid waitingId, Guid entryId) =>
        api.SendOkAsync<MergeResponse>(HttpMethod.Post, $"/api/inbox/{waitingId}/merge", new MergeRequest(entryId));

    /// <summary>A payee whose name starts like the descriptions made from the token, so the app guesses it</summary>
    private static Task<PayeeResponse> NamedPayeeAsync(HttpClient api, string token, Guid categoryId) =>
        api.SendOkAsync<PayeeResponse>(HttpMethod.Post, "/api/payees",
            new CreatePayeeRequest(Guid.NewGuid(), token[..1] + token[1..].ToLowerInvariant(), categoryId));

    [Fact]
    public async Task R22_A_row_with_one_matching_entry_merges_during_the_import_and_the_bank_date_wins()
    {
        var (api, account, header, food) = await ArrangeAsync();
        var token = Token();
        var payee = await api.CreatePayeeAsync(food.Id);
        var entry = await EntryAsync(api, account, -4.50m, Day(1, 10), food.Id, payee.Id, "mine");

        var imported = await ImportAsync(api, account, header, $"1/12/2054,{token} CAFE #12,-4.50,a");

        Assert.Equal((0, 1), (imported.ToReview, imported.Merged));
        var only = Assert.Single(await ChangedAsync(api, account));
        Assert.Equal((entry.Id, Day(1, 12), -4.50m, payee.Id, "mine"), (only.Id, only.Date, only.Amount, only.PayeeId, only.Notes));
        Assert.Equal(food.Id, Assert.Single(only.Lines).CategoryId);
        Assert.Empty(await PlainAsync(api, account));
        Assert.Empty(await MergesAsync(api, account));
        var status = await StatusAsync(api, entry.Id);
        Assert.Equal((BankRecordStatus.FromBank, $"{token} CAFE #12"), (status.Status, status.Description));
        var balances = await api.BalancesAsync(Day(12, 31));
        Assert.Equal(-4.50m, balances.Accounts.Single(a => a.AccountId == account).Balance);
    }

    [Fact]
    public async Task R22_Several_possible_entries_are_offered_in_the_inbox_and_a_merge_can_be_undone()
    {
        var (api, account, header, food) = await ArrangeAsync();
        var token = Token();
        var (first, second) = (await api.CreatePayeeAsync(food.Id), await api.CreatePayeeAsync(food.Id));
        var early = await EntryAsync(api, account, -10.00m, Day(2, 10), food.Id, first.Id);
        var late = await EntryAsync(api, account, -10.00m, Day(2, 12), food.Id, second.Id);

        var imported = await ImportAsync(api, account, header, $"2/11/2054,{token} DINER,-10.00,a");

        Assert.Equal((1, 0), (imported.ToReview, imported.Merged));
        var offer = Assert.Single(await MergesAsync(api, account));
        Assert.Equal([early.Id, late.Id], offer.Candidates.Select(c => c.TransactionId));
        Assert.Equal((first.Name, food.Name, false, null), (offer.Candidates[0].PayeeName, offer.Candidates[0].CategoryName, offer.Candidates[0].Split, offer.Candidates[0].TransferAccountName));
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/inbox/{offer.TransactionId}/merge", new MergeRequest(Guid.NewGuid()), "entryId");

        var receipt = await MergeAsync(api, offer.TransactionId, late.Id);

        Assert.Equal((late.Id, Day(2, 12), -10.00m), (receipt.EntryId, receipt.PreviousDate, receipt.PreviousAmount));
        Assert.NotNull(receipt.BankNameChange);
        Assert.Empty(await MergesAsync(api, account));
        Assert.Empty(await PlainAsync(api, account));
        var merged = (await ChangedAsync(api, account)).Single(t => t.Id == late.Id);
        Assert.Equal(Day(2, 11), merged.Date);
        Assert.Equal(BankRecordStatus.FromBank, (await StatusAsync(api, late.Id)).Status);
        Assert.Equal(BankRecordStatus.Waiting, (await StatusAsync(api, early.Id)).Status);

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/inbox/{offer.TransactionId}/merge/undo", receipt)).StatusCode);

        Assert.Equal([early.Id, late.Id], Assert.Single(await MergesAsync(api, account)).Candidates.Select(c => c.TransactionId));
        var back = (await ChangedAsync(api, account)).Single(t => t.Id == late.Id);
        Assert.Equal((Day(2, 12), -10.00m), (back.Date, back.Amount));
        Assert.Equal(BankRecordStatus.Waiting, (await StatusAsync(api, late.Id)).Status);
        await ImportAsync(api, account, header, $"3/20/2054,{token} DINER,-1.00,b");
        Assert.Contains(await PlainAsync(api, account), i => i.NewPayee && i.Description.StartsWith(token));
    }

    [Fact]
    public async Task R22_Two_rows_for_one_entry_do_not_merge_on_their_own_and_a_merged_entry_is_no_longer_offered()
    {
        var (api, account, header, food) = await ArrangeAsync();
        var entry = await EntryAsync(api, account, -7.00m, Day(3, 10), food.Id, (await api.CreatePayeeAsync(food.Id)).Id);

        var imported = await ImportAsync(api, account, header, $"3/10/2054,{Token()} A,-7.00,a", $"3/11/2054,{Token()} B,-7.00,b");

        Assert.Equal((2, 0), (imported.ToReview, imported.Merged));
        var offers = await MergesAsync(api, account);
        Assert.Equal(2, offers.Count);
        Assert.All(offers, o => Assert.Equal([entry.Id], o.Candidates.Select(c => c.TransactionId)));

        await MergeAsync(api, offers[0].TransactionId, entry.Id);

        Assert.Empty(await MergesAsync(api, account));
        Assert.Equal(offers[1].TransactionId, Assert.Single(await PlainAsync(api, account)).TransactionId);
    }

    [Fact]
    public async Task R22_A_different_amount_from_the_same_payee_is_offered_and_the_bank_amount_wins_but_split_entries_are_not()
    {
        var (api, account, header, food) = await ArrangeAsync();
        var (tip, split) = (Token(), Token());
        var tipPayee = await NamedPayeeAsync(api, tip, food.Id);
        var splitPayee = await NamedPayeeAsync(api, split, food.Id);
        var plain = await EntryAsync(api, account, -20.00m, Day(4, 10), food.Id, tipPayee.Id);
        var other = await api.CreateCategoryAsync();
        var splitEntry = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account, -20.00m, food.Id, Day(4, 20)) with
        {
            PayeeId = splitPayee.Id,
            Lines = [new LineInput(food.Id, -12.00m), new LineInput(other.Id, -8.00m)],
        });
        var transferTarget = await api.CreateAccountAsync();
        var leg = (await api.CreateTransferAsync(account, transferTarget.Id, 20.00m, Day(4, 30))).Legs.Single(l => l.AccountId == account);

        await ImportAsync(api, account, header, $"4/11/2054,{tip} BAKERY,-24.00,a", $"4/21/2054,{split} BAKERY,-24.00,b", $"5/1/2054,{Token()} OTHER,-24.00,c");

        var offer = Assert.Single(await MergesAsync(api, account));
        Assert.StartsWith(tip, offer.Description);
        Assert.Equal([plain.Id], offer.Candidates.Select(c => c.TransactionId));
        Assert.Equal(2, (await PlainAsync(api, account)).Count);
        Assert.DoesNotContain(offer.Candidates, c => c.TransactionId == splitEntry.Id || c.TransactionId == leg.Id);

        await MergeAsync(api, offer.TransactionId, plain.Id);

        var merged = (await ChangedAsync(api, account)).Single(t => t.Id == plain.Id);
        Assert.Equal((Day(4, 11), -24.00m, -24.00m), (merged.Date, merged.Amount, merged.Lines.Single().Amount));
    }

    [Fact]
    public async Task R22_An_entry_added_after_the_import_is_offered_in_the_inbox()
    {
        var (api, account, header, food) = await ArrangeAsync();
        await ImportAsync(api, account, header, $"5/10/2054,{Token()} SHOP,-9.00,a");
        Assert.Empty(await MergesAsync(api, account));

        var entry = await EntryAsync(api, account, -9.00m, Day(5, 9), food.Id);

        var offer = Assert.Single(await MergesAsync(api, account));
        Assert.Equal([entry.Id], offer.Candidates.Select(c => c.TransactionId));
    }

    [Fact]
    public async Task R22_Only_entries_in_the_rows_account_within_five_days_are_offered()
    {
        var (api, account, header, food) = await ArrangeAsync();
        var elsewhere = await api.CreateAccountAsync();
        var inside = await EntryAsync(api, account, -5.00m, Day(6, 25), food.Id);
        var edge = await EntryAsync(api, account, -5.00m, Day(6, 15), food.Id);
        await EntryAsync(api, account, -5.00m, Day(6, 26), food.Id);
        await EntryAsync(api, account, -5.00m, Day(6, 14), food.Id);
        await EntryAsync(api, elsewhere.Id, -5.00m, Day(6, 20), food.Id);

        await ImportAsync(api, account, header, $"6/20/2054,{Token()} SHOP,-5.00,a");

        var offer = Assert.Single(await MergesAsync(api, account));
        Assert.Equal(2, offer.Candidates.Count);
        Assert.Equal([edge.Id, inside.Id], offer.Candidates.Select(c => c.TransactionId));
    }

    [Fact]
    public async Task R22_A_transfer_leg_merges_on_the_exact_amount_and_keeps_its_date()
    {
        var (api, account, header, _) = await ArrangeAsync();
        var other = await api.CreateAccountAsync();
        var transfer = await api.CreateTransferAsync(account, other.Id, 25.00m, Day(7, 10));
        var leg = transfer.Legs.Single(l => l.AccountId == account);

        var imported = await ImportAsync(api, account, header, $"7/12/2054,{Token()} PAYMENT,-25.00,a");

        Assert.Equal(1, imported.Merged);
        var merged = (await ChangedAsync(api, account)).Single(t => t.Id == leg.Id);
        Assert.Equal((Day(7, 10), -25.00m, true), (merged.Date, merged.Amount, merged.TransferGroupId is not null));
        Assert.Equal(BankRecordStatus.FromBank, (await StatusAsync(api, leg.Id)).Status);
        Assert.Equal(25.00m, (await ChangedAsync(api, other.Id)).Single().Amount);
    }

    [Fact]
    public async Task R22_Keep_both_stops_the_offer_and_undo_brings_it_back()
    {
        var (api, account, header, food) = await ArrangeAsync();
        await EntryAsync(api, account, -8.00m, Day(8, 10), food.Id);
        await EntryAsync(api, account, -8.00m, Day(8, 11), food.Id);
        await ImportAsync(api, account, header, $"8/10/2054,{Token()} SHOP,-8.00,a", $"8/10/2054,{Token()} STORE,-9.00,b");
        var offer = Assert.Single(await MergesAsync(api, account));
        var plain = Assert.Single(await PlainAsync(api, account));
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/inbox/{plain.TransactionId}/separate", new { }, "transactionId");

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/inbox/{offer.TransactionId}/separate")).StatusCode);

        Assert.Empty(await MergesAsync(api, account));
        Assert.Equal(2, (await PlainAsync(api, account)).Count);
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/inbox/{offer.TransactionId}/merge", new MergeRequest(offer.Candidates[0].TransactionId), "transactionId");

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/inbox/{offer.TransactionId}/separate/undo")).StatusCode);
        Assert.Single(await MergesAsync(api, account));
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/inbox/{offer.TransactionId}/separate/undo", new { }, "transactionId");
    }

    [Fact]
    public async Task R22_Merging_teaches_the_payee_the_bank_name_so_the_next_import_is_a_sure_match()
    {
        var (api, account, header, food) = await ArrangeAsync();
        var token = Token();
        var payee = await api.CreatePayeeAsync(food.Id);
        await EntryAsync(api, account, -3.00m, Day(9, 10), food.Id, payee.Id);

        await ImportAsync(api, account, header, $"9/10/2054,{token} CAFE,-3.00,a");
        await ImportAsync(api, account, header, $"9/20/2054,{token} CAFE,-4.00,b");

        var next = Assert.Single((await InboxAsync(api)).LooksRight, i => i.AccountId == account);
        Assert.Equal((payee.Id, food.Id, SuggestionReason.UsualForPayee), (next.PayeeId, next.CategoryId, next.Reason));
    }

    [Fact]
    public async Task R41_Undoing_an_import_with_a_merge_restores_the_entry_and_redoing_merges_again_or_returns_the_row_to_the_inbox()
    {
        var (api, account, header, food) = await ArrangeAsync();
        var (token, later) = (Token(), Token());
        await ImportAsync(api, account, header, $"10/1/2054,{Token()} UNRELATED,-1.00,u");
        var entry = await EntryAsync(api, account, -6.50m, Day(10, 10), food.Id, (await api.CreatePayeeAsync(food.Id)).Id);
        var batch = (await ImportAsync(api, account, header, $"10/12/2054,{token} CAFE,-6.50,a")).Batches.Single().Id;
        Assert.Equal(Day(10, 12), (await ChangedAsync(api, account)).Single(t => t.Id == entry.Id).Date);

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/imports/{batch}/undo")).StatusCode);

        var back = (await ChangedAsync(api, account)).Single(t => t.Id == entry.Id);
        Assert.Equal((Day(10, 10), -6.50m), (back.Date, back.Amount));
        Assert.Equal(BankRecordStatus.Waiting, (await StatusAsync(api, entry.Id)).Status);

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/imports/{batch}/restore")).StatusCode);

        Assert.Equal(Day(10, 12), (await ChangedAsync(api, account)).Single(t => t.Id == entry.Id).Date);
        Assert.Equal(BankRecordStatus.FromBank, (await StatusAsync(api, entry.Id)).Status);

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/imports/{batch}/undo")).StatusCode);
        var again = await ImportAsync(api, account, header, $"10/11/2054,{later} SHOP,-6.50,b");
        Assert.Equal(1, again.Merged);

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/imports/{batch}/restore")).StatusCode);

        var waiting = Assert.Single(await PlainAsync(api, account), i => i.Description == $"{token} CAFE");
        Assert.Equal(-6.50m, waiting.Amount);
        Assert.Equal(Day(10, 11), (await ChangedAsync(api, account)).Single(t => t.Id == entry.Id).Date);
    }

    [Fact]
    public async Task R39_A_possible_duplicate_stays_a_duplicate_even_when_it_matches_your_entry()
    {
        var (api, account, header, food) = await ArrangeAsync();
        await ImportAsync(api, account, header, $"11/10/2054,{Token()} DELI,-45.20,a");
        await EntryAsync(api, account, -45.20m, Day(11, 10), food.Id);

        var imported = await ImportAsync(api, account, header, $"11/10/2054,{Token()} MARKET,-45.20,b");

        Assert.Equal(0, imported.Merged);
        var inbox = await InboxAsync(api);
        var duplicate = Assert.Single(inbox.Duplicates, d => d.AccountId == account);
        Assert.DoesNotContain(inbox.Merges, m => m.TransactionId == duplicate.TransactionId);
    }

    [Fact]
    public async Task R22_The_bank_record_status_is_waiting_only_in_an_account_with_imports()
    {
        var (api, account, header, food) = await ArrangeAsync();
        var entry = await EntryAsync(api, account, -2.00m, Day(12, 10), food.Id);

        Assert.Equal(HttpStatusCode.NotFound, (await BankRecordAsync(api, entry.Id)).StatusCode);

        await ImportAsync(api, account, header, $"12/1/2054,{Token()} SHOP,-3.00,a");

        var status = await StatusAsync(api, entry.Id);
        Assert.Equal((BankRecordStatus.Waiting, null, null), (status.Status, status.Description, status.ImportedAt));
        Assert.Equal(HttpStatusCode.NotFound, (await BankRecordAsync(api, Guid.NewGuid())).StatusCode);
    }
}
