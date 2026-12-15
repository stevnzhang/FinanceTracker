using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features;

/// <summary>Ids come from the client, so a retried create finds the record it already made instead of duplicating it</summary>
internal static class ClientIds
{
    public static async Task<T?> FindExistingAsync<T>(DbSet<T> records, Guid id) where T : Record
    {
        if (id == Guid.Empty)
            throw new LedgerRuleException("id", "Send a new id for the record");

        var existing = await records.IgnoreQueryFilters().SingleOrDefaultAsync(r => r.Id == id);
        if (existing?.DeletedAt is not null)
            throw new LedgerRuleException("id", "That id belonged to a deleted record; send a new one");
        return existing;
    }
}
