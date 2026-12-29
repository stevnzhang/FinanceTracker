using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Tests.Ledger;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Platform;

/// <summary>Every edit is logged field by field, in the same transaction as the edit</summary>
public class ChangeLogTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task R19_Every_change_is_logged_with_its_old_and_new_value()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var newName = LedgerApi.Unique("Renamed");

        await api.SendOkAsync<AccountResponse>(HttpMethod.Put, $"/api/accounts/{account.Id}",
            account.ToUpdate() with { Name = newName });

        var log = await LogAsync(account.Id);
        Assert.Contains(log, e => e is { Field: "Name", OldValue: null } && e.NewValue == account.Name);
        Assert.Contains(log, e => e is { Field: "Currency", NewValue: "USD" });
        var rename = Assert.Single(log, e => e.Field == "Name" && e.OldValue is not null);
        Assert.Equal((account.Name, newName, "Manual"), (rename.OldValue, rename.NewValue, rename.Source));
        Assert.All(log, e => Assert.Equal("Account", e.EntityType));
    }

    [Fact]
    public async Task Saving_without_a_real_change_logs_nothing()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        var before = (await LogAsync(account.Id)).Count;

        await api.SendOkAsync<AccountResponse>(HttpMethod.Put, $"/api/accounts/{account.Id}",
            account.ToUpdate());

        Assert.Equal(before, (await LogAsync(account.Id)).Count);
    }

    [Fact]
    public async Task A_change_that_fails_to_save_leaves_no_log_entries()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var existing = await api.CreateAccountAsync();
        var clash = LedgerApi.NewAccount(existing.Name);

        await api.SendRefusedAsync(HttpMethod.Post, "/api/accounts", clash, "name");

        Assert.Empty(await LogAsync(clash.Id));
    }

    [Fact]
    public async Task Records_are_never_deleted_from_the_database()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var account = await api.CreateAccountAsync();
        await using var db = fixture.CreateDb();

        db.Remove(await db.Set<Account>().SingleAsync(a => a.Id == account.Id));

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private async Task<List<FinanceTracker.Api.Platform.ChangeLog.ChangeLogEntry>> LogAsync(Guid entityId)
    {
        await using var db = fixture.CreateDb();
        return await db.ChangeLog.Where(e => e.EntityId == entityId).ToListAsync();
    }
}
