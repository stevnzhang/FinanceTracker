using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ingestion.Features.ImportFiles;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;
using FinanceTracker.Tests.Reporting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Ingestion;

public class ImportTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private const string Name = "bank.csv";

    private async Task<(HttpClient Api, Guid AccountId, string Header)> ArrangeAsync()
    {
        var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        return (api, account.Id, ImportApi.Header(Guid.NewGuid().ToString("N")[..8]));
    }

    private static (string, string)[] One(string text, string name = Name) => [(name, text)];

    private async Task<List<ImportRecord>> RecordsAsync(Guid accountId)
    {
        await using var db = fixture.CreateDb();
        var batches = await db.Set<ImportBatch>().IgnoreQueryFilters().Where(b => b.AccountId == accountId).Select(b => b.Id).ToListAsync();
        return await db.Set<ImportRecord>().Where(r => batches.Contains(r.BatchId)).OrderBy(r => r.Line).ToListAsync();
    }

    private async Task<List<Transaction>> TransactionsAsync(Guid accountId)
    {
        await using var db = fixture.CreateDb();
        return await db.Set<Transaction>().IgnoreQueryFilters().Include(t => t.AllLines).Where(t => t.AccountId == accountId && t.IsWaiting).ToListAsync();
    }

    [Fact]
    public async Task R39_A_row_already_imported_is_skipped()
    {
        var (api, account, header) = await ArrangeAsync();
        var file = ImportApi.File(header, "1/28/2041,TRADER JOE S #552 SF,-45.20,a");
        await api.ImportAsync(One(file), [ImportApi.Choose(Name, account)]);

        var preview = (await api.PreviewAsync(One(file), [ImportApi.Choose(Name, account)])).Files.Single();
        Assert.Equal((ImportFileStatus.Ready, 0), (preview.Status, preview.ToImport));
        Assert.Equal(ImportRowTag.AlreadyImported, preview.Rows!.Single().Tag);

        var again = await api.ImportAsync(One(file), [ImportApi.Choose(Name, account)]);
        Assert.Equal((0, 1), (again.ToReview, again.AlreadyImported));
        Assert.Single(await TransactionsAsync(account));
    }

    [Fact]
    public async Task R39_A_row_with_the_same_cleaned_text_is_skipped_even_when_written_differently()
    {
        var (api, account, header) = await ArrangeAsync();
        await api.ImportAsync(One(ImportApi.File(header, "1/28/2041,SQ *BLUE BOTTLE COFFEE 0423,-6.50,a")), [ImportApi.Choose(Name, account)]);

        var preview = (await api.PreviewAsync(One(ImportApi.File(header, "1/28/2041,BLUE BOTTLE COFFEE 8830,-6.50,a")), [ImportApi.Choose(Name, account)])).Files.Single();

        Assert.Equal(ImportRowTag.AlreadyImported, preview.Rows!.Single().Tag);
    }

    [Fact]
    public async Task R39_Same_date_and_amount_with_another_description_is_a_possible_duplicate()
    {
        var (api, account, header) = await ArrangeAsync();
        await api.ImportAsync(One(ImportApi.File(header, "1/28/2041,TRADER JOE S #552 SF,-45.20,a")), [ImportApi.Choose(Name, account)]);
        var second = ImportApi.File(header, "1/28/2041,FARMERS MKT,-45.20,b");

        var preview = (await api.PreviewAsync(One(second, "second.csv"), [ImportApi.Choose("second.csv", account)])).Files.Single();
        Assert.Equal((ImportRowTag.PossibleDuplicate, 1), (preview.Rows!.Single().Tag, preview.ToImport));

        var imported = await api.ImportAsync(One(second, "second.csv"), [ImportApi.Choose("second.csv", account)]);
        Assert.Equal(1, imported.ToReview);
        var records = await RecordsAsync(account);
        var first = records.Single(r => r.Outcome == ImportOutcome.Added);
        var possible = records.Single(r => r.Outcome == ImportOutcome.PossibleDuplicate);
        Assert.Equal(first.Id, possible.DuplicateOfRecordId);
        Assert.Equal(2, (await TransactionsAsync(account)).Count);
    }

    [Fact]
    public async Task R39_Rows_of_one_file_with_the_same_date_and_amount_are_not_duplicates_of_each_other()
    {
        var (api, account, header) = await ArrangeAsync();
        var file = ImportApi.File(header, "2/1/2041,ALPHA,-9.00,a", "2/1/2041,BETA,-9.00,b");

        var preview = (await api.PreviewAsync(One(file), [ImportApi.Choose(Name, account)])).Files.Single();

        Assert.All(preview.Rows!, r => Assert.Null(r.Tag));
        Assert.Equal(2, preview.ToImport);
    }

    [Fact]
    public async Task R39_Identical_rows_in_one_file_both_come_in()
    {
        var (api, account, header) = await ArrangeAsync();
        var file = ImportApi.File(header, "2/2/2041,COFFEE,-4.00,a", "2/2/2041,COFFEE,-4.00,a");

        var preview = (await api.PreviewAsync(One(file), [ImportApi.Choose(Name, account)])).Files.Single();
        Assert.All(preview.Rows!, r => Assert.Null(r.Tag));

        var imported = await api.ImportAsync(One(file), [ImportApi.Choose(Name, account)]);
        Assert.Equal((2, 0), (imported.ToReview, imported.AlreadyImported));
        Assert.Equal(2, (await TransactionsAsync(account)).Count);
    }

    [Fact]
    public async Task R39_A_file_with_one_row_already_imported_adds_only_the_other()
    {
        var (api, account, header) = await ArrangeAsync();
        await api.ImportAsync(One(ImportApi.File(header, "2/3/2041,COFFEE,-4.00,a")), [ImportApi.Choose(Name, account)]);
        var both = ImportApi.File(header, "2/3/2041,COFFEE,-4.00,a", "2/3/2041,COFFEE,-4.00,a");

        var preview = (await api.PreviewAsync(One(both, "both.csv"), [ImportApi.Choose("both.csv", account)])).Files.Single();
        Assert.Equal([ImportRowTag.AlreadyImported, null], preview.Rows!.Select(r => r.Tag));

        var imported = await api.ImportAsync(One(both, "both.csv"), [ImportApi.Choose("both.csv", account)]);
        Assert.Equal((1, 1), (imported.ToReview, imported.AlreadyImported));
        Assert.Equal(2, (await TransactionsAsync(account)).Count);
    }

    [Fact]
    public async Task R39_A_file_with_every_row_already_imported_adds_no_import()
    {
        var (api, account, header) = await ArrangeAsync();
        var first = ImportApi.File(header, "8/1/2041,COFFEE,-4.00,a", "8/2/2041,TEA,-3.00,b");
        var second = ImportApi.File(header, "8/3/2041,BREAD,-2.00,c");
        await api.ImportAsync(One(first, "first.csv"), [ImportApi.Choose("first.csv", account)]);

        var imported = await api.ImportAsync([("first.csv", first), ("second.csv", second)],
            [ImportApi.Choose("first.csv", account, save: true), ImportApi.Choose("second.csv", account)]);

        Assert.Equal(["second.csv"], imported.Batches.Select(b => b.FileName));
        Assert.Equal((1, 2), (imported.ToReview, imported.AlreadyImported));
        Assert.Equal(["second.csv", "first.csv"], (await api.BatchesAsync(account)).Select(b => b.FileName));
        Assert.Equal(ImportFileStatus.Ready, (await api.PreviewAsync(One(first, "next.csv"))).Files.Single().Status);
    }

    [Fact]
    public async Task R39_Files_imported_together_count_against_each_other()
    {
        var (api, account, header) = await ArrangeAsync();
        var file = ImportApi.File(header, "2/4/2041,COFFEE,-4.00,a");

        var imported = await api.ImportAsync([("one.csv", file), ("two.csv", file)], [ImportApi.Choose("one.csv", account), ImportApi.Choose("two.csv", account)]);

        Assert.Equal((1, 1), (imported.ToReview, imported.AlreadyImported));
    }

    [Fact]
    public async Task R39_The_same_file_imported_several_times_at_once_comes_in_once()
    {
        var (api, account, header) = await ArrangeAsync();
        var file = ImportApi.File(header, "1/28/2041,TWICE AT ONCE,-45.20,a");

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => api.ImportAsync(One(file), [ImportApi.Choose(Name, account)])));

        Assert.Equal((1, 3), (answers.Sum(a => a.ToReview), answers.Sum(a => a.AlreadyImported)));
        Assert.Single(await TransactionsAsync(account));
    }

    [Fact]
    public async Task R32_Imported_rows_count_in_no_total()
    {
        var (api, account, header) = await ArrangeAsync();
        var day = new DateOnly(2041, 3, 1);
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account, -10.00m, date: day));
        var before = (await api.BalancesAsync(day)).Accounts.Single(a => a.AccountId == account).Balance;

        await api.ImportAsync(One(ImportApi.File(header, "3/1/2041,COFFEE,-4.00,a")), [ImportApi.Choose(Name, account)]);

        Assert.Equal(before, (await api.BalancesAsync(day)).Accounts.Single(a => a.AccountId == account).Balance);
        Assert.Single(await api.TransactionsAsync(account), t => t.Date == day);
        Assert.Contains(await TransactionsAsync(account), t => t.IsWaiting);
    }

    [Fact]
    public async Task Rows_go_in_oldest_day_first_and_in_reverse_file_order_within_a_day()
    {
        var (api, account, header) = await ArrangeAsync();
        var file = ImportApi.File(header, "3/6/2041,NEWEST ON TOP,-1.00,a", "3/5/2041,SECOND,-2.00,b", "3/5/2041,FIRST,-3.00,c");

        await api.ImportAsync(One(file), [ImportApi.Choose(Name, account)]);

        var records = await RecordsAsync(account);
        var byId = (await TransactionsAsync(account)).ToDictionary(t => t.Id);
        var placed = records.OrderBy(r => byId[r.TransactionId!.Value].Date).ThenBy(r => byId[r.TransactionId!.Value].DayOrder).Select(r => r.Description);
        Assert.Equal(["FIRST", "SECOND", "NEWEST ON TOP"], placed);
    }

    [Fact]
    public async Task The_bank_category_is_kept_on_the_record()
    {
        var (api, account, _) = await ArrangeAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var file = ImportApi.File($"Date,Description,Category,Amount,Ref {tag}",
            "5/1/2041,COFFEE,Food & Drink,-4.00,a", "5/2/2041,TIP,,-1.00,b", "5/3/2041,LONG," + new string('x', 150) + ",-2.00,c");
        var mapping = new MappingInput(Name, account,
            [ColumnRole.Date, ColumnRole.Description, ColumnRole.Category, ColumnRole.Amount, ColumnRole.Ignore], false, "M/d/yyyy");

        await api.ImportAsync(One(file), [mapping]);

        var records = await RecordsAsync(account);
        Assert.Equal(["Food & Drink", null, new string('x', 100)], records.Select(r => r.BankCategory));
    }

    [Fact]
    public async Task The_imports_list_shows_files_newest_first_with_what_each_added()
    {
        var (api, account, header) = await ArrangeAsync();
        await api.ImportAsync(One(ImportApi.File(header, "4/1/2041,COFFEE,-4.00,a"), "first.csv"), [ImportApi.Choose("first.csv", account)]);
        await api.ImportAsync(One(ImportApi.File(header, "4/1/2041,COFFEE,-4.00,a", "4/2/2041,TEA,-3.00,b"), "second.csv"), [ImportApi.Choose("second.csv", account)]);

        var list = await api.BatchesAsync(account);

        Assert.Equal([("second.csv", 1), ("first.csv", 1)], list.Select(b => (b.FileName, b.Added)));
        Assert.True(list[0].ImportedAt >= list[1].ImportedAt);
    }

    [Fact]
    public async Task R41_Undo_removes_the_batch_transactions_even_after_edits()
    {
        var (api, account, header) = await ArrangeAsync();
        await api.ImportAsync(One(ImportApi.File(header, "5/1/2041,COFFEE,-4.00,a", "5/2/2041,TEA,-3.00,b")), [ImportApi.Choose(Name, account)]);
        var batch = (await api.BatchesAsync(account)).Single();
        await using (var db = fixture.CreateDb())
            await db.Database.ExecuteSqlRawAsync("UPDATE \"Transactions\" SET \"Notes\" = 'edited later' WHERE \"AccountId\" = {0}", account);

        var response = await api.SendAsync(HttpMethod.Post, $"/api/imports/{batch.Id}/undo");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.All(await TransactionsAsync(account), t => Assert.NotNull(t.DeletedAt));
        Assert.Empty(await api.BatchesAsync(account));
        Assert.Equal(HttpStatusCode.BadRequest, (await api.SendAsync(HttpMethod.Post, $"/api/imports/{batch.Id}/undo")).StatusCode);
    }

    [Fact]
    public async Task R41_An_undone_file_can_be_imported_again()
    {
        var (api, account, header) = await ArrangeAsync();
        var file = ImportApi.File(header, "5/3/2041,COFFEE,-4.00,a");
        await api.ImportAsync(One(file), [ImportApi.Choose(Name, account)]);
        await api.SendAsync(HttpMethod.Post, $"/api/imports/{(await api.BatchesAsync(account)).Single().Id}/undo");

        var preview = (await api.PreviewAsync(One(file), [ImportApi.Choose(Name, account)])).Files.Single();
        Assert.Null(preview.Rows!.Single().Tag);

        var imported = await api.ImportAsync(One(file), [ImportApi.Choose(Name, account)]);
        Assert.Equal((1, 0), (imported.ToReview, imported.AlreadyImported));
        Assert.Single(await api.BatchesAsync(account));
    }

    [Fact]
    public async Task R41_An_undone_file_comes_back_unless_its_rows_were_imported_again()
    {
        var (api, account, header) = await ArrangeAsync();
        var file = ImportApi.File(header, "5/4/2041,COFFEE,-4.00,a");
        await api.ImportAsync(One(file), [ImportApi.Choose(Name, account)]);
        var first = (await api.BatchesAsync(account)).Single();
        await api.SendAsync(HttpMethod.Post, $"/api/imports/{first.Id}/undo");
        await api.ImportAsync(One(file), [ImportApi.Choose(Name, account)]);
        var second = (await api.BatchesAsync(account)).Single();

        var refused = await api.SendAsync(HttpMethod.Post, $"/api/imports/{first.Id}/restore");
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var problem = (await refused.Content.ReadFromJsonAsync<ValidationProblemDetails>(LedgerApi.Json))!;
        Assert.Equal("These rows were imported again", problem.Errors["id"].Single());

        await api.SendAsync(HttpMethod.Post, $"/api/imports/{second.Id}/undo");
        var restored = await api.SendAsync(HttpMethod.Post, $"/api/imports/{first.Id}/restore");
        Assert.Equal(HttpStatusCode.NoContent, restored.StatusCode);
        Assert.Equal([first.Id], (await api.BatchesAsync(account)).Select(b => b.Id));
        var live = (await TransactionsAsync(account)).Where(t => t.DeletedAt is null).ToList();
        Assert.Single(live);
        Assert.True(live[0].IsWaiting);
    }

    [Fact]
    public async Task A_multi_file_import_is_all_or_nothing_when_one_file_is_bad()
    {
        var (api, account, header) = await ArrangeAsync();
        var good = ImportApi.File(header, "6/1/2041,COFFEE,-4.00,a");
        var bad = ImportApi.File(header, "6/2/2041,TEA,not money,b");
        var choices = new[] { ImportApi.Choose("good.csv", account), ImportApi.Choose("bad.csv", account) };

        var response = await api.PostFilesAsync("/api/imports", [("good.csv", good), ("bad.csv", bad)], choices);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(LedgerApi.Json))!;
        Assert.StartsWith("bad.csv: Line 2:", problem.Errors["files"].Single());
        Assert.Empty(await api.BatchesAsync(account));
        Assert.Empty(await TransactionsAsync(account));
    }

    [Fact]
    public async Task A_file_without_chosen_columns_needs_columns_and_cannot_be_imported()
    {
        var (api, account, header) = await ArrangeAsync();
        var file = ImportApi.File(header, "6/3/2041,COFFEE,-4.00,a");

        var preview = (await api.PreviewAsync(One(file))).Files.Single();

        Assert.Equal(ImportFileStatus.NeedsColumns, preview.Status);
        Assert.Equal([ColumnRole.Date, ColumnRole.Description, ColumnRole.Amount, ColumnRole.Ignore], preview.Columns!.Mapping.Roles);
        Assert.Equal(header.Split(','), preview.Columns.Header);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PostFilesAsync("/api/imports", One(file))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await api.PostFilesAsync("/api/imports", One(file), [ImportApi.Choose(Name, account) with { Roles = [ColumnRole.Date, ColumnRole.Ignore, ColumnRole.Amount, ColumnRole.Ignore] }])).StatusCode);
    }

    [Fact]
    public async Task A_saved_format_makes_the_next_file_with_that_header_ready_and_forget_and_restore_toggle_it()
    {
        var (api, account, header) = await ArrangeAsync();
        var file = ImportApi.File(header, "6/4/2041,COFFEE,-4.00,a");
        var other = ImportApi.File(header, "6/5/2041,TEA,-3.00,b");
        await api.ImportAsync(One(file), [ImportApi.Choose(Name, account, save: true)]);

        var ready = (await api.PreviewAsync(One(other, "next.csv"))).Files.Single();
        Assert.Equal((ImportFileStatus.Ready, account), (ready.Status, ready.AccountId));
        Assert.Contains((await api.GetFromJsonAsync<List<FinanceTracker.Api.Modules.Ingestion.Features.ImportFormats.ImportFormatResponse>>("/api/import-formats", LedgerApi.Json))!,
            f => f.AccountId == account);

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Delete, $"/api/accounts/{account}/import-format")).StatusCode);
        Assert.Equal(ImportFileStatus.NeedsColumns, (await api.PreviewAsync(One(other, "next.csv"))).Files.Single().Status);

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/accounts/{account}/import-format/restore")).StatusCode);
        Assert.Equal(ImportFileStatus.Ready, (await api.PreviewAsync(One(other, "next.csv"))).Files.Single().Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.SendAsync(HttpMethod.Post, $"/api/accounts/{account}/import-format/restore")).StatusCode);
    }

    [Fact]
    public async Task Saving_a_format_replaces_the_account_s_earlier_one()
    {
        var (api, account, header) = await ArrangeAsync();
        var newer = ImportApi.Header(Guid.NewGuid().ToString("N")[..8]);
        await api.ImportAsync(One(ImportApi.File(header, "6/6/2041,COFFEE,-4.00,a")), [ImportApi.Choose(Name, account, save: true)]);
        await api.ImportAsync(One(ImportApi.File(newer, "6/7/2041,TEA,-3.00,b")), [ImportApi.Choose(Name, account, save: true)]);

        Assert.Equal(ImportFileStatus.NeedsColumns, (await api.PreviewAsync(One(ImportApi.File(header, "6/8/2041,X,-1.00,c")))).Files.Single().Status);
        Assert.Equal(ImportFileStatus.Ready, (await api.PreviewAsync(One(ImportApi.File(newer, "6/8/2041,X,-1.00,c")))).Files.Single().Status);
    }

    [Fact]
    public async Task A_header_saved_for_two_accounts_needs_columns()
    {
        var (api, first, header) = await ArrangeAsync();
        var second = (await api.CreateAccountAsync()).Id;
        await api.ImportAsync(One(ImportApi.File(header, "6/9/2041,COFFEE,-4.00,a")), [ImportApi.Choose(Name, first, save: true)]);
        await api.ImportAsync(One(ImportApi.File(header, "6/9/2041,COFFEE,-4.00,a")), [ImportApi.Choose(Name, second, save: true)]);

        var preview = (await api.PreviewAsync(One(ImportApi.File(header, "6/10/2041,TEA,-3.00,b")))).Files.Single();

        Assert.Equal(ImportFileStatus.NeedsColumns, preview.Status);
    }

    [Fact]
    public async Task A_file_ready_for_one_account_can_go_to_another_with_the_columns_it_came_with()
    {
        var (api, first, header) = await ArrangeAsync();
        var second = (await api.CreateAccountAsync()).Id;
        await api.ImportAsync(One(ImportApi.File(header, "6/11/2041,COFFEE,-4.00,a")), [ImportApi.Choose(Name, first, save: true)]);
        var file = One(ImportApi.File(header, "6/12/2041,TEA,-3.00,b"));

        var ready = (await api.PreviewAsync(file)).Files.Single();
        Assert.Equal((ImportFileStatus.Ready, first), (ready.Status, ready.AccountId));
        var columns = ready.Columns!.Mapping;
        MappingInput[] moved = [new(Name, second, columns.Roles, columns.PurchasesPositive, columns.DateLayout, SaveFormat: true)];

        Assert.Equal(second, (await api.PreviewAsync(file, moved)).Files.Single().AccountId);
        Assert.Equal(second, (await api.ImportAsync(file, moved)).Batches.Single().AccountId);
        Assert.Single(await TransactionsAsync(first));
        Assert.Single(await TransactionsAsync(second));
        Assert.Equal(ImportFileStatus.NeedsColumns, (await api.PreviewAsync(file)).Files.Single().Status);
    }

    [Fact]
    public async Task Eleven_files_are_refused()
    {
        var (api, _, header) = await ArrangeAsync();
        var files = Enumerable.Range(1, 11).Select(i => ($"f{i}.csv", ImportApi.File(header, "7/1/2041,COFFEE,-4.00,a"))).ToList();

        var response = await api.PostFilesAsync("/api/imports/preview", files);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PostFilesAsync("/api/imports/preview", [])).StatusCode);
    }

    [Fact]
    public async Task A_file_over_5_MB_is_an_error_for_that_file_only()
    {
        var (api, account, header) = await ArrangeAsync();
        var big = ImportApi.File(header, "7/2/2041,COFFEE,-4.00,a") + new string('x', 5 * 1024 * 1024);
        var small = ImportApi.File(header, "7/2/2041,COFFEE,-4.00,a");

        var preview = await api.PreviewAsync([("big.csv", big), ("small.csv", small)], [ImportApi.Choose("small.csv", account)]);

        Assert.Equal([ImportFileStatus.Error, ImportFileStatus.Ready], preview.Files.Select(f => f.Status));
        Assert.Equal("The file is bigger than 5 MB", preview.Files[0].Error);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await api.PostFilesAsync("/api/imports", [("big.csv", big), ("small.csv", small)], [ImportApi.Choose("big.csv", account), ImportApi.Choose("small.csv", account)])).StatusCode);
    }

    [Fact]
    public async Task The_accounts_to_choose_from_leave_out_balance_tracked_and_archived_ones()
    {
        var (api, _, header) = await ArrangeAsync();
        var tracked = await api.CreateAccountAsync(LedgerApi.NewAccount(trackedBy: TrackedBy.Balance));
        var archived = await api.CreateAccountAsync();
        await api.SendOkAsync<object>(HttpMethod.Post, $"/api/accounts/{archived.Id}/archive");
        var active = await api.CreateAccountAsync();

        var preview = await api.PreviewAsync(One(ImportApi.File(header, "7/3/2041,COFFEE,-4.00,a")));

        Assert.Contains(preview.Accounts, a => a.Id == active.Id);
        Assert.DoesNotContain(preview.Accounts, a => a.Id == tracked.Id || a.Id == archived.Id);
        var refused = await api.PostFilesAsync("/api/imports", One(ImportApi.File(header, "7/3/2041,COFFEE,-4.00,a")), [ImportApi.Choose(Name, tracked.Id)]);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Fact]
    public async Task A_file_with_only_a_header_or_nothing_in_it_is_an_error()
    {
        var (api, account, header) = await ArrangeAsync();

        var preview = await api.PreviewAsync([("empty.csv", ""), ("header.csv", header + "\r\n")], [ImportApi.Choose("header.csv", account)]);

        Assert.All(preview.Files, f => Assert.Equal(ImportFileStatus.Error, f.Status));
    }
}
