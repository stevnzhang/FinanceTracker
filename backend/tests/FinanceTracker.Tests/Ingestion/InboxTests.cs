using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ingestion.Features.ImportFiles;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Api.Modules.Ledger.Features.ManageRules;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using FinanceTracker.Tests.Reporting;

namespace FinanceTracker.Tests.Ingestion;

/// <summary>The steps every Inbox test starts with; the tests are in two classes so they run in parallel</summary>
public abstract class InboxTestBase(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    protected ApiFixture Fixture { get; } = fixture;

    protected const string Name = "bank.csv";

    protected static string Token() => new(Enumerable.Range(0, 9).Select(_ => (char)('A' + Random.Shared.Next(26))).ToArray());

    protected static (string, string)[] One(string text, string name = Name) => [(name, text)];

    protected async Task<(HttpClient Api, Guid AccountId, string AccountName, string Header)> ArrangeAsync()
    {
        var api = await Fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        return (api, account.Id, account.Name, ImportApi.Header(Guid.NewGuid().ToString("N")[..8]));
    }

    protected static async Task<Guid> ImportAsync(HttpClient api, Guid accountId, string header, params string[] rows)
    {
        var imported = await api.ImportAsync(One(ImportApi.File(header, rows)), [ImportApi.Choose(Name, accountId)]);
        return imported.Batches.Single().Id;
    }

    protected static async Task<List<InboxItem>> MineAsync(HttpClient api, Guid accountId)
    {
        var inbox = await InboxAsync(api);
        return inbox.NeedsYou.Concat(inbox.LooksRight).Concat(inbox.Duplicates.Select(d => ToItem(d))).Where(i => i.AccountId == accountId).ToList();
    }

    protected static async Task<List<TransactionResponse>> ChangedAsync(HttpClient api, Guid accountId) =>
        (await api.TransactionsAsync(accountId)).Where(t => t.Date.Year == 2054).ToList();

    protected static InboxItem ToItem(InboxDuplicate d) =>
        new(d.TransactionId, d.AccountId, d.AccountName, d.Date, d.Amount, d.Description, d.PayeeId, d.PayeeName, d.NewPayee, d.CategoryId, d.TransferAccountId, d.Reason);

    protected static async Task<InboxResponse> InboxAsync(HttpClient api) =>
        (await api.GetFromJsonAsync<InboxResponse>("/api/inbox", LedgerApi.Json))!;

    protected static InboxItem Find(InboxResponse inbox, Guid accountId, string description, IEnumerable<InboxItem> section) =>
        section.Single(i => i.AccountId == accountId && i.Description == description);

    protected static Task<ConfirmResponse> ConfirmAsync(HttpClient api, params ConfirmItem[] items) =>
        api.SendOkAsync<ConfirmResponse>(HttpMethod.Post, "/api/inbox/confirm", new ConfirmRequest([.. items]));

    protected static UndoConfirmRequest ToUndo(ConfirmResponse r) => new(r.TransactionIds, r.CreatedPayeeIds, r.UsualChanges, r.BankNameChanges, r.Transfers);
}

/// <summary>Reviewing imports, what that teaches, and undoing it</summary>
public class InboxConfirmTests(ApiFixture fixture) : InboxTestBase(fixture)
{
    [Fact]
    public async Task R33_After_confirming_one_the_next_from_the_same_merchant_looks_right_with_that_category()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var merchant = Token();
        var food = await api.CreateCategoryAsync();
        await ImportAsync(api, account, header, $"3/1/2054,{merchant} SF #12,-11.00,a", $"3/2/2054,{merchant} SF #99,-12.00,b");
        var items = await MineAsync(api, account);
        Assert.All(items, i => Assert.Equal(SuggestionReason.NewPayee, i.Reason));
        var name = LedgerApi.Unique("Chipotle");
        var chosen = items.Single(i => i.Date.Day == 1);

        var receipt = await ConfirmAsync(api, new ConfirmItem(chosen.TransactionId, name, food.Id));

