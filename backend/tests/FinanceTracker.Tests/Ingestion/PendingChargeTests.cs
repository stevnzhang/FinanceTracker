using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageRules;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTags;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;

namespace FinanceTracker.Tests.Ingestion;

/// <summary>Pending charges when their bank goes, when they post with another amount and when they are transfers, and rules on past payments</summary>
public class PendingChargeTests(ApiFixture fixture) : BankConnectionTestBase(fixture)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task R53_your_own_entry_stays_when_its_pending_charge_goes_with_the_bank(bool disconnect)
    {
        var s = await MatchedAsync();
        await using var _ = s.App;
        var mine = LedgerApi.NewTransaction(s.AccountId, -40m, (await s.Browser.CategoryAsync("Gifts")).Id, new DateOnly(2027, 1, 4));
        await s.Browser.CreateTransactionAsync(mine);
        s.Plaid.Next(added: [FakePlaid.Charge("pending-1", 40m, pending: true)]);
        await SyncAsync(s);

        if (disconnect)
            (await DisconnectAsync(s.Browser)).EnsureSuccessStatusCode();
        else
            (await s.Browser.SendAsync(HttpMethod.Put, $"/api/bank-connections/accounts/{s.BankAccountId}", new MatchBankAccountRequest(s.AccountId))).EnsureSuccessStatusCode();

        // Matched again, the bank sends the pending charge once more and it merges once more
        var kept = (await s.Browser.TransactionsAsync(s.AccountId)).Single(t => t.Amount == -40m);
        Assert.Equal((mine.Id, disconnect ? mine.Date : new DateOnly(2027, 1, 5), !disconnect), (kept.Id, kept.Date, kept.IsPending));
        Assert.Equal(40m, await SpentInJanuaryAsync(s));
    }

    /// <summary>A 1.00 hold at a gas station, which arrives after the rule was made and posts as 60.00</summary>
    private async Task<Setup> HoldAsync(Func<Setup, Task<RuleRequest>> rule)
    {
        // A rule must match something already there
        var s = await MatchedAsync(FakePlaid.Charge("small", 2m, "2026-12-05", text: "SHELL OIL"), FakePlaid.Charge("large", 90m, "2026-12-06", text: "SHELL OIL"));
        await s.Browser.SendOkAsync<RuleResponse>(HttpMethod.Post, "/api/rules", new CreateRuleRequest(Guid.NewGuid(), await rule(s)));
        s.Plaid.Next(added: [FakePlaid.Charge("hold", 1m, pending: true, text: "SHELL OIL", category: "TRANSPORTATION_GAS")]);
        await SyncAsync(s);
        return s;
    }

    private static async Task<TransactionResponse> PostHoldAsync(Setup s)
    {
        s.Plaid.Next(added: [FakePlaid.Charge("posted", 60m, text: "SHELL OIL", category: "TRANSPORTATION_GAS", pendingId: "hold")], removed: ["hold"]);
        await SyncAsync(s);
        return await ChargeOfAsync(s, -60m);
    }

    private static Task<RuleRequest> SmallOnesIgnoredAsync(Setup s) =>
        Task.FromResult(new RuleRequest("shell", 5m, null, null, null, null, IgnoredFrom.Everything, AmountMatch: AmountMatch.Less));

    private static async Task<RuleRequest> LargeOnesAreTravelAsync(Setup s) =>
        new("shell", 50m, null, null, (await s.Browser.CategoryAsync("Travel")).Id, null, IgnoredFrom.None, AmountMatch: AmountMatch.Greater);

    [Fact]
    public async Task R64_a_rule_that_no_longer_fits_the_posted_amount_is_taken_back()
    {
        var s = await HoldAsync(SmallOnesIgnoredAsync);
        await using var _ = s.App;
        var hold = await ChargeOfAsync(s, -1m);
        Assert.Equal((IgnoredFrom.Everything, 0m), (hold.Ignored, await SpentInJanuaryAsync(s)));

        var posted = await PostHoldAsync(s);

        Assert.Equal((hold.Id, IgnoredFrom.None, false), (posted.Id, posted.Ignored, posted.IsPending));
        Assert.Equal(60m, await SpentInJanuaryAsync(s));
    }

    [Fact]
    public async Task R64_a_rule_that_fits_only_the_posted_amount_applies()
    {
        var s = await HoldAsync(LargeOnesAreTravelAsync);
        await using var _ = s.App;
        var travel = (await s.Browser.CategoryAsync("Travel")).Id;
        Assert.NotEqual(travel, (await ChargeOfAsync(s, -1m)).Lines.Single().CategoryId);

        Assert.Equal(travel, (await PostHoldAsync(s)).Lines.Single().CategoryId);
    }

    [Fact]
    public async Task R64_what_you_changed_on_a_pending_charge_stays_when_another_amount_posts()
    {
        var s = await HoldAsync(LargeOnesAreTravelAsync);
        await using var _ = s.App;
        var (hold, gifts) = (await ChargeOfAsync(s, -1m), (await s.Browser.CategoryAsync("Gifts")).Id);
        await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{hold.Id}", hold.ToUpdate() with { Lines = [new(gifts, -1m)] });

        Assert.Equal(gifts, (await PostHoldAsync(s)).Lines.Single().CategoryId);
    }

    [Fact]
    public async Task R64_an_ignore_level_you_set_on_a_pending_charge_stays_when_another_amount_posts()
    {
        var s = await HoldAsync(LargeOnesAreTravelAsync);
        await using var _ = s.App;
        var hold = await ChargeOfAsync(s, -1m);
        await s.Browser.SendOkAsync<TransactionResponse>(HttpMethod.Put, $"/api/transactions/{hold.Id}", hold.ToUpdate() with { Ignored = IgnoredFrom.Budget });

        Assert.Equal(IgnoredFrom.Budget, (await PostHoldAsync(s)).Ignored);
    }

    [Fact]
    public async Task R64_a_tag_you_added_stays_and_a_tag_from_a_rule_that_no_longer_fits_goes()
    {
        TagResponse? small = null;
        var s = await HoldAsync(async x => (await SmallOnesIgnoredAsync(x)) with { TagIds = [(small = await x.Browser.CreateTagAsync()).Id] });
        await using var _ = s.App;
        var (hold, trip) = (await ChargeOfAsync(s, -1m), await s.Browser.CreateTagAsync());
        Assert.Equal([small!.Id], hold.Lines.Single().TagIds);
        await s.Browser.AddTagsAsync([hold.Id], trip.Id);

        var posted = await PostHoldAsync(s);

        Assert.Equal([trip.Id], posted.Lines.Single().TagIds);
        Assert.Equal((IgnoredFrom.None, 60m), (posted.Ignored, await SpentInJanuaryAsync(s)));
    }

    [Fact]
    public async Task R64_a_tag_you_took_off_stays_off_when_the_rule_fits_both_amounts()
    {
        var s = await HoldAsync(async x => new RuleRequest("shell", null, null, null, null, null, IgnoredFrom.None, TagIds: [(await x.Browser.CreateTagAsync()).Id]));
        await using var _ = s.App;
        var hold = await ChargeOfAsync(s, -1m);
        Assert.Single(hold.Lines.Single().TagIds);
        await s.Browser.TagAsync(hold);

        Assert.Empty((await PostHoldAsync(s)).Lines.Single().TagIds);
    }

    [Fact]
    public async Task R47_the_side_made_for_a_pending_transfer_is_in_no_balance_until_it_posts()
    {
        var s = await MatchedAsync(FakePlaid.Charge("move", 40m, pending: true, text: "ONLINE MOVE"));
        await using var _ = s.App;
        var savings = await s.Browser.CreateAccountAsync(LedgerApi.NewAccount("Savings"));
        var asOf = new DateOnly(2027, 1, 31);
        async Task<decimal> SavingsAsync() => (await BalancesAsync(s.Browser, asOf)).Accounts.SingleOrDefault(a => a.AccountId == savings.Id)?.Balance ?? 0m;
        var before = await SavingsAsync();
        var item = Assert.Single(await ItemsAsync(s));
        (await s.Browser.PostAsJsonAsync("/api/inbox/confirm", new ConfirmRequest([new(item.TransactionId, item.PayeeName, null, savings.Id)]))).EnsureSuccessStatusCode();
        Assert.Equal((before, 0m), (await SavingsAsync(), await SpentInJanuaryAsync(s)));

        s.Plaid.Next(added: [FakePlaid.Charge("moved", 40m, text: "ONLINE MOVE", pendingId: "move")], removed: ["move"]);
        await SyncAsync(s);

        Assert.Equal(before + 40m, await SavingsAsync());
    }

    [Fact]
    public async Task R61_a_rule_never_matches_a_past_card_payment_or_internal_transfer_with_one_side()
    {
        var s = await MatchedAsync(Payment("pay", 50m), FakePlaid.Charge("move", 70m, text: "CHASE CARD MOVE", category: "TRANSFER_OUT_ACCOUNT_TRANSFER"),
            FakePlaid.Charge("shop", 5m, text: "CHASE CARD SHOP"));
        await using var _ = s.App;
        Assert.Equal(5m, await SpentInJanuaryAsync(s));

        await RuleAsync(s.Browser, "chase card", (await s.Browser.CategoryAsync("Shopping")).Id);

        Assert.Equal(5m, await SpentInJanuaryAsync(s));
    }
}
