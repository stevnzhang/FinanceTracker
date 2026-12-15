using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Tests.Platform;

namespace FinanceTracker.Tests.Ledger;

[Collection("Api")]
public class PayeeTests(ApiFixture fixture)
{
    [Fact]
    public async Task R04_A_payee_carries_a_usual_category()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var groceries = (await api.CategoriesAsync()).Single(c => c.Name == "Groceries");

        var payee = await api.CreatePayeeAsync(groceries.Id);

        Assert.Equal(groceries.Id, payee.DefaultCategoryId);
    }

    [Fact]
    public async Task R04_The_usual_category_must_be_an_active_income_or_spending_category()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var transfer = (await api.CategoriesAsync()).Single(c => c.Role == CategoryRole.Transfer);
        var archived = await api.CreateCategoryAsync();
        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{archived.Id}/archive");

        await api.SendRefusedAsync(HttpMethod.Post, "/api/payees",
            new CreatePayeeRequest(Guid.NewGuid(), LedgerApi.Unique("Bank"), transfer.Id), "defaultCategoryId");
        await api.SendRefusedAsync(HttpMethod.Post, "/api/payees",
            new CreatePayeeRequest(Guid.NewGuid(), LedgerApi.Unique("Bank"), archived.Id), "defaultCategoryId");
        await api.SendRefusedAsync(HttpMethod.Post, "/api/payees",
            new CreatePayeeRequest(Guid.NewGuid(), LedgerApi.Unique("Bank"), Guid.NewGuid()), "defaultCategoryId");
    }

    [Fact]
    public async Task Rename_and_change_the_usual_category()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var payee = await api.CreatePayeeAsync();
        var restaurants = (await api.CategoriesAsync()).Single(c => c.Name == "Restaurants");
        var newName = LedgerApi.Unique("Bistro");

        var updated = await api.SendOkAsync<PayeeResponse>(HttpMethod.Put, $"/api/payees/{payee.Id}", new UpdatePayeeRequest(newName, restaurants.Id));

        Assert.Equal(newName, updated.Name);
        Assert.Equal(restaurants.Id, updated.DefaultCategoryId);
    }

    [Fact]
    public async Task R17_Merging_keeps_the_survivors_usual_category_or_takes_the_other_one()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var category = await api.CreateCategoryAsync();
        var duplicate = await api.CreatePayeeAsync(category.Id);
        var survivor = await api.CreatePayeeAsync();

        var merged = await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{duplicate.Id}/merge", new MergePayeeRequest(survivor.Id));

        Assert.Equal(survivor.Id, merged.Id);
        Assert.Equal(category.Id, merged.DefaultCategoryId);
        Assert.DoesNotContain(await api.PayeesAsync(), p => p.Id == duplicate.Id);
        Assert.Equal(survivor.Id, (await api.PayeesAsync(includeArchived: true)).Single(p => p.Id == duplicate.Id).MergedIntoId);
    }

    [Fact]
    public async Task R17_Merging_a_payee_moves_its_transactions_to_the_survivor()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var (duplicate, survivor) = (await api.CreatePayeeAsync(), await api.CreatePayeeAsync());
        var transaction = await api.CreateTransactionAsync(LedgerApi.NewTransaction(account.Id, -7.00m) with { PayeeId = duplicate.Id });

        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{duplicate.Id}/merge", new MergePayeeRequest(survivor.Id));

        Assert.Equal(survivor.Id, (await api.TransactionsAsync(account.Id)).Single(t => t.Id == transaction.Id).PayeeId);
    }

    [Fact]
    public async Task R17_Archived_payee_is_hidden_until_restored()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var payee = await api.CreatePayeeAsync();

        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{payee.Id}/archive");
        Assert.DoesNotContain(await api.PayeesAsync(), p => p.Id == payee.Id);

        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{payee.Id}/restore");
        Assert.Contains(await api.PayeesAsync(), p => p.Id == payee.Id);
    }
}