        Assert.Equal(1, receipt.Confirmed);
        var inbox = await InboxAsync(api);
        var next = Assert.Single(inbox.LooksRight, i => i.AccountId == account);
        Assert.Equal(($"{merchant} SF #99", name, food.Id, SuggestionReason.UsualForPayee), (next.Description, next.PayeeName, next.CategoryId, next.Reason));
        Assert.DoesNotContain(inbox.NeedsYou, i => i.TransactionId == chosen.TransactionId);
        var transactions = await ChangedAsync(api, account);
        var confirmed = Assert.Single(transactions);
        Assert.Equal((chosen.TransactionId, -11.00m), (confirmed.Id, confirmed.Amount));
    }

    [Fact]
    public async Task R33_A_row_left_out_teaches_nothing_so_the_others_keep_waiting_for_their_own_category()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var merchant = Token();
        var food = await api.CreateCategoryAsync();
        await ImportAsync(api, account, header, $"3/1/2054,{merchant} SF #12,-11.00,a", $"3/2/2054,{merchant} SF #99,-12.00,b");
        var leftOut = (await MineAsync(api, account)).Single(i => i.Date.Day == 1);

        var receipt = await ConfirmAsync(api, new ConfirmItem(leftOut.TransactionId, leftOut.PayeeName, food.Id, Teaches: false));

        Assert.Empty(receipt.BankNameChanges);
        var other = Assert.Single((await InboxAsync(api)).NeedsYou, i => i.AccountId == account);
        Assert.Equal((leftOut.PayeeName, null), (other.PayeeName, other.CategoryId));
        Assert.Equal(food.Id, Assert.Single(await ChangedAsync(api, account)).Lines.Single().CategoryId);

        await api.SendAsync(HttpMethod.Post, "/api/inbox/confirm/undo", ToUndo(receipt));
        Assert.Equal(2, (await MineAsync(api, account)).Count);
    }

    [Fact]
    public async Task R33_A_note_typed_in_the_inbox_is_saved_on_its_own_row_and_stays_on_it_after_an_undo()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var merchant = Token();
        var food = await api.CreateCategoryAsync();
        await ImportAsync(api, account, header, $"3/1/2054,{merchant} SF #12,-11.00,a", $"3/2/2054,{merchant} SF #99,-12.00,b");
        var items = await MineAsync(api, account);
        var noted = items.Single(i => i.Date.Day == 1);

        var receipt = await ConfirmAsync(api, [.. items.Select(i => new ConfirmItem(i.TransactionId, i.PayeeName, food.Id, Notes: i == noted ? " With Alex " : null))]);

        var saved = await ChangedAsync(api, account);
        Assert.Equal("With Alex", saved.Single(t => t.Id == noted.TransactionId).Notes);
        Assert.Null(saved.Single(t => t.Id != noted.TransactionId).Notes);

        await api.SendAsync(HttpMethod.Post, "/api/inbox/confirm/undo", ToUndo(receipt));
        var again = await MineAsync(api, account);
        Assert.Equal("With Alex", again.Single(i => i.TransactionId == noted.TransactionId).Notes);
        Assert.Null(again.Single(i => i.TransactionId != noted.TransactionId).Notes);

        await ConfirmAsync(api, new ConfirmItem(noted.TransactionId, noted.PayeeName, food.Id, Notes: ""));
        Assert.Null(Assert.Single(await ChangedAsync(api, account)).Notes);
    }

    [Fact]
    public async Task R33_Renaming_to_an_existing_payees_name_uses_that_payee_instead_of_making_a_new_one()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var food = await api.CreateCategoryAsync();
        var existing = await api.CreatePayeeAsync();
        await ImportAsync(api, account, header, $"3/5/2054,{Token()} SHOP,-3.00,a");
        var item = (await MineAsync(api, account)).Single();

        var receipt = await ConfirmAsync(api, new ConfirmItem(item.TransactionId, existing.Name.ToUpperInvariant(), food.Id));

        Assert.Empty(receipt.CreatedPayeeIds);
        Assert.Equal(existing.Id, (await ChangedAsync(api, account)).Single().PayeeId);
        Assert.Single(await api.PayeesAsync(), p => p.Name.Equals(existing.Name, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(food.Id, (await api.PayeesAsync()).Single(p => p.Id == existing.Id).DefaultCategoryId);
    }

    [Fact]
    public async Task R33_Undoing_a_confirmation_puts_the_import_back_in_the_inbox_and_removes_what_was_learned()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var merchant = Token();
        var food = await api.CreateCategoryAsync();
        await ImportAsync(api, account, header, $"3/6/2054,{merchant} CAFE,-3.00,a");
        var item = (await MineAsync(api, account)).Single();
        var name = LedgerApi.Unique("Cafe");
        var receipt = await ConfirmAsync(api, new ConfirmItem(item.TransactionId, name, food.Id));
        Assert.Empty(await MineAsync(api, account));

        var undone = await api.SendAsync(HttpMethod.Post, "/api/inbox/confirm/undo", ToUndo(receipt));

        Assert.Equal(HttpStatusCode.NoContent, undone.StatusCode);
        var back = Assert.Single(await MineAsync(api, account));
        Assert.Equal((item.TransactionId, SuggestionReason.NewPayee, true), (back.TransactionId, back.Reason, back.NewPayee));
        Assert.Empty(await ChangedAsync(api, account));
        Assert.DoesNotContain(await api.PayeesAsync(includeArchived: true), p => p.Name == name);
        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, "/api/inbox/confirm/undo", ToUndo(receipt))).StatusCode);
    }

    [Fact]
    public async Task R33_Confirming_is_refused_for_bad_requests_and_changes_nothing()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var food = await api.CreateCategoryAsync();
        await ImportAsync(api, account, header, $"3/7/2054,{Token()} A,-1.00,a", $"3/7/2054,{Token()} B,-2.00,b");
        var items = await MineAsync(api, account);
        var manual = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account, -1.00m));
        var url = "/api/inbox/confirm";
        var good = new ConfirmItem(items[0].TransactionId, LedgerApi.Unique("Shop"), food.Id);

        await api.SendRefusedAsync(HttpMethod.Post, url, new ConfirmRequest([]), "items");
        await api.SendRefusedAsync(HttpMethod.Post, url, new ConfirmRequest([.. Enumerable.Repeat(good, 5001)]), "items");
        await api.SendRefusedAsync(HttpMethod.Post, url, new ConfirmRequest([good, good]), "items");
        await api.SendRefusedAsync(HttpMethod.Post, url, new ConfirmRequest([good, new ConfirmItem(manual.Id, "Shop", food.Id)]), "items");
        await api.SendRefusedAsync(HttpMethod.Post, url, new ConfirmRequest([good, new ConfirmItem(items[1].TransactionId, "   ", food.Id)]), "payeeName");
        await api.SendRefusedAsync(HttpMethod.Post, url, new ConfirmRequest([good with { CategoryId = Guid.NewGuid() }]), "categoryId");

        Assert.Equal(2, (await MineAsync(api, account)).Count);
        await ConfirmAsync(api, good);
        await api.SendRefusedAsync(HttpMethod.Post, url, new ConfirmRequest([good]), "transactionId");
    }

    [Fact]
    public async Task R33_A_large_import_can_be_confirmed_and_undone_in_one_step()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var food = await api.CreateCategoryAsync();
        var token = Token();
        await ImportAsync(api, account, header, [.. Enumerable.Range(1, 600).Select(i => $"4/7/2054,{token} {i},-{i}.00,r{i}")]);
        var items = await MineAsync(api, account);
        Assert.Equal(600, items.Count);

        var receipt = await ConfirmAsync(api, [.. items.Select(i => new ConfirmItem(i.TransactionId, LedgerApi.Unique("Shop"), food.Id))]);

        Assert.Equal(600, receipt.Confirmed);
        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, "/api/inbox/confirm/undo", ToUndo(receipt))).StatusCode);
        Assert.Equal(600, (await MineAsync(api, account)).Count);
    }
}

