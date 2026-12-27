using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;

public sealed record NoteworthyItem(TransactionResponse Transaction, NoteworthyReason Reason);

/// <summary>Newest first; Unreviewed counts every transaction still to look at, these included</summary>
public sealed record NoteworthyResponse(List<NoteworthyItem> Items, int Unreviewed);

public static class NoteworthyEndpoint
{
    public static void MapNoteworthyEndpoint(this IEndpointRouteBuilder api) =>
        api.MapGet("/transactions/noteworthy", GetNoteworthy).WithTags("Transactions").WithName("GetNoteworthy");

    private static async Task<Ok<NoteworthyResponse>> GetNoteworthy(DateOnly today, AppDbContext db)
    {
        var unreviewed = await SearchTransactionsEndpoints.ShownAsync(db, new(null, null, null, null, null, null, ReviewStatus.Unreviewed, null));
        var from = today.AddDays(1 - Noteworthy.Days);
        var recent = await SearchTransactionsEndpoints.Sorted(unreviewed.Where(t => t.Date >= from && t.Date <= today), TransactionSort.Newest)
            .Include(t => t.AllLines).AsSplitQuery().AsNoTracking().ToListAsync();

        var categories = await LedgerQueries.CategoriesAsync(db);
        var payeeIds = recent.Select(t => t.PayeeId).OfType<Guid>().Distinct().ToList();
        var names = await db.Set<Payee>().Where(p => payeeIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name);
        var spent = (await db.Set<Transaction>()
                .Where(t => !t.IsWaiting && t.Amount < 0 && t.PayeeId != null && payeeIds.Contains(t.PayeeId.Value) && t.Date <= today)
                .Select(t => new { t.PayeeId, t.Date, t.Amount }).ToListAsync())
            .ToLookup(t => t.PayeeId);

        var items = new List<NoteworthyItem>();
        foreach (var t in recent)
        {
            var earlier = spent[t.PayeeId].Where(e => e.Date < t.Date).Select(e => -e.Amount).ToList();
            if (Noteworthy.Of(t, categories, t.PayeeId is { } id ? names.GetValueOrDefault(id) : null, earlier) is { } reason)
                items.Add(new(TransactionResponse.From(t), reason));
        }
        return TypedResults.Ok(new NoteworthyResponse(items, await unreviewed.CountAsync()));
    }
}
