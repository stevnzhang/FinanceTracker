using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageRules;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;

namespace FinanceTracker.Tests.Ingestion;

public class BankTagTests(ApiFixture fixture) : BankConnectionTestBase(fixture)
{
    private static Task<RuleResponse> RuleAsync(HttpClient browser, string name, params Guid[] tags) =>
        browser.SendOkAsync<RuleResponse>(HttpMethod.Post, "/api/rules",
            new CreateRuleRequest(Guid.NewGuid(), new(name, null, null, null, null, null, IgnoredFrom.None, TagIds: [.. tags])));

    [Fact]
    public async Task R64_an_arriving_charge_gets_the_tags_of_every_matching_rule()
    {
        var s = await MatchedAsync(FakePlaid.Charge("first", 6.50m));
        await using var _ = s.App;
        var (trip, gift) = (await s.Browser.CreateTagAsync(), await s.Browser.CreateTagAsync());
        await RuleAsync(s.Browser, "blue", trip.Id);
        await RuleAsync(s.Browser, "bottle", gift.Id, trip.Id);

        s.Plaid.Next([FakePlaid.Charge("second", 8m)]);
        await SyncAsync(s);

        var filed = (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.Amount == -8m);
        Assert.Equal([trip.Id, gift.Id], filed.Lines.Single().TagIds);
    }

    [Fact]
    public async Task R76_the_banks_new_amount_and_posting_keep_the_tags()
    {
        var s = await MatchedAsync(FakePlaid.Charge("pending-1", 40m, pending: true));
        await using var _ = s.App;
        var tag = await s.Browser.CreateTagAsync();
        var pending = (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.BankName != null);
        await s.Browser.TagAsync(pending, tag.Id);

        s.Plaid.Next(added: [FakePlaid.Charge("posted-1", 48m, pendingId: "pending-1")], removed: ["pending-1"]);
        await SyncAsync(s);
        s.Plaid.Next(modified: [FakePlaid.Charge("posted-1", 50m)]);
        await SyncAsync(s);

        var posted = await s.Browser.GetTransactionAsync(pending.Id);
        Assert.Equal((-50m, false), (posted.Amount, posted.IsPending));
        Assert.Equal([tag.Id], posted.Lines.Single().TagIds);
    }

    [Fact]
    public async Task R76_a_tagged_charge_that_becomes_a_transfer_loses_its_tags()
    {
        var (s, _) = await CheckingAndCardAsync(Payment("out", 50m));
        await using var _app = s.App;
        var tag = await s.Browser.CreateTagAsync();
        var paid = (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.Amount == -50m);
        // Filed as one side only, so it can still be tagged
        Assert.Single((await s.Browser.AddTagsAsync([paid.Id], tag.Id)).Added.Single().LineIds);

        s.Plaid.Next([OnCard("in", -50m)]);
        await SyncAsync(s);

        var transfer = await s.Browser.GetTransactionAsync(paid.Id);
        Assert.NotNull(transfer.TransferGroupId);
        Assert.Empty(transfer.Lines.Single().TagIds);
    }
}