/// <summary>What the Inbox lists, and possible duplicates</summary>
public class InboxTests(ApiFixture fixture) : InboxTestBase(fixture)
{
    [Fact]
    public async Task R64_A_rule_files_a_rows_suggestion_and_confirming_it_teaches_nothing()
    {
        var (api, account, _, header) = await ArrangeAsync();
        using var __ = api;
        // Letters only, since a bank name leaves out words holding digits
        var tag = string.Concat(Guid.NewGuid().ToString("N").Take(8).Select(c => (char)('A' + Convert.ToInt32(c.ToString(), 16))));
        var category = await api.CreateCategoryAsync();
        var shop = await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, "/api/payees", new CreatePayeeRequest(Guid.NewGuid(), $"Old {tag}", null));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account, -1m, date: new DateOnly(2054, 1, 1)) with { PayeeId = shop.Id });
        await api.SendOkAsync<RuleResponse>(HttpMethod.Post, "/api/rules",
            new CreateRuleRequest(Guid.NewGuid(), new(tag, null, null, null, category.Id, null, IgnoredFrom.Everything)));
        await ImportAsync(api, account, header, $"1/5/2054,{tag} KIOSK,-5.00,a");

        var item = Assert.Single(await MineAsync(api, account));
        Assert.Equal((category.Id, SuggestionReason.Rule), (item.CategoryId!.Value, item.Reason));
        await ConfirmAsync(api, new ConfirmItem(item.TransactionId, item.PayeeName, item.CategoryId));

        var filed = (await ChangedAsync(api, account)).Single(t => t.Id == item.TransactionId);
        Assert.Equal((category.Id, IgnoredFrom.Everything), (filed.Lines.Single().CategoryId!.Value, filed.Ignored));
        var payee = (await api.PayeesAsync()).Single(p => p.Id == filed.PayeeId);
        Assert.Equal((null, 0), (payee.DefaultCategoryId, payee.BankNames.Count));
    }

    [Fact]
    public async Task R40_Rows_in_a_section_sort_by_payee_then_newest_first()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var token = Token();
        var (first, last) = ($"AAA{token} SHOP", $"ZZZ{token} SHOP");

        await ImportAsync(api, account, header, $"1/5/2054,{last},-5.00,a", $"1/2/2054,{first},-6.00,b", $"1/4/2054,{first},-7.00,c");

        var mine = (await InboxAsync(api)).NeedsYou.Where(i => i.AccountId == account).ToList();
        Assert.Equal([-7.00m, -6.00m, -5.00m], mine.Select(i => i.Amount));
    }

    [Fact]
    public async Task R40_Items_are_sorted_into_sections_by_how_sure_the_app_is()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var (known, guessed, fresh, unknown) = (Token(), Token(), Token(), Token());
        var category = await api.CreateCategoryAsync();
        var bankCategory = await api.CreateCategoryAsync(LedgerApi.NewCategory(LedgerApi.Unique("Bank Cat")));
        var guessPayee = await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, "/api/payees",
            new CreatePayeeRequest(Guid.NewGuid(), guessed[..1] + guessed[1..].ToLowerInvariant(), category.Id));

        await ImportAsync(api, account, header, $"1/1/2054,{known} CAFE #552,-5.00,a");
        var first = (await MineAsync(api, account)).Single();
        var knownPayee = LedgerApi.Unique("Known Cafe");
        await ConfirmAsync(api, new ConfirmItem(first.TransactionId, knownPayee, category.Id));
        var file = ImportApi.File($"Date,Description,Category,Amount,Ref {Guid.NewGuid():N}",
            $"1/5/2054,{known} CAFE #553,{string.Empty},-6.00,a", $"1/4/2054,{guessed} BAKERY,,-7.00,b",
            $"1/3/2054,{fresh} MARKET FERRY BLDG,{bankCategory.Name.ToLowerInvariant()},-8.00,c", $"1/2/2054,{unknown} SHOP 22,,-9.00,d");
        var mapping = new MappingInput("mixed.csv", account,
            [ColumnRole.Date, ColumnRole.Description, ColumnRole.Category, ColumnRole.Amount, ColumnRole.Ignore], false, "M/d/yyyy");
        await api.ImportAsync(One(file, "mixed.csv"), [mapping]);

        var inbox = await InboxAsync(api);

        var sure = Assert.Single(inbox.LooksRight, i => i.AccountId == account);
        Assert.Equal((knownPayee, false, category.Id, SuggestionReason.UsualForPayee, -6.00m), (sure.PayeeName, sure.NewPayee, sure.CategoryId, sure.Reason, sure.Amount));
        Assert.Equal($"{known} CAFE #553", sure.Description);
        var needs = inbox.NeedsYou.Where(i => i.AccountId == account).ToList();
        Assert.Equal(3, needs.Count);
        var guess = needs.Single(i => i.Description.StartsWith(guessed));
        Assert.Equal((guessPayee.Id, false, category.Id, SuggestionReason.UsualForPayee), (guess.PayeeId, guess.NewPayee, guess.CategoryId, guess.Reason));
        var bank = needs.Single(i => i.Description.StartsWith(fresh));
        Assert.Equal((null, true, bankCategory.Id, SuggestionReason.FromBank), (bank.PayeeId, bank.NewPayee, bank.CategoryId, bank.Reason));
        Assert.Equal(fresh[..1] + fresh[1..].ToLowerInvariant() + " Market Ferry Bldg", bank.PayeeName);
        var none = needs.Single(i => i.Description.StartsWith(unknown));
        Assert.Equal((null, true, null, SuggestionReason.NewPayee), (none.PayeeId, none.NewPayee, none.CategoryId, none.Reason));
        Assert.Equal(needs.OrderBy(i => i.PayeeName, StringComparer.OrdinalIgnoreCase).Select(i => i.TransactionId), needs.Select(i => i.TransactionId));
        Assert.DoesNotContain(inbox.Duplicates, d => d.AccountId == account);
        Assert.DoesNotContain(await api.PayeesAsync(), p => p.Name == none.PayeeName);
    }

    [Fact]
    public async Task R39_A_possible_duplicate_shows_the_earlier_transaction_until_that_one_is_gone()
    {
        var (api, account, accountName, header) = await ArrangeAsync();
        var (one, two) = (Token(), Token());
        var food = await api.CreateCategoryAsync();
        await ImportAsync(api, account, header, $"1/28/2054,{one} DELI,-45.20,a");
        var earlier = (await MineAsync(api, account)).Single();
        var payee = LedgerApi.Unique("Deli");
        await ConfirmAsync(api, new ConfirmItem(earlier.TransactionId, payee, food.Id));
        var batch = await ImportAsync(api, account, header, $"1/28/2054,{two} MARKET,-45.20,b");

        var duplicate = Assert.Single((await InboxAsync(api)).Duplicates, d => d.AccountId == account);

        Assert.Equal(new ExistingTransaction(payee, food.Name, $"{one} DELI", new DateOnly(2054, 1, 28), accountName, false), duplicate.Existing);
        Assert.Equal($"{two} MARKET", duplicate.Description);
        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{earlier.TransactionId}")).StatusCode);
        var inbox = await InboxAsync(api);
        Assert.DoesNotContain(inbox.Duplicates, d => d.AccountId == account);
        Assert.Contains(inbox.NeedsYou, i => i.TransactionId == duplicate.TransactionId);
        Assert.NotEqual(Guid.Empty, batch);
    }

    [Fact]
    public async Task R39_A_duplicate_of_one_still_waiting_shows_its_suggested_payee_and_no_category()
    {
        var (api, account, accountName, header) = await ArrangeAsync();
        var (one, two) = (Token(), Token());
        await ImportAsync(api, account, header, $"2/3/2054,{one} DELI,-31.40,a");
        await ImportAsync(api, account, header, $"2/3/2054,{two} MARKET,-31.40,b");

        var duplicate = Assert.Single((await InboxAsync(api)).Duplicates, d => d.AccountId == account);

        var suggested = one[..1] + one[1..].ToLowerInvariant() + " Deli";
        Assert.Equal(new ExistingTransaction(suggested, null, $"{one} DELI", new DateOnly(2054, 2, 3), accountName, true), duplicate.Existing);
        Assert.DoesNotContain(await api.PayeesAsync(), p => p.Name == suggested);
    }

    [Fact]
    public async Task R39_Keeping_a_possible_duplicate_unflags_it_and_undo_flags_it_again()
    {
        var (api, account, _, header) = await ArrangeAsync();
        await ImportAsync(api, account, header, $"3/8/2054,{Token()} A,-4.00,a");
        await ImportAsync(api, account, header, $"3/8/2054,{Token()} B,-4.00,b");
        var duplicate = (await InboxAsync(api)).Duplicates.Single(d => d.AccountId == account);
        var url = $"/api/inbox/{duplicate.TransactionId}/keep";

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, url)).StatusCode);
        var kept = await InboxAsync(api);
        Assert.DoesNotContain(kept.Duplicates, d => d.AccountId == account);
        Assert.Equal(2, kept.NeedsYou.Count(i => i.AccountId == account));
        await api.SendRefusedAsync(HttpMethod.Post, url, new { }, "transactionId");

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, url + "/undo")).StatusCode);
        Assert.Equal(duplicate.TransactionId, (await InboxAsync(api)).Duplicates.Single(d => d.AccountId == account).TransactionId);
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(HttpMethod.Post, $"/api/inbox/{Guid.NewGuid()}/keep")).StatusCode);
    }

    [Fact]
    public async Task R41_Removing_a_possible_duplicate_deletes_it_and_undo_brings_it_back()
    {
        var (api, account, _, header) = await ArrangeAsync();
        await ImportAsync(api, account, header, $"3/9/2054,{Token()} A,-4.00,a");
        await ImportAsync(api, account, header, $"3/9/2054,{Token()} B,-4.00,b");
        var inbox = await InboxAsync(api);
        var duplicate = inbox.Duplicates.Single(d => d.AccountId == account);
        var url = $"/api/inbox/{duplicate.TransactionId}/remove";
        var count = (await api.GetFromJsonAsync<InboxCountResponse>("/api/inbox/count", LedgerApi.Json))!.Count;

        var removed = await api.SendOkAsync<RemoveResponse>(HttpMethod.Post, url);

        Assert.Single(await MineAsync(api, account));
        Assert.Equal(count - 1, (await api.GetFromJsonAsync<InboxCountResponse>("/api/inbox/count", LedgerApi.Json))!.Count);
        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, url + "/undo", new RestoreRequest(removed.RemovedAt))).StatusCode);
        Assert.Equal(duplicate.TransactionId, (await InboxAsync(api)).Duplicates.Single(d => d.AccountId == account).TransactionId);
        var plain = (await MineAsync(api, account)).Single(i => i.TransactionId != duplicate.TransactionId);
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/inbox/{plain.TransactionId}/remove", new { }, "transactionId");
    }

    [Fact]
    public async Task R41_Items_of_an_undone_file_leave_the_inbox_and_come_back_with_it()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var batch = await ImportAsync(api, account, header, $"3/10/2054,{Token()} A,-4.00,a", $"3/11/2054,{Token()} B,-5.00,b");
        var count = (await api.GetFromJsonAsync<InboxCountResponse>("/api/inbox/count", LedgerApi.Json))!.Count;
        var ids = (await MineAsync(api, account)).Select(i => i.TransactionId).ToList();

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/imports/{batch}/undo")).StatusCode);

        async Task<int> CountOnAsync(string from, string to) =>
            (await api.GetFromJsonAsync<InboxCountResponse>($"/api/inbox/count?from={from}&to={to}", LedgerApi.Json))!.Count;
        Assert.Empty(await MineAsync(api, account));
        var (tenth, both) = (await CountOnAsync("2054-03-10", "2054-03-10"), await CountOnAsync("2054-03-10", "2054-03-11"));
        Assert.Equal(count - 2, (await api.GetFromJsonAsync<InboxCountResponse>("/api/inbox/count", LedgerApi.Json))!.Count);
        await api.SendRefusedAsync(HttpMethod.Post, "/api/inbox/confirm", new ConfirmRequest([new ConfirmItem(ids[0], "Shop", Guid.NewGuid())]), "items");

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/imports/{batch}/restore")).StatusCode);
        Assert.Equal((tenth + 1, both + 2), (await CountOnAsync("2054-03-10", "2054-03-10"), await CountOnAsync("2054-03-10", "2054-03-11")));
        Assert.Equal(2, (await MineAsync(api, account)).Count);
    }

    [Fact]
    public async Task R32_The_count_is_the_number_of_waiting_transactions()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var food = await api.CreateCategoryAsync();

        await ImportAsync(api, account, header, $"3/12/2054,{Token()} A,-4.00,a", $"3/12/2054,{Token()} B,-5.00,b");
        var added = (await api.GetFromJsonAsync<InboxCountResponse>("/api/inbox/count", LedgerApi.Json))!.Count;
        await ConfirmAsync(api, new ConfirmItem((await MineAsync(api, account))[0].TransactionId, LedgerApi.Unique("Shop"), food.Id));
        var confirmed = (await api.GetFromJsonAsync<InboxCountResponse>("/api/inbox/count", LedgerApi.Json))!.Count;

        Assert.True(added >= 2);
        Assert.Equal(1, added - confirmed);
    }

    [Fact]
    public async Task R32_The_last_import_is_the_newest_file_not_undone_with_the_accounts_imported_that_day()
    {
        var (api, account, accountName, header) = await ArrangeAsync();
        var batch = await ImportAsync(api, account, header, $"3/13/2054,{Token()} A,-4.00,a");

        var last = (await InboxAsync(api)).LastImport!;

        Assert.Equal(DateOnly.FromDateTime(DateTime.Now), last.Date);
        Assert.Contains(accountName, last.AccountNames);
        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/imports/{batch}/undo")).StatusCode);
        Assert.DoesNotContain(accountName, (await InboxAsync(api)).LastImport?.AccountNames ?? []);
    }

    [Fact]
    public async Task R41_The_bank_record_of_an_import_shows_what_the_file_said_until_its_file_is_undone()
    {
        var (api, account, _, header) = await ArrangeAsync();
        var merchant = Token();
        var food = await api.CreateCategoryAsync();
        var batch = await ImportAsync(api, account, header, $"3/14/2054,{merchant} CAFE #552,-4.00,a");
        var item = (await MineAsync(api, account)).Single();
        var manual = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account, -1.00m));
        await ConfirmAsync(api, new ConfirmItem(item.TransactionId, LedgerApi.Unique("Cafe"), food.Id));
        var url = $"/api/transactions/{item.TransactionId}/bank-record";

        var record = (await api.GetFromJsonAsync<BankRecordResponse>(url, LedgerApi.Json))!;

        Assert.Equal((BankRecordStatus.FromBank, $"{merchant} CAFE #552"), (record.Status, record.Description));
        Assert.True(Math.Abs((DateTimeOffset.UtcNow - record.ImportedAt!.Value).TotalMinutes) < 5);
        Assert.Equal(BankRecordStatus.Waiting, (await api.GetFromJsonAsync<BankRecordResponse>($"/api/transactions/{manual.Id}/bank-record", LedgerApi.Json))!.Status);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/api/transactions/{Guid.NewGuid()}/bank-record")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/imports/{batch}/undo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/api/transactions/{manual.Id}/bank-record")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync(url)).StatusCode);
    }
}
