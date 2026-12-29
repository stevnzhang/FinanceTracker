using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>A spending category; a merged one is archived too</summary>
public sealed record SpendingCategory(Guid Id, bool Archived, bool Merged, bool IsFixed);

public static class LedgerCategories
{
    public static Task<List<SpendingCategory>> SpendingAsync(AppDbContext db, CancellationToken ct) =>
        db.Set<Category>().Where(c => c.Kind == CategoryKind.Expense)
            .Select(c => new SpendingCategory(c.Id, c.ArchivedAt != null, c.MergedIntoId != null, c.IsFixed))
            .ToListAsync(ct);
}
