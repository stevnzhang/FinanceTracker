using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;
using FinanceTracker.Tests.Ledger;
using FinanceTracker.Tests.Platform;

namespace FinanceTracker.Tests.Reporting;

/// <summary>The test ledger from the ledger rules, examples E01 to E10, on a database of its own</summary>
[Collection("Api")]
public class TestLedgerTests(ApiFixture fixture)
{
    private static readonly DateOnly January1 = new(2027, 1, 1), January31 = new(2027, 1, 31);

    [Fact]
    public async Task Test_ledger_January_2027_matches_the_hand_checked_results()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var ledger = await BuildAsync(api);

        var summary = await api.SummaryAsync(January1, January31);

        Assert.Equal(6000.00m, summary.Income);
        Assert.Equal(1981.90m, summary.Spending);
        Assert.Equal((1800.00m, 181.90m), (summary.FixedSpending, summary.FlexibleSpending));
        Assert.Equal(4018.10m, summary.LeftOver);
        Assert.Equal(500.00m, summary.Saved);
        Assert.Equal(0.0833m, decimal.Round(summary.SavingsRate!.Value, 4));
        Assert.Equal(
            new Dictionary<string, decimal>
            {
                ["Rent"] = 1800.00m, ["Restaurants"] = 126.50m, ["Shopping"] = 50.00m, ["Cash spending"] = 40.00m,
                ["Travel"] = 25.40m, ["Paybacks"] = -60.00m,
            },
            summary.SpendingByCategory.ToDictionary(c => ledger.CategoryNames[c.CategoryId!.Value], c => c.Amount));
        Assert.Equal([(ledger.CategoryIds["Paycheck"], 6000.00m)], summary.IncomeByCategory.Select(c => (c.CategoryId!.Value, c.Amount)));

