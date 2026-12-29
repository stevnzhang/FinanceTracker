using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Tests.Platform;

namespace FinanceTracker.Tests.Ledger;

public class PayeeTests(ApiFixture fixture) : IClassFixture<ApiFixture>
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
    public async Task R33_A_payee_lists_the_bank_names_it_matches()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var payee = await api.CreatePayeeAsync();
        var (first, second) = (LedgerApi.Unique("UBER EATS").ToUpperInvariant(), LedgerApi.Unique("UBER TRIP").ToUpperInvariant());
        await using (var db = fixture.CreateDb())
        {
            db.AddRange(
                new PayeeBankName { Id = Guid.CreateVersion7(), PayeeId = payee.Id, Name = second },
                new PayeeBankName { Id = Guid.CreateVersion7(), PayeeId = payee.Id, Name = first });
            await db.SaveChangesAsync();
        }

        var listed = (await api.PayeesAsync()).Single(p => p.Id == payee.Id);

        Assert.Equal([first, second], listed.BankNames);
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
    public async Task R17_Renaming_a_payee_keeps_its_archived_usual_category()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var category = await api.CreateCategoryAsync();
        var payee = await api.CreatePayeeAsync(category.Id);
        await api.SendOkAsync<CategoryResponse>(HttpMethod.Post, $"/api/categories/{category.Id}/archive");
        var newName = LedgerApi.Unique("Bistro");

        var renamed = await api.SendOkAsync<PayeeResponse>(HttpMethod.Put, $"/api/payees/{payee.Id}", new UpdatePayeeRequest(newName, category.Id));

        Assert.Equal((newName, category.Id), (renamed.Name, renamed.DefaultCategoryId));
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

    [Fact]
    public async Task R17_Adding_an_archived_payees_name_brings_that_payee_back_with_the_category_given()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var category = await api.CreateCategoryAsync();
        var payee = await api.CreatePayeeAsync();
        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{payee.Id}/archive");

        var again = await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, "/api/payees",
            new CreatePayeeRequest(Guid.NewGuid(), payee.Name.ToUpperInvariant(), category.Id));

        Assert.Equal((payee.Id, category.Id, false), (again.Id, again.DefaultCategoryId, again.Archived));
    }

    [Fact]
    public async Task R17_An_archived_payee_brought_back_without_a_category_keeps_its_usual_one()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var category = await api.CreateCategoryAsync();
        var payee = await api.CreatePayeeAsync(category.Id);
        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{payee.Id}/archive");

        var again = await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, "/api/payees", new CreatePayeeRequest(Guid.NewGuid(), payee.Name, null));

        Assert.Equal((payee.Id, category.Id, false), (again.Id, again.DefaultCategoryId, again.Archived));
    }

    [Fact]
    public async Task Frequent_payees_are_the_most_used_in_the_last_60_days_then_the_most_recent()
    {
        // A database of its own, since every payee in it counts
        var (app, api) = await fixture.CreateIsolatedAppAsync();
        await using var _ = app;
        using var __ = api;
        var today = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);
        var account = await api.CreateAccountAsync();
        var misc = await api.CategoryAsync("Misc");
        async Task UseAsync(PayeeResponse payee, int daysAgo)
        {
            var spent = LedgerApi.NewTransaction(account.Id, -5.00m, misc.Id, today.AddDays(-daysAgo)) with { PayeeId = payee.Id };
            await api.CreateTransactionAsync(spent);
        }

        var (often, lately, earlier, old, future, archived, deleted) = (await api.CreatePayeeAsync(), await api.CreatePayeeAsync(),
            await api.CreatePayeeAsync(), await api.CreatePayeeAsync(), await api.CreatePayeeAsync(), await api.CreatePayeeAsync(), await api.CreatePayeeAsync());
        await UseAsync(often, 30);
        await UseAsync(often, 59);
        await UseAsync(lately, 0);
        await UseAsync(earlier, 60);
        await UseAsync(old, 61);
        await UseAsync(future, -1);
        await UseAsync(archived, 1);
        await UseAsync(deleted, 1);
        await api.SendOkAsync<PayeeResponse>(HttpMethod.Post, $"/api/payees/{archived.Id}/archive");
        var deletedTransaction = (await api.TransactionsAsync(account.Id)).Single(t => t.PayeeId == deleted.Id);
        (await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{deletedTransaction.Id}")).EnsureSuccessStatusCode();

        var frequent = (await api.GetFromJsonAsync<List<PayeeResponse>>("/api/payees/frequent", LedgerApi.Json))!;
        var firstTwo = (await api.GetFromJsonAsync<List<PayeeResponse>>("/api/payees/frequent?limit=2", LedgerApi.Json))!;

        Assert.Equal([often.Id, lately.Id, earlier.Id], frequent.Select(p => p.Id));
        Assert.Equal([often.Id, lately.Id], firstTwo.Select(p => p.Id));
    }
}
