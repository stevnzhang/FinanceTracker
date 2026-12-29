using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Tests.Platform;

namespace FinanceTracker.Tests.Ledger;

public class CategoryTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Starting_categories_are_preloaded_with_rent_and_subscriptions_fixed()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        var categories = await api.CategoriesAsync();

        string[] spending = ["Rent", "Groceries", "Restaurants", "Shopping", "Leisure", "Travel", "Gifts", "Transportation",
            "Subscriptions", "Health", "Fees & interest", "Cash spending", "Misc", "Paybacks"];
        string[] income = ["Paycheck", "Rewards", "Interest", "Other income"];
        Assert.All(spending, name => Assert.Contains(categories, c => c.Name == name && c.Kind == CategoryKind.Expense));
        Assert.All(income, name => Assert.Contains(categories, c => c.Name == name && c.Kind == CategoryKind.Income));
        Assert.Equal(["Rent", "Subscriptions"], categories.Where(c => spending.Contains(c.Name) && c.IsFixed).Select(c => c.Name).Order());
    }

    [Fact]
    public async Task R17_Merging_a_category_moves_its_lines_to_the_survivor()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (duplicate, survivor) = (await api.CreateCategoryAsync(), await api.CreateCategoryAsync());
        var transaction = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -7.00m, duplicate.Id));

        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{duplicate.Id}/merge", new MergeCategoryRequest(survivor.Id));

        var moved = (await api.TransactionsAsync(account.Id)).Single(t => t.Id == transaction.Id);
        Assert.Equal(survivor.Id, Assert.Single(moved.Lines).CategoryId);
    }

    [Fact]
    public async Task A_category_counts_its_transactions_this_year()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var category = await api.CreateCategoryAsync();
        var today = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -5.00m, category.Id, today));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -5.00m, category.Id, new DateOnly(today.Year, 1, 1)));
        await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -5.00m, category.Id, new DateOnly(today.Year - 1, 12, 31)));
        var deleted = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -5.00m, category.Id, today));
        await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{deleted.Id}");

        var counted = (await api.CategoriesAsync()).Single(c => c.Id == category.Id);

        Assert.Equal(2, counted.UsedThisYear);
    }

    [Fact]
    public async Task R05_Transfer_and_equity_categories_are_built_in()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        var builtIn = (await api.CategoriesAsync()).Where(c => c.Role is not null).ToDictionary(c => c.Role!.Value);

        Assert.Equal(CategoryKind.Transfer, builtIn[CategoryRole.Transfer].Kind);
        Assert.Equal(CategoryKind.Equity, builtIn[CategoryRole.OpeningBalance].Kind);
        Assert.Equal(CategoryKind.Equity, builtIn[CategoryRole.BalanceAdjustment].Kind);
    }

    [Theory]
    [InlineData(CategoryKind.Transfer)]
    [InlineData(CategoryKind.Equity)]
    public async Task R05_Only_income_and_spending_categories_can_be_added(CategoryKind kind)
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        await api.SendRefusedAsync(HttpMethod.Post, "/api/categories", LedgerApi.NewCategory(kind: kind), "kind");
    }

    [Fact]
    public async Task R05_Built_in_categories_cannot_be_changed_archived_or_merged()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var transfer = (await api.CategoriesAsync()).Single(c => c.Role == CategoryRole.Transfer);
        var other = await api.CreateCategoryAsync();

        await api.SendRefusedAsync(HttpMethod.Put, $"/api/categories/{transfer.Id}",
            new UpdateCategoryRequest("Moves", "transfer", CategoryKind.Expense, false), "id");
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/categories/{transfer.Id}/archive", new { }, "id");
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/categories/{transfer.Id}/merge", new MergeCategoryRequest(other.Id), "id");
    }

    [Fact]
    public async Task R05_Only_spending_categories_can_be_fixed()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        await api.SendRefusedAsync(HttpMethod.Post, "/api/categories",
            LedgerApi.NewCategory(kind: CategoryKind.Income, isFixed: true), "isFixed");
    }

    [Fact]
    public async Task Changing_a_category_to_income_needs_it_to_stop_being_fixed()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var category = await api.CreateCategoryAsync(LedgerApi.NewCategory(isFixed: true));

        var updated = await api.SendOkAsync<CategoryResponse>(HttpMethod.Put, $"/api/categories/{category.Id}",
            new UpdateCategoryRequest(category.Name, "coins", CategoryKind.Income, false));

        Assert.Equal(CategoryKind.Income, updated.Kind);
        Assert.Equal("coins", updated.Icon);
    }

    [Fact]
    public async Task R17_Archived_category_is_hidden_until_restored_and_stays_its_payees_usual_one()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var category = await api.CreateCategoryAsync();
        var payee = await api.CreatePayeeAsync(category.Id);

        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{category.Id}/archive");

        Assert.DoesNotContain(await api.CategoriesAsync(), c => c.Id == category.Id);
        Assert.Contains(await api.CategoriesAsync(includeArchived: true), c => c.Id == category.Id && c.Archived);

        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{category.Id}/restore");
        Assert.Contains(await api.CategoriesAsync(), c => c.Id == category.Id);
        Assert.Equal(category.Id, (await api.PayeesAsync()).Single(p => p.Id == payee.Id).DefaultCategoryId);
    }

    [Fact]
    public async Task R17_Merging_moves_payees_to_the_surviving_category_and_archives_the_other()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var duplicate = await api.CreateCategoryAsync();
        var survivor = await api.CreateCategoryAsync();
        var payee = await api.CreatePayeeAsync(duplicate.Id);

        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{duplicate.Id}/merge", new MergeCategoryRequest(survivor.Id));

        Assert.Equal(survivor.Id, (await api.PayeesAsync()).Single(p => p.Id == payee.Id).DefaultCategoryId);
        var merged = (await api.CategoriesAsync(includeArchived: true)).Single(c => c.Id == duplicate.Id);
        Assert.True(merged.Archived);
        Assert.Equal(survivor.Id, merged.MergedIntoId);
        await api.SendRefusedAsync(HttpMethod.Post, $"/api/categories/{duplicate.Id}/restore", new { }, "id");
    }

    [Fact]
    public async Task R17_Only_categories_of_the_same_kind_can_be_merged()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var spending = await api.CreateCategoryAsync();
        var income = await api.CreateCategoryAsync(LedgerApi.NewCategory(kind: CategoryKind.Income));

        await api.SendRefusedAsync(HttpMethod.Post, $"/api/categories/{spending.Id}/merge", new MergeCategoryRequest(income.Id), "intoId");
    }

    [Fact]
    public async Task Category_names_are_unique_ignoring_case()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();

        await api.SendRefusedAsync(HttpMethod.Post, "/api/categories", LedgerApi.NewCategory("groceries"), "name");
    }

    [Fact]
    public async Task An_archived_category_keeps_its_name_taken()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var archived = await api.CreateCategoryAsync();
        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{archived.Id}/archive");

        await api.SendRefusedAsync(HttpMethod.Post, "/api/categories", LedgerApi.NewCategory(archived.Name), "name");
    }
}
