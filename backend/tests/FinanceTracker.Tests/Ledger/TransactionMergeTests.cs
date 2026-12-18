using FinanceTracker.Api.Modules.Ledger.Domain;

namespace FinanceTracker.Tests.Ledger;

public class TransactionMergeTests
{
    private static readonly Account Account = Account.Create(Guid.NewGuid(),
        new AccountDetails("Checking", AccountType.Checking, AccountClass.Asset, null, false, false, TrackedBy.Transactions), "USD");

    private static readonly Category Food = Category.Create(Guid.NewGuid(), "Food", "coffee", CategoryKind.Expense, false);
    private static readonly Category Fun = Category.Create(Guid.NewGuid(), "Fun", "coffee", CategoryKind.Expense, false);
    private static readonly Dictionary<Guid, Category> Categories = new() { [Food.Id] = Food, [Fun.Id] = Fun };

    private static readonly DateOnly Mine = new(2054, 1, 10);
    private static readonly DateOnly Bank = new(2054, 1, 12);

    private static Transaction Entry(decimal amount, params LineInput[] lines) =>
        Transaction.CreateCategorized(Guid.NewGuid(), new TransactionDetails(
            Account, Mine, amount, null, "mine", null, lines.Length == 0 ? [new LineInput(Food.Id, amount)] : lines), Categories, 3);

    [Fact]
    public void R22_Merging_takes_the_bank_date_and_amount_and_keeps_everything_else()
    {
        var entry = Entry(-20.00m);
        Assert.True(entry.IsProvisional(Categories));

        var (date, amount) = entry.MergeBankRecord(Account, Categories, Bank, -24.00m, 7);

        Assert.Equal((Mine, -20.00m), (date, amount));
        Assert.Equal((Bank, -24.00m, "mine", true, 7), (entry.Date, entry.Amount, entry.Notes, entry.FromBank, entry.DayOrder));
        var line = Assert.Single(entry.Lines);
        Assert.Equal((Food.Id, -24.00m), (line.CategoryId, line.Amount));
        Assert.False(entry.IsProvisional(Categories));
    }

    [Fact]
    public void R22_Merging_on_the_same_day_keeps_the_place_in_the_day()
    {
        var entry = Entry(-20.00m);

        entry.MergeBankRecord(Account, Categories, Mine, -20.00m, 9);

        Assert.Equal(3, entry.DayOrder);
    }

    [Fact]
    public void R22_A_split_entry_merges_only_on_the_same_amount()
    {
        var entry = Entry(-20.00m, new LineInput(Food.Id, -12.00m), new LineInput(Fun.Id, -8.00m));

        var refused = Assert.Throws<LedgerRuleException>(() => entry.MergeBankRecord(Account, Categories, Bank, -24.00m, 7));
        Assert.Equal("entryId", refused.Field);
        entry.MergeBankRecord(Account, Categories, Bank, -20.00m, 7);

        Assert.Equal([-12.00m, -8.00m], entry.Lines.Select(l => l.Amount));
        Assert.Equal(Bank, entry.Date);
    }

    [Fact]
    public void R22_An_entry_that_already_has_a_bank_record_or_is_an_import_can_not_merge()
    {
        var entry = Entry(-20.00m);
        entry.MergeBankRecord(Account, Categories, Bank, -20.00m, 7);
        var import = Transaction.CreateImported(Guid.NewGuid(), Account, Bank, -20.00m, 1);

        Assert.NotNull(entry.WhyNotMerge(Categories, -20.00m));
        Assert.NotNull(import.WhyNotMerge(Categories, -20.00m));
        Assert.Throws<LedgerRuleException>(() => entry.MergeBankRecord(Account, Categories, Bank, -20.00m, 7));
    }

    [Fact]
    public void R41_Undoing_a_merge_puts_back_the_date_and_amount_and_makes_the_entry_provisional_again()
    {
        var entry = Entry(-20.00m);
        var (date, amount) = entry.MergeBankRecord(Account, Categories, Bank, -24.00m, 7);

        entry.UndoMergeBankRecord(Account, date, amount, 8);

        Assert.Equal((Mine, -20.00m, false), (entry.Date, entry.Amount, entry.FromBank));
        Assert.Equal(-20.00m, Assert.Single(entry.Lines).Amount);
        Assert.True(entry.IsProvisional(Categories));
    }
}
