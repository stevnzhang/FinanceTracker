using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using FinanceTracker.Tests.Platform;
using FinanceTracker.Tests.Reporting;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Ledger;

public class LedgerImportsTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static ImportedLine Line(DateOnly date, decimal amount) => new(Guid.NewGuid(), date, amount);

    private async Task AddAsync(Guid accountId, params ImportedLine[] lines)
    {
        await using var db = fixture.CreateDb();
        await new LedgerImports(db).AddWaitingAsync(accountId, lines, default);
        await db.SaveChangesAsync();
    }

    private async Task<List<Transaction>> DayAsync(DateOnly day, Guid accountId)
    {
        await using var db = fixture.CreateDb();
        return (await db.Set<Transaction>().IgnoreQueryFilters().Include(t => t.AllLines).Where(t => t.Date == day && t.AccountId == accountId).ToListAsync())
            .OrderBy(t => t.DayOrder).ThenBy(t => t.CreatedAt).ToList();
    }

    [Fact]
    public async Task R32_Imports_are_added_waiting_with_one_uncategorized_line_at_the_end_of_their_day_in_the_order_given()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var day = new DateOnly(2041, 3, 1);
        var own = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: day));
        var (a, b, c) = (Line(day, -10.00m), Line(day.AddDays(1), -20.00m), Line(day, -30.00m));

        await AddAsync(account.Id, a, b, c);

        var first = await DayAsync(day, account.Id);
        Assert.Equal([own.Id, a.TransactionId, c.TransactionId], first.Select(t => t.Id));
        Assert.Equal([false, true, true], first.Select(t => t.IsWaiting));
        var waiting = first[1];
        var line = Assert.Single(waiting.Lines);
        Assert.Equal((null, -10.00m, null), (line.CategoryId, line.Amount, waiting.PayeeId));
        Assert.Equal(first.Select(t => t.DayOrder).Distinct().Count(), first.Count);
    }

    [Fact]
    public async Task R32_Waiting_imports_count_in_no_balance_total_list_or_search_and_have_no_page_of_their_own()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var day = new DateOnly(2042, 5, 1);
        var own = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -12.00m, date: day));
        var import = Line(day, -30.00m);
        await AddAsync(account.Id, import);

        var summary = await api.SummaryAsync(day, day);
        Assert.Equal((12.00m, 12.00m), (summary.Spending, summary.FlexibleSpending));
        Assert.DoesNotContain(summary.SpendingByCategory, c => c.CategoryId is null);
        var balance = (await api.BalancesAsync(day)).Accounts.Single(x => x.AccountId == account.Id).Balance;
        Assert.Equal(-12.00m, balance);

        Assert.Equal([own.Id], (await api.TransactionsAsync(account.Id)).Where(t => t.Date == day).Select(t => t.Id));
        var query = $"accountId={account.Id}&from=2042-01-01&to=2042-12-31";
        var page = (await api.GetFromJsonAsync<TransactionPage>($"/api/transactions/search?{query}", LedgerApi.Json))!;
        Assert.Equal([own.Id], page.Items.Select(t => t.Id));
        var totals = (await api.GetFromJsonAsync<TransactionTotals>($"/api/transactions/search/totals?{query}", LedgerApi.Json))!;
        Assert.Equal((1, 12.00m), (totals.Count, totals.Spent));
        var byAmount = (await api.GetFromJsonAsync<TransactionPage>($"/api/transactions/search?{query}&q=30", LedgerApi.Json))!;
        Assert.Empty(byAmount.Items);

        var url = $"/api/transactions/{import.TransactionId}";
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync(url + "/history")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(HttpMethod.Put, url, own.ToUpdate())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(HttpMethod.Delete, url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(HttpMethod.Post, url + "/restore")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(HttpMethod.Post, url + "/move", new { beforeId = (Guid?)null, afterId = (Guid?)null, date = day })).StatusCode);
    }

    [Fact]
    public async Task R41_Removing_imports_deletes_them_with_their_lines_even_if_edited_and_skips_ones_already_removed()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var day = new DateOnly(2043, 2, 1);
        var (a, b) = (Line(day, -10.00m), Line(day, -20.00m));
        await AddAsync(account.Id, a, b);
        await using (var db = fixture.CreateDb())
        {
            await db.Database.ExecuteSqlAsync($"""UPDATE "Transactions" SET "Notes" = 'edited', "IsWaiting" = false WHERE "Id" = {a.TransactionId}""");
            await db.Database.ExecuteSqlAsync($"""UPDATE "TransactionLines" SET "CategoryId" = {LedgerApi.MiscCategoryId} WHERE "TransactionId" = {a.TransactionId}""");
        }

        await using (var db = fixture.CreateDb())
        {
            var imports = new LedgerImports(db);
            await imports.RemoveImportedAsync([a.TransactionId, b.TransactionId], DateTimeOffset.UtcNow, default);
            await db.SaveChangesAsync();
        }
        await using (var db = fixture.CreateDb())
        {
            await new LedgerImports(db).RemoveImportedAsync([a.TransactionId, b.TransactionId], DateTimeOffset.UtcNow, default);
            await db.SaveChangesAsync();
        }

        var removed = await DayAsync(day, account.Id);
        Assert.All(removed, t => Assert.NotNull(t.DeletedAt));
        Assert.All(removed.SelectMany(t => t.AllLines), l => Assert.NotNull(l.DeletedAt));
        Assert.Equal(0m, (await api.BalancesAsync(day)).Accounts.Single(x => x.AccountId == account.Id).Balance);
        Assert.DoesNotContain(await api.TransactionsAsync(account.Id), t => t.Date == day);
    }

    [Fact]
    public async Task R41_Restoring_imports_puts_them_back_in_their_place_in_the_day()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var day = new DateOnly(2044, 7, 1);
        var first = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -1.00m, date: day));
        var (a, b) = (Line(day, -10.00m), Line(day, -20.00m));
        await AddAsync(account.Id, a, b);
        var last = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -3.00m, date: day));
        var c = Line(day, -30.00m);
        await AddAsync(account.Id, c);
        var removedAt = new DateTimeOffset(2044, 7, 2, 12, 0, 0, TimeSpan.Zero);
        await using (var db = fixture.CreateDb())
        {
            await new LedgerImports(db).RemoveImportedAsync([c.TransactionId], removedAt.AddHours(-1), default);
            await db.SaveChangesAsync();
        }
        await using (var db = fixture.CreateDb())
        {
            await new LedgerImports(db).RemoveImportedAsync([a.TransactionId, b.TransactionId, c.TransactionId], removedAt, default);
            await db.SaveChangesAsync();
        }

        await using (var db = fixture.CreateDb())
        {
            await new LedgerImports(db).RestoreImportedAsync([a.TransactionId, b.TransactionId, c.TransactionId], removedAt, default);
            await db.SaveChangesAsync();
        }

        var restored = (await DayAsync(day, account.Id)).Where(t => t.DeletedAt is null).ToList();
        Assert.Equal([first.Id, a.TransactionId, b.TransactionId, last.Id], restored.Select(t => t.Id));
        Assert.NotNull((await DayAsync(day, account.Id)).Single(t => t.Id == c.TransactionId).DeletedAt);
        Assert.All(restored, t => Assert.Null(t.DeletedAt));
        Assert.All(restored.SelectMany(t => t.Lines), l => Assert.Null(l.DeletedAt));
        Assert.Equal([first.Id, last.Id], (await api.TransactionsAsync(account.Id)).Where(t => t.Date == day).Select(t => t.Id));
    }

    [Fact]
    public async Task R32_Only_active_accounts_tracked_by_transactions_can_be_imported_into()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync();
        var retirement = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("401k"), trackedBy: TrackedBy.Balance));
        var old = await api.CreateAccountAsync();
        await api.SendAsync(HttpMethod.Post, $"/api/accounts/{old.Id}/archive");

        await using var db = fixture.CreateDb();
        var imports = new LedgerImports(db);

        Assert.Equal(new ImportTarget(checking.Id, checking.Name, true), await imports.FindTargetAsync(checking.Id, default));
        Assert.False((await imports.FindTargetAsync(retirement.Id, default))!.CanImport);
        Assert.False((await imports.FindTargetAsync(old.Id, default))!.CanImport);
        Assert.Null(await imports.FindTargetAsync(Guid.NewGuid(), default));
        var listed = (await imports.ListTargetsAsync(default)).Select(t => t.Id).ToList();
        Assert.Contains(checking.Id, listed);
        Assert.DoesNotContain(retirement.Id, listed);
        Assert.DoesNotContain(old.Id, listed);
        await Assert.ThrowsAsync<LedgerRuleException>(() => imports.AddWaitingAsync(old.Id, [Line(new DateOnly(2045, 1, 1), -1.00m)], default));
        await Assert.ThrowsAsync<LedgerRuleException>(() => imports.AddWaitingAsync(checking.Id, [Line(new DateOnly(2045, 1, 1), -1.005m)], default));
    }

    [Fact]
    public async Task R32_An_import_row_never_shares_a_place_with_an_entry_a_merge_just_moved_onto_its_day()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var food = await api.CreateCategoryAsync();
        var day = new DateOnly(2046, 2, 3);
        var entry = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -5.00m, food.Id, day.AddDays(-2)));
        var line = Line(day, -7.00m);

        await using (var db = fixture.CreateDb())
        {
            await new LedgerMerges(db).MergeAsync(entry.Id, day, -5.00m, "CAFE", default);
            await new LedgerImports(db).AddWaitingAsync(account.Id, [line], default);
            await db.SaveChangesAsync();
        }

        var placed = await DayAsync(day, account.Id);
        Assert.Equal([entry.Id, line.TransactionId], placed.Select(t => t.Id));
        Assert.Equal(2, placed.Select(t => t.DayOrder).Distinct().Count());
    }
}
