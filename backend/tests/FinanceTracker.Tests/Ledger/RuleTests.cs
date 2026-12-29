using System.Net;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Api.Modules.Ledger.Features.ManageRules;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.TransactionHistory;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Tests.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Ledger;

public class RuleTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static DateOnly Day(int day) => new(2027, 1, day);

    private static RuleRequest Rule(
        string? name, Guid? category = null, string? payee = null, IgnoredFrom ignore = IgnoredFrom.None,
        decimal? amount = null, Guid? account = null, DateOnly? after = null, NameMatch match = NameMatch.Contains,
        AmountMatch compare = AmountMatch.Equal, decimal? to = null, MoneyDirection direction = MoneyDirection.Any) =>
        new(name, amount, account, after, category, payee, ignore, match, compare, to, direction);

    private static Task<RulePreview> PreviewAsync(HttpClient api, RuleRequest rule) =>
        api.SendOkAsync<RulePreview>(HttpMethod.Get, PreviewUrl(rule));

    // What was left empty stays out of the address
    private static string PreviewUrl(RuleRequest r) =>
        $"/api/rules/preview?ignore={r.Ignore}&nameMatch={r.NameMatch}&amountMatch={r.AmountMatch}&direction={r.Direction}"
        + (r.Keyword is { } keyword ? "&keyword=" + Uri.EscapeDataString(keyword) : "")
        + (r.AmountTo is { } to ? FormattableString.Invariant($"&amountTo={to}") : "")
        + (r.Amount is { } amount ? FormattableString.Invariant($"&amount={amount}") : "")
        + (r.AccountId is { } account ? $"&accountId={account}" : "")
        + (r.After is { } after ? FormattableString.Invariant($"&after={after:yyyy-MM-dd}") : "")
        + (r.CategoryId is { } category ? $"&categoryId={category}" : "")
        + (r.PayeeName is { } payee ? "&payeeName=" + Uri.EscapeDataString(payee) : "");

    private static Task<RuleResponse> SaveAsync(HttpClient api, RuleRequest rule) =>
        api.SendOkAsync<RuleResponse>(HttpMethod.Post, "/api/rules", new CreateRuleRequest(Guid.NewGuid(), rule));

    private static async Task<TransactionResponse> EntryAsync(
        HttpClient api, Guid account, Guid payee, decimal amount, int day = 10, Guid? category = null) =>
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account, amount, category, Day(day)) with { PayeeId = payee });

    private static async Task<TransactionResponse> GetAsync(HttpClient api, Guid id) =>
        await api.SendOkAsync<TransactionResponse>(HttpMethod.Get, $"/api/transactions/{id}");

    private static async Task<PayeeResponse> PayeeAsync(HttpClient api, string name) =>
        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, "/api/payees", new CreatePayeeRequest(Guid.NewGuid(), name, null));

    [Fact]
    public async Task R61_Every_condition_must_hold_and_the_name_is_plain_text_ignoring_case()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (first, second) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var tag = Guid.NewGuid().ToString("N")[..8];
        var (percent, plain) = (await PayeeAsync(api, $"100% {tag}_Cafe"), await PayeeAsync(api, $"100 {tag} Cafe"));
        await EntryAsync(api, first.Id, percent.Id, -12.00m, day: 10);
        await EntryAsync(api, second.Id, percent.Id, 12.00m, day: 11);
        await EntryAsync(api, first.Id, plain.Id, -7.50m, day: 12);
        async Task<int> Count(RuleRequest rule) => (await PreviewAsync(api, rule)).Matches;

        Assert.Equal(3, await Count(Rule(tag.ToUpperInvariant())));
        Assert.Equal(2, await Count(Rule($"{tag}_c")));
        Assert.Equal(2, await Count(Rule($"100% {tag}")));
        Assert.Equal(2, await Count(Rule(tag, amount: 12.00m)));
        Assert.Equal(2, await Count(Rule(tag, amount: -12.00m)));
        Assert.Equal(2, await Count(Rule(tag, account: first.Id)));
        Assert.Equal(1, await Count(Rule(tag, after: Day(11))));
        Assert.Equal(1, await Count(Rule(tag, amount: 12.00m, account: first.Id, after: Day(9))));
        await api.SendRefusedAsync(HttpMethod.Get, PreviewUrl(Rule("  ")), null!, "keyword");
        await api.SendRefusedAsync(HttpMethod.Get, PreviewUrl(Rule(tag, amount: 1.005m)), null!, "amount");
    }

    [Fact]
    public async Task R61_Exact_names_amount_ranges_and_direction_match_past_and_arriving_charges_alike()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var account = await api.CreateAccountAsync();
        var (cafe, market) = (await PayeeAsync(api, "Cafe"), await PayeeAsync(api, "Cafe Market"));
        var misc = (await api.CategoryAsync("Misc")).Id;
        (string Name, decimal Amount)[] charges = [("Cafe", -10.00m), ("Cafe", 20.00m), ("Cafe Market", -20.00m), ("Cafe Market", -30.00m)];
        foreach (var (name, amount) in charges)
            await EntryAsync(api, account.Id, name == "Cafe" ? cafe.Id : market.Id, amount, category: misc);

        async Task Expect(int expected, RuleRequest request)
        {
            var rule = CategorizationRule.Create(Guid.NewGuid());
            request.ApplyTo(rule);
            Assert.Equal(expected, (await PreviewAsync(api, request)).Matches);
            Assert.Equal(expected, charges.Count(c => rule.Matches(null, c.Name, c.Amount, account.Id, Day(10))));
        }

        await Expect(4, Rule("cafe"));
        await Expect(2, Rule(" cafe ", match: NameMatch.Exactly));
        await Expect(2, Rule(null, amount: 20.00m));
        await Expect(3, Rule(null, amount: 10.00m, compare: AmountMatch.Between, to: 20.00m));
        await Expect(1, Rule(null, amount: 20.00m, compare: AmountMatch.Less));
        await Expect(1, Rule(null, amount: 20.00m, compare: AmountMatch.Greater));
        await Expect(1, Rule("cafe", direction: MoneyDirection.In));
        await Expect(1, Rule(null, amount: 20.00m, direction: MoneyDirection.Out));

        await api.SendRefusedAsync(HttpMethod.Get, PreviewUrl(Rule(null, account: account.Id, direction: MoneyDirection.In)), null!, "keyword");
        await api.SendRefusedAsync(HttpMethod.Get, PreviewUrl(Rule(null, amount: 20.00m, compare: AmountMatch.Between)), null!, "amountTo");
        await api.SendRefusedAsync(HttpMethod.Get, PreviewUrl(Rule(null, amount: 20.00m, compare: AmountMatch.Between, to: 10.00m)), null!, "amountTo");

        var saved = await SaveAsync(api, Rule(null, amount: 10.00m, compare: AmountMatch.Between, to: 20.00m, direction: MoneyDirection.Out, ignore: IgnoredFrom.Budget));
        Assert.Equal((null, 10.00m, AmountMatch.Between, 20.00m, MoneyDirection.Out),
            (saved.Keyword, saved.Amount, saved.AmountMatch, saved.AmountTo, saved.Direction));
    }

    [Fact]
    public async Task R61_Transfers_opening_balances_and_adjustments_never_match()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var tag = "Shop";
        var from = await api.CreateAccountAsync(LedgerApi.NewAccount(openingBalance: 100.00m));
        var to = await api.CreateAccountAsync();
        await api.CreateTransferAsync(from.Id, to.Id, 25.00m, Day(5));
        var misc = (await api.CategoryAsync("Misc")).Id;
        var payee = await PayeeAsync(api, tag);
        var entry = await EntryAsync(api, from.Id, payee.Id, -25.00m, category: misc);
        // Neither has a payee, so give each a bank name the rule would find
        await using (var db = fixture.CreateDb(app.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default")))
            await db.Database.ExecuteSqlAsync($"""UPDATE "Transactions" SET "BankName" = 'SHOP' """);

        var preview = await PreviewAsync(api, Rule(tag, amount: 25.00m));
        var opening = await PreviewAsync(api, Rule(tag, amount: 100.00m));

        Assert.Equal(entry.Id, Assert.Single(preview.First).Id);
        Assert.Equal((1, 0), (preview.Matches, opening.Matches));
    }

    [Fact]
    public async Task R62_A_rule_sets_something_and_a_split_keeps_its_lines()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var shop = await api.CreatePayeeAsync();
        var (groceries, fun) = ((await api.CategoryAsync("Groceries")).Id, (await api.CreateCategoryAsync()).Id);
        var split = await api.CreateTransactionAsync(
            new(Guid.NewGuid(), account.Id, Day(10), -30.00m, shop.Id, null, null, null, [new(groceries, -20.00m), new(fun, -10.00m)]));
        await api.SendRefusedAsync(HttpMethod.Post, "/api/rules", new CreateRuleRequest(Guid.NewGuid(), Rule(shop.Name)), "categoryId");
        Assert.Equal((1, 0), await CountsAsync(api, Rule(shop.Name, category: fun)));
        var renamed = LedgerApi.Unique("Market");

        var rule = Rule(shop.Name, category: fun, payee: renamed, ignore: IgnoredFrom.Budget);
        Assert.Equal((1, 1), await CountsAsync(api, rule));
        var saved = await SaveAsync(api, rule);

        var after = await GetAsync(api, split.Id);
        Assert.Equal([(groceries, -20.00m), (fun, -10.00m)], after.Lines.Select(l => (l.CategoryId!.Value, l.Amount)));
        Assert.Equal((saved.PayeeId, IgnoredFrom.Budget), (after.PayeeId, after.Ignored));
        Assert.Equal(renamed, saved.PayeeName);
    }

    private static async Task<(int, int)> CountsAsync(HttpClient api, RuleRequest rule)
    {
        var preview = await PreviewAsync(api, rule);
        return (preview.Matches, preview.Changes);
    }

    [Fact]
    public async Task R63_Saving_changes_every_past_match_at_once_and_deleting_leaves_them()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var shop = await api.CreatePayeeAsync();
        var (misc, groceries) = (LedgerApi.MiscCategoryId, (await api.CategoryAsync("Groceries")).Id);
        var first = await EntryAsync(api, account.Id, shop.Id, -5.00m);
        var second = await EntryAsync(api, account.Id, shop.Id, -6.00m);
        var already = await EntryAsync(api, account.Id, shop.Id, -7.00m, category: groceries);
        await api.SendRefusedAsync(HttpMethod.Post, "/api/rules",
            new CreateRuleRequest(Guid.NewGuid(), Rule(LedgerApi.Unique("Nobody"), category: groceries)), "keyword");

        var rule = Rule(shop.Name, category: groceries);
        Assert.Equal((3, 2), await CountsAsync(api, rule));
        Assert.Equal(misc, (await GetAsync(api, first.Id)).Lines.Single().CategoryId);
        var saved = await SaveAsync(api, rule);

        foreach (var id in new[] { first.Id, second.Id, already.Id })
        {
            var changed = await GetAsync(api, id);
            Assert.Equal((groceries, ReviewStatus.Reviewed), (changed.Lines.Single().CategoryId!.Value, changed.Review));
        }
        Assert.Equal((3, 0), await CountsAsync(api, rule));
        var history = await api.SendOkAsync<List<HistoryEntry>>(HttpMethod.Get, $"/api/transactions/{first.Id}/history");
        Assert.Equal("Rule", history[0].Source);
        var payee = (await api.PayeesAsync()).Single(p => p.Id == shop.Id);
        Assert.Equal(((Guid?)null, 0), (payee.DefaultCategoryId, payee.BankNames.Count));

        // An edited rule changes every match again
        var edited = await api.SendOkAsync<RuleResponse>(HttpMethod.Put, $"/api/rules/{saved.Id}", Rule(shop.Name, ignore: IgnoredFrom.Everything));
        Assert.Null(edited.CategoryId);
        Assert.Equal(IgnoredFrom.Everything, (await GetAsync(api, first.Id)).Ignored);

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Delete, $"/api/rules/{saved.Id}")).StatusCode);
        Assert.Equal((groceries, IgnoredFrom.Everything), ((await GetAsync(api, first.Id)).Lines.Single().CategoryId!.Value, (await GetAsync(api, first.Id)).Ignored));
        Assert.DoesNotContain(await api.SendOkAsync<List<RuleResponse>>(HttpMethod.Get, "/api/rules"), r => r.Id == saved.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/rules/{saved.Id}/restore")).StatusCode);
        Assert.Contains(await api.SendOkAsync<List<RuleResponse>>(HttpMethod.Get, "/api/rules"), r => r.Id == saved.Id);
    }

    [Fact]
    public async Task R62_A_rule_follows_a_merge_and_an_archived_category_does_nothing()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (shop, other) = (await api.CreatePayeeAsync(), await api.CreatePayeeAsync());
        var (old, into) = (await api.CreateCategoryAsync(), await api.CreateCategoryAsync());
        var entry = await EntryAsync(api, account.Id, shop.Id, -5.00m);
        var saved = await SaveAsync(api, Rule(shop.Name, category: old.Id, payee: shop.Name));

        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{old.Id}/merge", new MergeCategoryRequest(into.Id));
        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{shop.Id}/merge", new MergePayeeRequest(other.Id));

        var moved = (await api.SendOkAsync<List<RuleResponse>>(HttpMethod.Get, "/api/rules")).Single(r => r.Id == saved.Id);
        Assert.Equal((into.Id, other.Id), (moved.CategoryId!.Value, moved.PayeeId!.Value));

        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{into.Id}/archive");
        await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{entry.Id}",
            (await GetAsync(api, entry.Id)).ToUpdate() with { Lines = [new(LedgerApi.MiscCategoryId, -5.00m)] });
        var preview = await PreviewAsync(api, Rule(other.Name, category: into.Id));
        Assert.Equal((1, 0), (preview.Matches, preview.Changes));
    }

    [Fact]
    public async Task R62_Ignore_is_saved_with_a_transaction_shown_in_its_history_and_filtered_on()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var entry = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -5.00m));
        var kept = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -6.00m));

        var ignored = await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{entry.Id}", entry.ToUpdate() with { Ignored = IgnoredFrom.Everything });
        // Leaving it out of an update keeps what was chosen
        var renoted = await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{entry.Id}", ignored.ToUpdate() with { Notes = "x" });

        Assert.Equal(IgnoredFrom.Everything, renoted.Ignored);
        var page = await api.SendOkAsync<TransactionPage>(HttpMethod.Get, $"/api/transactions/search?accountId={account.Id}&ignored=true");
        Assert.Equal(entry.Id, Assert.Single(page.Items).Id);
        var history = await api.SendOkAsync<List<HistoryEntry>>(HttpMethod.Get, $"/api/transactions/{entry.Id}/history");
        var change = Assert.Single(history[1].Changes);
        Assert.Equal((HistoryChangeKind.Ignored, "None", "Everything"), (change.Kind, change.From, change.To));
        Assert.Single(Assert.Single(history, h => h.Changes.Any(c => c.Kind == HistoryChangeKind.Added)).Changes);
        Assert.NotEqual(entry.Id, kept.Id);
    }
}
