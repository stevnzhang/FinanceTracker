using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ledger.Domain;

public enum AccountType { Checking, Savings, CreditCard, Cash, PaymentApp, Brokerage, Retirement, Loan, Other }

public enum AccountClass { Asset, Liability }

/// <summary>Transactions: the balance is the sum of its transactions; Balance: no transactions, like a 401k</summary>
public enum TrackedBy { Transactions, Balance }

/// <summary>Editable details of an account</summary>
public sealed record AccountDetails(
    string Name, AccountType Type, AccountClass Class, string? Institution, bool CountsAsSaving, bool ManualOnly, TrackedBy TrackedBy,
    string? LastFour = null);

/// <summary>A place money lives or is owed</summary>
public sealed class Account : Record
{
    public const string SupportedCurrency = "USD";

    public string Name { get; private set; } = "";
    public AccountType Type { get; private set; }
    public AccountClass Class { get; private set; }
    public string? Institution { get; private set; }

    /// <summary>The last 4 digits of the account or card number, shown next to its name</summary>
    public string? LastFour { get; private set; }

    public string Currency { get; private set; } = SupportedCurrency;
    public bool CountsAsSaving { get; private set; }
    public bool ManualOnly { get; private set; }
    public TrackedBy TrackedBy { get; private set; }
    public DateTimeOffset? ArchivedAt { get; private set; }

    /// <summary>What a connected bank said the account holds at the last sync, signed as stored; none when no bank is connected</summary>
    public decimal? BankBalance { get; private set; }

    /// <summary>Its place among the accounts, lowest first, the same on every screen</summary>
    public int SortOrder { get; private set; }

    private Account() { }

    /// <summary>The currency is set once, since every amount in the account is in it</summary>
    public static Account Create(Guid id, AccountDetails details, string currency)
    {
        if (currency != SupportedCurrency)
            throw new LedgerRuleException("currency", "Only USD accounts are supported for now");

        var account = new Account { Id = id, Currency = currency };
        account.Update(details, hasTransactions: false);
        return account;
    }

    /// <summary>An account with transactions beyond its opening balance can't switch to balance tracking</summary>
    public void Update(AccountDetails details, bool hasTransactions)
    {
        if (TrackedBy == TrackedBy.Transactions && details.TrackedBy == TrackedBy.Balance && hasTransactions)
            throw new LedgerRuleException("trackedBy", "This account has transactions, so it must stay tracked by them");

        Name = Names.Clean(details.Name);
        Type = details.Type;
        Class = details.Class;
        Institution = string.IsNullOrWhiteSpace(details.Institution) ? null : Names.Clean(details.Institution, "institution");
        LastFour = CleanLastFour(details.LastFour);
        CountsAsSaving = details.CountsAsSaving;
        ManualOnly = details.ManualOnly;
        TrackedBy = details.TrackedBy;
    }

    /// <summary>Checks the opening balance sent with an account: required when tracked by transactions, refused otherwise</summary>
    public static OpeningBalance? CheckOpeningBalance(TrackedBy trackedBy, decimal? amount, DateOnly? date)
    {
        if (trackedBy == TrackedBy.Balance)
        {
            if (amount is not null || date is not null)
                throw new LedgerRuleException("openingBalance", "Only accounts tracked by transactions have an opening balance");
            return null;
        }
        if (amount is not { } openingAmount)
            throw new LedgerRuleException("openingBalance", "Enter the balance the account starts with");
        if (date is not { } openingDate)
            throw new LedgerRuleException("openingDate", "Enter the date the balance is from");
        return new OpeningBalance(Money.Cents(openingAmount, "openingBalance"), openingDate);
    }

    public void MoveTo(int sortOrder) => SortOrder = sortOrder;

    /// <summary>The bank's number is the account's balance while it is connected, whatever its transactions add up to</summary>
    public void SetBankBalance(decimal? balance) => BankBalance = balance;

    /// <summary>Hidden from pickers; only an account with nothing left in it can be closed</summary>
    public void Archive(decimal balance, DateTimeOffset now)
    {
        if (balance != 0)
            throw new LedgerRuleException("id", "Move the money out or pay it off first; the balance must be zero to archive");
        ArchivedAt ??= now;
    }

    public void Restore() => ArchivedAt = null;

    /// <summary>Removes an account added by mistake; one with any transaction but its opening balance must be archived instead</summary>
    public void Delete(bool hasHistory, DateTimeOffset now)
    {
        if (hasHistory)
            throw new LedgerRuleException("id", "This account has transactions, so it can only be archived");
        DeletedAt ??= now;
    }

    private static string? CleanLastFour(string? digits)
    {
        if (string.IsNullOrWhiteSpace(digits))
            return null;
        var trimmed = digits.Trim();
        return trimmed.Length == 4 && trimmed.All(char.IsAsciiDigit)
            ? trimmed
            : throw new LedgerRuleException("lastFour", "Enter exactly 4 digits, or leave it empty");
    }
}

/// <summary>What an account tracked by transactions holds on the day tracking starts</summary>
public sealed record OpeningBalance(decimal Amount, DateOnly Date);
