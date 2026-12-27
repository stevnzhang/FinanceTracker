using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>A bank connected through Plaid</summary>
public sealed class BankConnection : Record
{
    public const int MaxNameLength = 200;

    /// <summary>Real banks the Plaid Trial plan allows, ever; disconnecting one gives nothing back</summary>
    public const int MaxLive = 10;
    public const string SignInNeeded = "ITEM_LOGIN_REQUIRED";

    public required string PlaidItemId { get; set; }
    public required string InstitutionName { get; set; }
    public required string ProtectedAccessToken { get; set; }

    /// <summary>A real bank rather than one of Plaid's test banks</summary>
    public bool Live { get; set; }

    /// <summary>Where the last sync stopped; none means the next one reads all the history again</summary>
    public string? Cursor { get; set; }
    public DateTimeOffset? LastSyncedAt { get; set; }

    /// <summary>Why the last sync failed, as Plaid's error code or a short message</summary>
    public string? Problem { get; set; }
}

/// <summary>One account at a connected bank; nothing syncs until it is matched with one of yours</summary>
public sealed class BankAccount : Record
{
    public Guid ConnectionId { get; set; }
    public required string PlaidAccountId { get; set; }
    public required string Name { get; set; }
    public string? Mask { get; set; }
    public Guid? AccountId { get; set; }

    /// <summary>Matched or left out, by the app or by you, so the app no longer picks</summary>
    public bool Decided { get; set; }

    /// <summary>Rows dated on or before this were already in your account when it was matched</summary>
    public DateOnly? SyncAfter { get; set; }

    /// <summary>What the bank said the account holds at the last sync, signed as yours are, so what a card owes is negative</summary>
    public decimal? BankBalance { get; set; }
}

/// <summary>A charge the bank hasn't posted yet; it is shown and counts nowhere</summary>
public sealed class BankPending : Record
{
    public Guid BankAccountId { get; set; }
    public required string ExternalId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public required string Description { get; set; }
}
