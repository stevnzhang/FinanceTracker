using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;

namespace FinanceTracker.Api.Modules.Ingestion.Features.Inbox;

/// <summary>A bank row to look for entries of yours that it may be; the key identifies it in the answer</summary>
internal sealed record RowToMatch(Guid Key, Guid AccountId, DateOnly Date, decimal Amount, Guid? SuggestedPayeeId);

/// <summary>Looks up the candidates of many rows with one query per account, over the rows' dates plus the window</summary>
internal sealed class MergeFinder(LedgerMerges merges)
{
    public async Task<Dictionary<Guid, IReadOnlyList<ProvisionalEntry>>> FindAsync(IReadOnlyCollection<RowToMatch> rows, CancellationToken ct)
    {
        var found = new Dictionary<Guid, IReadOnlyList<ProvisionalEntry>>();
        foreach (var account in rows.GroupBy(r => r.AccountId))
        {
            var from = account.Min(r => r.Date).AddDays(-MergeMatching.WindowDays);
            var to = account.Max(r => r.Date).AddDays(MergeMatching.WindowDays);
            var entries = await merges.ProvisionalAsync(account.Key, from, to, ct);
            foreach (var row in account)
                found[row.Key] = MergeMatching.Candidates(row.Date, row.Amount, row.SuggestedPayeeId, entries);
        }
        return found;
    }
}
