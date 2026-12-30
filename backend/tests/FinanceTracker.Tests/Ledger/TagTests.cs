using System.Net;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageRules;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTags;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.TransactionHistory;
using FinanceTracker.Tests.Platform;

namespace FinanceTracker.Tests.Ledger;

public class TagTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static RuleRequest Rule(string name, Guid? category = null, params Guid[] tags) =>
        new(name, null, null, null, category, null, IgnoredFrom.None, TagIds: [.. tags]);

    private static Task<RuleResponse> SaveAsync(HttpClient api, RuleRequest rule) =>
        api.SendOkAsync<RuleResponse>(HttpMethod.Post, "/api/rules", new CreateRuleRequest(Guid.NewGuid(), rule));

    [Fact]
    public async Task R76_A_tag_has_a_short_unique_name_and_one_of_16_colors()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var name = "T" + Guid.NewGuid().ToString("N")[..8];
        var request = new CreateTagRequest(Guid.NewGuid(), $"  {name} ", 16);

        var created = await api.SendOkAsync<TagResponse>(HttpMethod.Post, "/api/tags", request);
        var again = await api.SendOkAsync<TagResponse>(HttpMethod.Post, "/api/tags", request);

        Assert.Equal((name, 16, created), (created.Name, created.Color, again));
        await api.SendRefusedAsync(HttpMethod.Post, "/api/tags", new CreateTagRequest(Guid.NewGuid(), name.ToLowerInvariant(), 1), "name");
        await api.SendRefusedAsync(HttpMethod.Post, "/api/tags", new CreateTagRequest(Guid.NewGuid(), new string('x', 21), 1), "name");
        await api.SendRefusedAsync(HttpMethod.Post, "/api/tags", new CreateTagRequest(Guid.NewGuid(), "Color " + name[..6], 17), "color");
        var renamed = await api.SendOkAsync<TagResponse>(HttpMethod.Put, $"/api/tags/{created.Id}", new UpdateTagRequest(name + "b", 2));
        Assert.Equal((name + "b", 2), (renamed.Name, renamed.Color));
    }

    [Fact]
    public async Task R76_Tags_are_kept_once_each_in_order_and_change_no_status_or_total()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (trip, gift) = (await api.CreateTagAsync(), await api.CreateTagAsync());
        var payee = await api.CreatePayeeAsync();
        var created = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -9.00m) with { PayeeId = payee.Id });
        await api.SendOkAsync<ReviewResponse>(HttpMethod.Post, "/api/transactions/review", new ReviewRequest([created.Id], ReviewStatus.Skipped));

        var tagged = await api.TagAsync(created, gift.Id, trip.Id, gift.Id);
        var renoted = await api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{created.Id}", tagged.ToUpdate() with
        {
            Notes = "x", Lines = [new(tagged.Lines.Single().CategoryId, -9.00m)],
        });
        var reordered = await api.TagAsync(renoted, trip.Id, gift.Id);

        Assert.Equal([gift.Id, trip.Id], tagged.Lines.Single().TagIds);
        Assert.Equal([gift.Id, trip.Id], renoted.Lines.Single().TagIds);
        Assert.Equal([gift.Id, trip.Id], reordered.Lines.Single().TagIds);
        Assert.Equal(ReviewStatus.Skipped, tagged.Review);
        Assert.Equal(1, (await api.TagsAsync()).Single(t => t.Id == trip.Id).Count);
        Assert.Empty((await api.TagAsync(reordered)).Lines.Single().TagIds);
        Assert.Null((await api.PayeesAsync()).Single(p => p.Id == payee.Id).DefaultCategoryId);
        await api.SendRefusedAsync(HttpMethod.Put, $"/api/transactions/{created.Id}",
            created.ToUpdate() with { Lines = [new(created.Lines.Single().CategoryId, -9.00m, [Guid.NewGuid()])] }, "tagIds");
    }

    [Fact]
    public async Task R76_A_new_split_part_starts_with_the_charges_tags_and_one_category_keeps_the_first_parts()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (trip, gift) = (await api.CreateTagAsync(), await api.CreateTagAsync());
        var (groceries, shopping) = ((await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Shopping")).Id);
        var created = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -80.00m, groceries) with
        {
            Lines = [new(groceries, -80.00m, [trip.Id])],
        });
        Task<TransactionResponse> Put(params LineInput[] lines) =>
            api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{created.Id}", created.ToUpdate() with { Lines = [.. lines] });

        var split = await Put(new(groceries, -50.00m), new(shopping, -30.00m));
        var own = await Put(new(groceries, -50.00m), new(shopping, -30.00m, [gift.Id]));
        var one = await Put(new LineInput(shopping, -80.00m));

        Assert.Equal([[trip.Id], [trip.Id]], split.Lines.Select(l => l.TagIds.ToArray()));
        Assert.Equal([[trip.Id], [gift.Id]], own.Lines.Select(l => l.TagIds.ToArray()));
        Assert.Equal([trip.Id], one.Lines.Single().TagIds);
        // A tag on two parts of one charge counts that charge once
        await Put(new(groceries, -50.00m), new(shopping, -30.00m));
        Assert.Equal(1, (await api.TagsAsync()).Single(t => t.Id == trip.Id).Count);
    }

    [Fact]
    public async Task R76_Deleting_a_tag_takes_it_off_everywhere_and_undo_brings_it_back()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var tag = await api.CreateTagAsync();
        var tagged = await api.TagAsync(await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -3.00m)), tag.Id);
        var other = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -4.00m));

        var deleted = await api.SendAsync(HttpMethod.Delete, $"/api/tags/{tag.Id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.DoesNotContain(await api.TagsAsync(), t => t.Id == tag.Id);
        // Saving what it still carries is fine, adding it is not
        await api.TagAsync(tagged, tag.Id);
        await api.SendRefusedAsync(HttpMethod.Put, $"/api/transactions/{other.Id}",
            other.ToUpdate() with { Lines = [new(other.Lines.Single().CategoryId, -4.00m, [tag.Id])] }, "tagIds");

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, $"/api/tags/{tag.Id}/restore")).StatusCode);
        Assert.Equal(1, (await api.TagsAsync()).Single(t => t.Id == tag.Id).Count);
        Assert.Equal([tag.Id], (await api.GetTransactionAsync(tagged.Id)).Lines.Single().TagIds);
    }

    [Fact]
    public async Task R76_Adding_tags_to_many_skips_what_cannot_have_them_and_undo_removes_only_what_was_added()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync(LedgerApi.NewAccount(openingBalance: 100m));
        var (to, closed) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var (trip, gift) = (await api.CreateTagAsync(), await api.CreateTagAsync());
        var had = await api.TagAsync(await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -3.00m)), trip.Id);
        var (groceries, shopping) = ((await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Shopping")).Id);
        var split = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -10.00m) with { Lines = [new(groceries, -6.00m), new(shopping, -4.00m)] });
        var transfer = await api.CreateTransferAsync(account.Id, to.Id, 5.00m);
        var opening = (await api.TransactionsAsync(account.Id)).Single(t => t.Amount == 100m);
        var archived = await api.CreateTransactionAsync(LedgerApi.NewTransaction(closed.Id, -2.00m));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(closed.Id, 2.00m));
        await api.SendAsync(HttpMethod.Post, $"/api/accounts/{closed.Id}/archive");
        var legs = transfer.Legs;
        Guid[] skipped = [.. legs.Select(t => t.Id), opening.Id, archived.Id];

        var added = await api.AddTagsAsync([had.Id, split.Id, .. skipped], trip.Id, gift.Id);

        var lines = split.Lines.Select(l => l.Id).Order().ToList();
        Assert.Equal(lines, added.Added.Single(a => a.TagId == trip.Id).LineIds.Order());
        Assert.Equal(lines.Append(had.Lines.Single().Id).Order(), added.Added.Single(a => a.TagId == gift.Id).LineIds.Order());
        foreach (var id in skipped)
            Assert.All((await api.GetTransactionAsync(id)).Lines, l => Assert.Empty(l.TagIds));
        await api.SendRefusedAsync(HttpMethod.Post, "/api/transactions/tags", new AddTagsRequest([], [trip.Id]), "ids");
        await api.SendRefusedAsync(HttpMethod.Post, "/api/transactions/tags", new AddTagsRequest([had.Id], [Guid.NewGuid()]), "tagIds");

        Assert.Equal(HttpStatusCode.NoContent, (await api.SendAsync(HttpMethod.Post, "/api/transactions/tags/undo", added)).StatusCode);
        Assert.Equal([trip.Id], (await api.GetTransactionAsync(had.Id)).Lines.Single().TagIds);
        Assert.All((await api.GetTransactionAsync(split.Id)).Lines, l => Assert.Empty(l.TagIds));
    }

    [Fact]
    public async Task R76_Searching_by_tag_totals_only_the_tagged_parts_and_one_part_meets_every_filter()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var tag = await api.CreateTagAsync();
        var (groceries, shopping) = ((await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Shopping")).Id);
        var split = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -10.00m) with
        {
            Lines = [new(groceries, -6.00m, [tag.Id]), new(shopping, -4.00m, [])],
        });
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -7.00m));
        var url = $"accountId={account.Id}&tagId={tag.Id}";
        async Task<int> Count(string more) => (await api.SendOkAsync<List<Guid>>(HttpMethod.Get, $"/api/transactions/search/ids?{url}{more}")).Count;

        var page = await api.SendOkAsync<TransactionPage>(HttpMethod.Get, $"/api/transactions/search?{url}");
        var totals = await api.SendOkAsync<TransactionTotals>(HttpMethod.Get, $"/api/transactions/search/totals?{url}");

        Assert.Equal(split.Id, Assert.Single(page.Items).Id);
        Assert.Equal((1, 6.00m, 0m), (totals.Count, totals.Spent, totals.Income));
        Assert.Equal(1, await Count($"&categoryId={groceries}&type=Spending&isFixed=false"));
        Assert.Equal(0, await Count($"&categoryId={shopping}"));
        Assert.Equal(0, await Count("&type=Income"));
        Assert.Equal(0, await Count("&isFixed=true"));
    }

    [Fact]
    public async Task R76_History_shows_tags_by_name_and_a_split_parts_tags()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (trip, gift) = (await api.CreateTagAsync(), await api.CreateTagAsync());
        var (groceries, shopping) = ((await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Shopping")).Id);
        var created = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -80.00m, groceries));
        var tagged = await api.TagAsync(created, trip.Id, gift.Id);
        await api.TagAsync(tagged);
        Task Put(params LineInput[] lines) =>
            api.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{created.Id}", created.ToUpdate() with { Lines = [.. lines] });
        await Put(new(groceries, -50.00m), new(shopping, -30.00m));
        await Put(new(groceries, -50.00m), new(shopping, -30.00m, [trip.Id]));

        var history = await api.SendOkAsync<List<HistoryEntry>>(HttpMethod.Get, $"/api/transactions/{created.Id}/history");

        Assert.Equal([HistoryChangeKind.Split, HistoryChangeKind.Split, HistoryChangeKind.Tags, HistoryChangeKind.Tags, HistoryChangeKind.Added],
            history.Select(e => Assert.Single(e.Changes).Kind));
        Assert.Equal([null, trip.Name], history[0].Changes[0].Lines!.Select(l => l.Tags is { } t ? string.Join(", ", t) : null));
        Assert.Equal(($"{trip.Name}, {gift.Name}", (string?)null), (history[2].Changes[0].From, history[2].Changes[0].To));
        Assert.Equal(((string?)null, $"{trip.Name}, {gift.Name}"), (history[3].Changes[0].From, history[3].Changes[0].To));
    }

    [Fact]
    public async Task R62_Tags_alone_make_a_rule_and_go_on_every_part_of_a_split_keeping_those_there()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (trip, gift) = (await api.CreateTagAsync(), await api.CreateTagAsync());
        var payee = await api.CreatePayeeAsync();
        var (groceries, shopping) = ((await api.CategoryAsync("Groceries")).Id, (await api.CategoryAsync("Shopping")).Id);
        var split = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -10.00m) with
        {
            PayeeId = payee.Id, Lines = [new(groceries, -6.00m, [gift.Id]), new(shopping, -4.00m, [])],
        });

        var rule = await SaveAsync(api, Rule(payee.Name, tags: [trip.Id]));

        Assert.Equal([trip.Id], rule.TagIds);
        Assert.Equal([[gift.Id, trip.Id], [trip.Id]], (await api.GetTransactionAsync(split.Id)).Lines.Select(l => l.TagIds.ToArray()));
        await api.SendRefusedAsync(HttpMethod.Post, "/api/rules", new CreateRuleRequest(Guid.NewGuid(), Rule(payee.Name, tags: [Guid.NewGuid()])), "tagIds");
    }

    [Fact]
    public async Task R63_A_preview_counts_tag_changes_and_a_deleted_tag_does_nothing()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (trip, gift) = (await api.CreateTagAsync(), await api.CreateTagAsync());
        var payee = await api.CreatePayeeAsync();
        var entry = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -10.00m) with { PayeeId = payee.Id });
        await api.TagAsync(await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -11.00m) with { PayeeId = payee.Id }), trip.Id);
        var url = $"/api/rules/preview?keyword={Uri.EscapeDataString(payee.Name)}&tagIds={trip.Id}&tagIds={gift.Id}";

        var both = await api.SendOkAsync<RulePreview>(HttpMethod.Get, url);
        await api.SendAsync(HttpMethod.Delete, $"/api/tags/{gift.Id}");
        var oneLeft = await api.SendOkAsync<RulePreview>(HttpMethod.Get, url);

        Assert.Equal((2, 2), (both.Matches, both.Changes));
        Assert.Equal((2, 1), (oneLeft.Matches, oneLeft.Changes));
        var rule = await SaveAsync(api, Rule(payee.Name, tags: [trip.Id]));
        await api.SendAsync(HttpMethod.Delete, $"/api/tags/{trip.Id}");
        // The rule keeps the deleted tag, which it can be saved with and does nothing
        await api.SendOkAsync<RuleResponse>(HttpMethod.Put, $"/api/rules/{rule.Id}", Rule(payee.Name, tags: [trip.Id]));
        var later = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -12.00m) with { PayeeId = payee.Id });
        await api.SendOkAsync<RuleResponse>(HttpMethod.Put, $"/api/rules/{rule.Id}", Rule(payee.Name, tags: [trip.Id]));
        Assert.Empty((await api.GetTransactionAsync(later.Id)).Lines.Single().TagIds);
        Assert.Equal([trip.Id], (await api.GetTransactionAsync(entry.Id)).Lines.Single().TagIds);
    }
}