        var balances = await api.BalancesAsync(January31);
        Assert.Equal(
            new Dictionary<Guid, decimal> { [ledger.Checking] = 5520.00m, [ledger.Savings] = 5500.00m, [ledger.Visa] = -151.90m },
            balances.Accounts.ToDictionary(a => a.AccountId, a => a.Balance));
        Assert.Equal((11020.00m, 151.90m, 10868.10m), (balances.Balance, balances.Owed, balances.NetWorth));
    }

    [Fact]
    public async Task R20_Opening_balances_set_net_worth_but_are_never_income()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        await BuildAsync(api);
        var openingDay = LedgerApi.OpeningDate;

        var december = await api.SummaryAsync(openingDay, openingDay);

        Assert.Equal((0m, 0m, 0m), (december.Income, december.Spending, december.Saved));
        Assert.Null(december.SavingsRate);
        Assert.Equal(6850.00m, (await api.BalancesAsync(openingDay)).NetWorth);
    }

    [Fact]
    public async Task R35_Net_worth_adds_up_every_account_with_debts_counting_as_negative()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        await api.CreateAccountAsync(LedgerApi.NewAccount("Checking", openingBalance: 100.00m));
        await api.CreateAccountAsync(LedgerApi.NewAccount("Visa", openingBalance: -30.00m) with
        {
            Type = AccountType.CreditCard, Class = AccountClass.Liability,
        });
        await api.CreateAccountAsync(LedgerApi.NewAccount("401k", countsAsSaving: true, TrackedBy.Balance));

        var balances = await api.BalancesAsync(LedgerApi.OpeningDate);

        Assert.Equal(70.00m, balances.NetWorth);
        Assert.Equal(2, balances.Accounts.Count);
    }

    [Fact]
    public async Task R36_Balance_adds_up_assets_and_owed_is_what_cards_owe()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        await api.CreateAccountAsync(LedgerApi.NewAccount("Checking", openingBalance: 100.00m));
        await api.CreateAccountAsync(LedgerApi.NewAccount("Overdrawn", openingBalance: -20.00m));
        await api.CreateAccountAsync(LedgerApi.NewAccount("Visa", openingBalance: -30.00m) with
        {
            Type = AccountType.CreditCard, Class = AccountClass.Liability,
        });

        var balances = await api.BalancesAsync(LedgerApi.OpeningDate);

        Assert.Equal((80.00m, 30.00m, 50.00m), (balances.Balance, balances.Owed, balances.NetWorth));
    }

    [Fact]
    public async Task R37_List_totals_count_each_transaction_once_and_add_up_the_lines_shown()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var ledger = await BuildAsync(api);
        async Task<TransactionTotals> Totals(string query) =>
            (await api.GetFromJsonAsync<TransactionTotals>($"/api/transactions/search/totals?from=2027-01-01&to=2027-01-31&{query}", LedgerApi.Json))!;

        Assert.Equal(new TransactionTotals(12, 1981.90m, 6000.00m), await Totals(""));
        Assert.Equal(new TransactionTotals(6, 201.90m, 0m), await Totals($"accountId={ledger.Visa}"));
        Assert.Equal(new TransactionTotals(2, 126.50m, 0m), await Totals($"categoryId={ledger.CategoryIds["Restaurants"]}"));
        Assert.Equal(new TransactionTotals(8, 1981.90m, 0m), await Totals("type=Spending"));
        Assert.Equal(new TransactionTotals(2, 0m, 6000.00m), await Totals("type=Income"));
        Assert.Equal(new TransactionTotals(2, 0m, 0m), await Totals("type=Transfer"));
    }

    [Fact]
    public async Task R05_Fixed_and_flexible_lists_add_up_to_the_summary()
    {
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var ledger = await BuildAsync(api);
        async Task<TransactionTotals> Totals(string query) =>
            (await api.GetFromJsonAsync<TransactionTotals>($"/api/transactions/search/totals?from=2027-01-01&to=2027-01-31&{query}", LedgerApi.Json))!;

        Assert.Equal(new TransactionTotals(1, 1800.00m, 0m), await Totals("isFixed=true"));
        Assert.Equal(new TransactionTotals(7, 181.90m, 0m), await Totals("isFixed=false"));

        // One purchase split between rent and shopping is in both lists, each counting only its own line
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(ledger.Visa, -50.00m, date: new DateOnly(2027, 1, 28)) with
        {
            Lines = [new LineInput(ledger.CategoryIds["Rent"], -20.00m), new LineInput(ledger.CategoryIds["Shopping"], -30.00m)],
        });

        var summary = await api.SummaryAsync(January1, January31);
        Assert.Equal((1820.00m, 211.90m), (summary.FixedSpending, summary.FlexibleSpending));
        Assert.Equal(new TransactionTotals(2, summary.FixedSpending, 0m), await Totals("isFixed=true"));
        Assert.Equal(new TransactionTotals(8, summary.FlexibleSpending, 0m), await Totals("isFixed=false"));
    }

    private sealed record Ledger(Guid Checking, Guid Savings, Guid Visa, Dictionary<string, Guid> CategoryIds)
    {
        public Dictionary<Guid, string> CategoryNames => CategoryIds.ToDictionary(c => c.Value, c => c.Key);
    }

    // Exactly the transactions of E01 to E10, nothing else
    private static async Task<Ledger> BuildAsync(HttpClient api)
    {
        var categories = (await api.CategoriesAsync()).ToDictionary(c => c.Name, c => c.Id);
        var checking = await api.CreateAccountAsync(LedgerApi.NewAccount("Checking", openingBalance: 2000.00m));
        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount("Savings", countsAsSaving: true, openingBalance: 5000.00m) with
        {
            Type = AccountType.Savings,
        });
        var visa = await api.CreateAccountAsync(LedgerApi.NewAccount("Visa", openingBalance: -150.00m) with
        {
            Type = AccountType.CreditCard, Class = AccountClass.Liability,
        });

        var payees = new Dictionary<string, Guid>();
        async Task Spend(AccountResponse account, int day, string payee, string category, decimal amount, OriginalAmount? original = null)
        {
            if (!payees.TryGetValue(payee, out var payeeId))
                payees[payee] = payeeId = (await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, "/api/payees",
                    new CreatePayeeRequest(Guid.NewGuid(), payee, null))).Id;
            await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, amount, categories[category], new DateOnly(2027, 1, day)) with
            {
                PayeeId = payeeId, OriginalAmount = original?.Amount, OriginalCurrency = original?.Currency,
            });
        }

        await Spend(checking, 5, "Employer", "Paycheck", 3000.00m);
        await Spend(checking, 20, "Employer", "Paycheck", 3000.00m);
        await Spend(checking, 2, "Landlord", "Rent", -1800.00m);
        await Spend(visa, 10, "Bistro", "Restaurants", -120.00m);
        await Spend(checking, 11, "Alex", "Paybacks", 60.00m);
        await Spend(visa, 12, "Clothing Store", "Shopping", -80.00m);
        await Spend(visa, 20, "Clothing Store", "Shopping", 30.00m);
        await Spend(visa, 5, "Blue Bottle Coffee", "Restaurants", -6.50m);
        await api.CreateTransferAsync(checking.Id, savings.Id, 500.00m, new DateOnly(2027, 1, 16));
        await Spend(checking, 18, "ATM", "Cash spending", -40.00m);
        await Spend(visa, 22, "Tokyo Ramen", "Travel", -25.40m, new OriginalAmount(-3700m, "JPY"));
        await api.CreateTransferAsync(checking.Id, visa.Id, 200.00m, new DateOnly(2027, 1, 25));

        return new Ledger(checking.Id, savings.Id, visa.Id, categories);
    }
}
