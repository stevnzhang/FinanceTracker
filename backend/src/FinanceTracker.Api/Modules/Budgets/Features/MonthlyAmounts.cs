using FinanceTracker.Api.Modules.Budgets.Domain;
using FinanceTracker.Api.Modules.Budgets.Features.CategoryLimits;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Budgets.Features;

/// <summary>Setting and undoing an amount that lasts until changed; rows are one limit's or one kind's</summary>
internal static class MonthlyAmounts
{
    public static DateOnly FirstDay(DateOnly day) => new(day.Year, day.Month, 1);

    public static DateOnly CurrentMonth(TimeProvider clock) => FirstDay(DateOnly.FromDateTime(clock.GetLocalNow().DateTime));

    /// <summary>The day of the first transaction, or nothing without any</summary>
    public static async Task<DateOnly?> LedgerStartAsync(AppDbContext db, CancellationToken ct) =>
        (await db.Database.SqlQueryRaw<Span>($"""SELECT min("Date") AS "Start" FROM {LedgerReportLines.View}""").ToListAsync(ct)).Single().Start;

    /// <summary>Takes effect from the current month, so earlier months keep theirs</summary>
    public static async Task<LimitChange> SetAsync<T>(
        AppDbContext db, IQueryable<T> rows, DateOnly month, decimal? amount, Func<T> create, CancellationToken ct)
        where T : Record, IMonthlyAmount
    {
        var latest = await rows.Where(r => r.Month <= month).OrderByDescending(r => r.Month).FirstOrDefaultAsync(ct);
        if (latest?.Month == month)
        {
            var change = new LimitChange(true, latest.Amount);
            latest.Amount = amount;
            await db.SaveChangesAsync(ct);
            return change;
        }

        // Saying what already applies writes nothing
        if (latest?.Amount != amount)
        {
            db.Add(create());
            await db.SaveChangesAsync(ct);
        }
        return new LimitChange(false, latest?.Amount);
    }

    /// <summary>Removes what was saved for the current month, so the earlier amount carries on</summary>
    public static async Task UndoAsync<T>(AppDbContext db, IQueryable<T> rows, TimeProvider clock, CancellationToken ct)
        where T : Record, IMonthlyAmount
    {
        var month = CurrentMonth(clock);
        if (await rows.SingleOrDefaultAsync(r => r.Month == month, ct) is { } row)
        {
            row.DeletedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
    }

    private sealed class Span
    {
        public DateOnly? Start { get; init; }
    }
}
