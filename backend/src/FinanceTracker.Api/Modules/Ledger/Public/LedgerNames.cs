using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Public;

public sealed record LedgerPayee(Guid Id, string Name, Guid? MergedIntoId);

public sealed record LedgerAccount(Guid Id, string Name, bool IsLiability);

/// <summary>Kind is Income, Expense, Transfer or Equity, as in the report lines</summary>
public sealed record LedgerCategory(Guid Id, string Name, string Kind, bool Merged);

/// <summary>Names and facts other modules show or group by</summary>
public static class LedgerNames
{
    public static Task<List<LedgerPayee>> PayeesAsync(AppDbContext db, CancellationToken ct) =>
        db.Set<Payee>().Select(p => new LedgerPayee(p.Id, p.Name, p.MergedIntoId)).ToListAsync(ct);

    public static Task<List<LedgerAccount>> AccountsAsync(AppDbContext db, CancellationToken ct) =>
        db.Set<Account>().Select(a => new LedgerAccount(a.Id, a.Name, a.Class == AccountClass.Liability)).ToListAsync(ct);

    public static async Task<List<LedgerCategory>> CategoriesAsync(AppDbContext db, CancellationToken ct) =>
        (await db.Set<Category>().Select(c => new { c.Id, c.Name, c.Kind, c.MergedIntoId }).ToListAsync(ct))
            .Select(c => new LedgerCategory(c.Id, c.Name, c.Kind.ToString(), c.MergedIntoId != null))
            .ToList();
}
