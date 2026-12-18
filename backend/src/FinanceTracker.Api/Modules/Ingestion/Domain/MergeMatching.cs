using FinanceTracker.Api.Modules.Ledger.Public;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>Finds the entries you made by hand that a bank row may be</summary>
public static class MergeMatching
{
    public const int WindowDays = 5;

    /// <summary>
    /// Entries with the same amount within the window; only when there are none, entries of the row's payee with a different
    /// amount of the same sign (a tip added later), never split ones or transfer legs. Closest date first
    /// </summary>
    public static IReadOnlyList<ProvisionalEntry> Candidates(
        DateOnly date, decimal amount, Guid? suggestedPayeeId, IEnumerable<ProvisionalEntry> entries)
    {
        var near = entries.Where(e => Math.Abs(e.Date.DayNumber - date.DayNumber) <= WindowDays).ToList();
        var chosen = near.Where(e => e.Amount == amount).ToList();
        if (chosen.Count == 0 && suggestedPayeeId is { } payee)
            chosen = near.Where(e => e.PayeeId == payee && Math.Sign(e.Amount) == Math.Sign(amount) && !e.IsSplit && e.TransferAccountName is null).ToList();
        return chosen.OrderBy(e => Math.Abs(e.Date.DayNumber - date.DayNumber)).ThenBy(e => e.Date).ToList();
    }
}
