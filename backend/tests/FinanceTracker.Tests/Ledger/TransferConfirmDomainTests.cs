using FinanceTracker.Api.Modules.Ledger.Domain;

namespace FinanceTracker.Tests.Ledger;

public class TransferConfirmDomainTests
{
    private static Account NewAccount(string name, TrackedBy trackedBy = TrackedBy.Transactions) =>
        Account.Create(Guid.NewGuid(), new AccountDetails(name, AccountType.Checking, AccountClass.Asset, null, false, false, trackedBy), "USD");

    private static readonly Account Checking = NewAccount("Checking");
    private static readonly Account Visa = NewAccount("Visa");

    // Built-in categories come from the database, so this one is a plain category given the Transfer role
    private static readonly Category Transfer = BuiltInTransfer();
    private static readonly Category Food = Category.Create(Guid.NewGuid(), "Food", "coffee", CategoryKind.Expense, false);

    private static Category BuiltInTransfer()
    {
        var category = Category.Create(Guid.NewGuid(), "Transfer", "arrows", CategoryKind.Expense, false);
        typeof(Category).GetProperty(nameof(Category.Role))!.SetValue(category, CategoryRole.Transfer);
        return category;
    }

    private static Transaction Waiting(decimal amount = -50.00m) =>
        Transaction.CreateImported(Guid.NewGuid(), Checking, new DateOnly(2054, 3, 1), amount, 4);

    [Fact]
    public void R23_Confirming_as_a_transfer_keeps_date_amount_and_place_and_clears_the_payee()
    {
        var import = Waiting();
        var group = Guid.NewGuid();

        import.ConfirmAsTransfer(Checking, Visa, group, Transfer);

        Assert.False(import.IsWaiting);
        Assert.Equal((group, Visa.Id, null, new DateOnly(2054, 3, 1), -50.00m, 4, true),
            (import.TransferGroupId, import.TransferAccountId, import.PayeeId, import.Date, import.Amount, import.DayOrder, import.FromBank));
        var line = Assert.Single(import.Lines);
        Assert.Equal((Transfer.Id, -50.00m), (line.CategoryId, line.Amount));
    }

    [Fact]
    public void R23_A_transfer_needs_a_waiting_import_and_another_active_account()
    {
        var archived = NewAccount("Old");
        archived.Archive(0, DateTimeOffset.UtcNow);
        var import = Waiting();

        Assert.Equal("Pick another account", Assert.Throws<LedgerRuleException>(() => import.ConfirmAsTransfer(Checking, Checking, Guid.NewGuid(), Transfer)).Message);
        Assert.Equal("This account is archived; restore it first", Assert.Throws<LedgerRuleException>(() => import.ConfirmAsTransfer(Checking, archived, Guid.NewGuid(), Transfer)).Message);
        Assert.Throws<InvalidOperationException>(() => import.ConfirmAsTransfer(Checking, Visa, Guid.NewGuid(), Food));
        Assert.True(import.IsWaiting);

        import.ConfirmAsTransfer(Checking, Visa, Guid.NewGuid(), Transfer);
        Assert.Throws<LedgerRuleException>(() => import.ConfirmAsTransfer(Checking, Visa, Guid.NewGuid(), Transfer));
    }

    [Fact]
    public void R23_Undoing_a_transfer_puts_the_import_back_to_waiting_with_nothing_chosen()
    {
        var import = Waiting();
        import.ConfirmAsTransfer(Checking, Visa, Guid.NewGuid(), Transfer);

        import.UnconfirmTransfer();

        Assert.True(import.IsWaiting);
        Assert.Equal((null, null, null, true), (import.TransferGroupId, import.TransferAccountId, import.PayeeId, import.FromBank));
        var line = Assert.Single(import.Lines);
        Assert.Equal((null, -50.00m), (line.CategoryId, line.Amount));
    }

    [Fact]
    public void R25_An_ordinary_undo_still_refuses_a_transaction_that_is_a_transfer()
    {
        var import = Waiting();
        import.ConfirmAsTransfer(Checking, Visa, Guid.NewGuid(), Transfer);

        Assert.Throws<LedgerRuleException>(() => import.Unconfirm());
    }

    [Fact]
    public void R23_A_waiting_import_can_take_another_date_and_goes_to_the_end_of_that_day()
    {
        var import = Waiting();

        import.RedateWaiting(Checking, new DateOnly(2054, 3, 4), 9);

        Assert.Equal((new DateOnly(2054, 3, 4), 9), (import.Date, import.DayOrder));
    }

    [Fact]
    public void R42_A_payee_has_a_usual_category_or_a_usual_transfer_account_never_both()
    {
        var payee = Payee.Create(Guid.NewGuid(), "Card Payment", Food);

        payee.SetTransferAccount(Visa);
        Assert.Equal((null, Visa.Id), (payee.DefaultCategoryId, payee.TransferAccountId));

        payee.SetDefaultCategory(Food);
        Assert.Equal((Food.Id, null), (payee.DefaultCategoryId, payee.TransferAccountId));

        payee.SetTransferAccount(Visa);
        payee.Update("Card Payment", null);
        Assert.Equal((null, Visa.Id), (payee.DefaultCategoryId, payee.TransferAccountId));
    }

    [Fact]
    public void R42_A_payee_cannot_learn_an_archived_account()
    {
        var archived = NewAccount("Old");
        archived.Archive(0, DateTimeOffset.UtcNow);
        var payee = Payee.Create(Guid.NewGuid(), "Card Payment", null);

        Assert.Throws<LedgerRuleException>(() => payee.SetTransferAccount(archived));
    }

    [Fact]
    public void R42_Merging_a_payee_copies_its_transfer_account_only_when_the_target_has_neither()
    {
        var now = DateTimeOffset.UtcNow;
        var from = Payee.Create(Guid.NewGuid(), "A", null);
        from.SetTransferAccount(Visa);
        var bare = Payee.Create(Guid.NewGuid(), "B", null);
        var withCategory = Payee.Create(Guid.NewGuid(), "C", Food);

        from.MergeInto(bare, now);
        Assert.Equal(Visa.Id, bare.TransferAccountId);

        var other = Payee.Create(Guid.NewGuid(), "D", null);
        other.SetTransferAccount(Visa);
        other.MergeInto(withCategory, now);
        Assert.Equal((Food.Id, null), (withCategory.DefaultCategoryId, withCategory.TransferAccountId));
    }
}
