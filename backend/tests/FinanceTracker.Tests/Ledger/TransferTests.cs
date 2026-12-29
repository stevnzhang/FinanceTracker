using System.Net;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransfers;
using FinanceTracker.Tests.Platform;
using FinanceTracker.Tests.Reporting;

namespace FinanceTracker.Tests.Ledger;

public class TransferTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task R11_An_ATM_withdrawal_moves_money_to_cash_which_may_go_below_zero()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync();
        var cash = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Cash")) with { Type = AccountType.Cash });

        var withdrawal = await api.CreateTransferAsync(checking.Id, cash.Id, 40.00m);
        // Spends more than was withdrawn, out of cash from before the account existed
        await api.SendOkAsync<TransactionResponse>(HttpMethod.Post, "/api/transactions", LedgerApi.NewTransaction(cash.Id, -55.00m));

        var balances = await api.BalancesAsync(withdrawal.Date);
        Assert.Equal(-15.00m, balances.Accounts.Single(a => a.AccountId == cash.Id).Balance);
    }

    [Fact]
    public async Task R07_A_card_payment_is_two_opposite_legs_sharing_one_transfer()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync();
        var visa = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Visa")) with
        {
            Type = AccountType.CreditCard, Class = AccountClass.Liability,
        });
        var transferCategory = (await api.CategoriesAsync()).Single(c => c.Role == CategoryRole.Transfer);

        var transfer = await api.CreateTransferAsync(checking.Id, visa.Id, 200.00m);

        Assert.Equal((checking.Id, visa.Id, 200.00m), (transfer.FromAccountId, transfer.ToAccountId, transfer.Amount));
        Assert.Equal(2, transfer.Legs.Count);
        var (fromLeg, toLeg) = (transfer.Legs.Single(l => l.AccountId == checking.Id), transfer.Legs.Single(l => l.AccountId == visa.Id));
        Assert.Equal((-200.00m, visa.Id), (fromLeg.Amount, fromLeg.TransferAccountId!.Value));
        Assert.Equal((200.00m, checking.Id), (toLeg.Amount, toLeg.TransferAccountId!.Value));
        Assert.All(transfer.Legs, l => Assert.Equal(transfer.Id, l.TransferGroupId));
        Assert.Equal(fromLeg.DayOrder + 1, toLeg.DayOrder);
        Assert.All(transfer.Legs, l => Assert.Equal(transferCategory.Id, Assert.Single(l.Lines).CategoryId));
    }

    [Fact]
    public async Task R34_A_transfer_to_an_account_tracked_by_balance_has_only_the_tracked_side()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var checking = await api.CreateAccountAsync();
        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Savings"), countsAsSaving: true, TrackedBy.Balance));

        var transfer = await api.CreateTransferAsync(checking.Id, savings.Id, 500.00m);

        var leg = Assert.Single(transfer.Legs);
        Assert.Equal((checking.Id, -500.00m, savings.Id), (leg.AccountId, leg.Amount, leg.TransferAccountId!.Value));
        Assert.Equal((checking.Id, savings.Id), (transfer.FromAccountId, transfer.ToAccountId));
    }

    [Fact]
    public async Task R07_Changing_a_transfer_changes_both_legs()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, other) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var transfer = await api.CreateTransferAsync(checking.Id, other.Id, 100.00m);

        var (updated, _) = await api.SendOkAsync<UpdateTransferResponse>(HttpMethod.Put, $"/api/transfers/{transfer.Id}",
            new UpdateTransferRequest(other.Id, checking.Id, new DateOnly(2027, 1, 17), 75.00m, "Moved back"));

        Assert.Equal((other.Id, checking.Id, 75.00m, "Moved back"), (updated.FromAccountId, updated.ToAccountId, updated.Amount, updated.Notes));
        Assert.Equal(-75.00m, updated.Legs.Single(l => l.AccountId == other.Id).Amount);
        Assert.Equal(75.00m, updated.Legs.Single(l => l.AccountId == checking.Id).Amount);
        Assert.Equal(transfer.Legs.Select(l => l.Id).Order(), updated.Legs.Select(l => l.Id).Order());
    }

    [Fact]
    public async Task R34_Pointing_a_transfer_at_an_account_tracked_by_balance_removes_that_leg()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, other) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var savings = await api.CreateAccountAsync(LedgerApi.NewAccount(LedgerApi.Unique("Savings"), countsAsSaving: true, TrackedBy.Balance));
        var transfer = await api.CreateTransferAsync(checking.Id, other.Id, 100.00m);

        var (toSavings, _) = await api.SendOkAsync<UpdateTransferResponse>(HttpMethod.Put, $"/api/transfers/{transfer.Id}",
            new UpdateTransferRequest(checking.Id, savings.Id, transfer.Date, 100.00m, null));
        Assert.Single(toSavings.Legs);
        Assert.DoesNotContain(await api.TransactionsAsync(other.Id), t => t.TransferGroupId == transfer.Id);

        var (backToOther, _) = await api.SendOkAsync<UpdateTransferResponse>(HttpMethod.Put, $"/api/transfers/{transfer.Id}",
            new UpdateTransferRequest(checking.Id, other.Id, transfer.Date, 100.00m, null));
        Assert.Equal(2, backToOther.Legs.Count);
    }

    [Fact]
    public async Task R07_Deleting_a_transfer_deletes_both_legs()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, other) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var transfer = await api.CreateTransferAsync(checking.Id, other.Id, 100.00m);

        var deleted = await api.SendAsync(HttpMethod.Delete, $"/api/transfers/{transfer.Id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.DoesNotContain(await api.TransactionsAsync(checking.Id), t => t.TransferGroupId == transfer.Id);
        Assert.DoesNotContain(await api.TransactionsAsync(other.Id), t => t.TransferGroupId == transfer.Id);
    }

    [Fact]
    public async Task R25_A_transfer_leg_cant_be_changed_or_deleted_as_a_categorized_transaction()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, other) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var groceries = await api.CategoryAsync("Groceries");
        var leg = (await api.CreateTransferAsync(checking.Id, other.Id, 100.00m)).Legs[0];

        await api.SendRefusedAsync(HttpMethod.Put, $"/api/transactions/{leg.Id}",
            leg.ToUpdate() with { Lines = [new LineInput(groceries.Id, leg.Amount)] }, "id");
        Assert.Equal(HttpStatusCode.BadRequest, (await api.SendAsync(HttpMethod.Delete, $"/api/transactions/{leg.Id}")).StatusCode);
    }

    [Fact]
    public async Task A_transfer_needs_two_different_accounts_and_an_amount_above_zero()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, other) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var date = new DateOnly(2027, 1, 16);

        await api.SendRefusedAsync(HttpMethod.Post, "/api/transfers",
            new CreateTransferRequest(Guid.NewGuid(), checking.Id, checking.Id, date, 10.00m, null), "toAccountId");
        await api.SendRefusedAsync(HttpMethod.Post, "/api/transfers",
            new CreateTransferRequest(Guid.NewGuid(), checking.Id, other.Id, date, -10.00m, null), "amount");
        await api.SendRefusedAsync(HttpMethod.Post, "/api/transfers",
            new CreateTransferRequest(Guid.NewGuid(), checking.Id, other.Id, date, 0m, null), "amount");
    }

    [Fact]
    public async Task R19_Creating_a_transfer_again_with_the_same_id_returns_the_same_transfer()
    {
        using var api = await fixture.CreateSignedInBrowserAsync();
        var (checking, other) = (await api.CreateAccountAsync(), await api.CreateAccountAsync());
        var request = new CreateTransferRequest(Guid.NewGuid(), checking.Id, other.Id, new DateOnly(2027, 1, 16), 50.00m, null);

        await api.SendOkAsync<TransferResponse>(HttpMethod.Post, "/api/transfers", request);
        var retried = await api.SendAsync(HttpMethod.Post, "/api/transfers", request);

        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Single(await api.TransactionsAsync(checking.Id), t => t.TransferGroupId == request.Id);
    }
}
