using FinanceTracker.Api.Modules.Budgets.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Modules.Budgets.Features.CategoryLimits;

/// <summary>A category's limit in a month and what is spent and left of it; Left below zero is over</summary>
public sealed record LimitResponse(Guid CategoryId, decimal Limit, decimal Spent, decimal Left);

/// <summary>No amount removes the limit from the current month on</summary>
public sealed record SetLimitRequest(decimal? Amount);

/// <summary>Previous is what applied before; with HadRow false nothing was saved for this month, so Undo removes it, otherwise Previous is set again</summary>
public sealed record LimitChange(bool HadRow, decimal? Previous);

public static class CategoryLimitEndpoints
{
    public static void MapCategoryLimitEndpoints(this IEndpointRouteBuilder budgets)
    {
        budgets.MapGet("", ListLimits).WithName("ListLimits");
        budgets.MapPut("/{categoryId:guid}", SetLimit).WithName("SetLimit");
        budgets.MapDelete("/{categoryId:guid}", UndoFirstChange).WithName("UndoFirstLimitChange");
    }

    /// <summary>The month's limits, with spending counted up to today</summary>
    private static async Task<Ok<List<LimitResponse>>> ListLimits(DateOnly month, DateOnly today, AppDbContext db, CancellationToken ct)
    {
        var first = FirstDay(month);
        var end = first.AddMonths(1).AddDays(-1);
        var limits = (await db.Set<CategoryLimit>().Where(l => l.Month <= first).ToListAsync(ct))
            .GroupBy(l => l.CategoryId)
            .Select(g => g.MaxBy(l => l.Month)!)
            .Where(l => l.Amount != null)
            .ToList();
        var categories = (await LedgerCategories.SpendingAsync(db, ct)).ToDictionary(c => c.Id);
        var spending = await db.Database.SqlQueryRaw<Spending>($$"""
            SELECT "CategoryId", -sum("Amount") AS "Spent"
              FROM {{LedgerReportLines.View}}
             WHERE "Kind" = 'Expense' AND "CategoryId" IS NOT NULL AND "Date" BETWEEN @from AND @to AND {{LedgerReportLines.Budgeted}}
             GROUP BY "CategoryId"
            """,
            new NpgsqlParameter("from", first),
            new NpgsqlParameter("to", today < end ? today : end)).ToDictionaryAsync(s => s.CategoryId, s => s.Spent, ct);

        var shown = new List<LimitResponse>();
        foreach (var limit in limits)
        {
            // A merged category's limit is gone with it, and an archived one only matters where money was spent
            if (!categories.TryGetValue(limit.CategoryId, out var category) || category.Merged
                || category.Archived && !spending.ContainsKey(category.Id))
                continue;
            var spent = spending.GetValueOrDefault(limit.CategoryId);
            shown.Add(new LimitResponse(limit.CategoryId, limit.Amount!.Value, spent, limit.Amount.Value - spent));
        }
        return TypedResults.Ok(shown);
    }

    /// <summary>Takes effect from the current month, so earlier months keep theirs</summary>
    private static async Task<Results<Ok<LimitChange>, ValidationProblem>> SetLimit(
        Guid categoryId, SetLimitRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (request.Amount is { } amount && CategoryLimit.Problem(amount) is { } problem)
            return Refused("amount", problem);
        if (!(await LedgerCategories.SpendingAsync(db, ct)).Any(c => c.Id == categoryId && !c.Archived))
            return Refused("categoryId", "Only an active spending category can have a limit");

        var month = CurrentMonth(clock);
        var latest = await db.Set<CategoryLimit>().Where(l => l.CategoryId == categoryId && l.Month <= month)
            .OrderByDescending(l => l.Month).FirstOrDefaultAsync(ct);
        if (latest?.Month == month)
        {
            var change = new LimitChange(true, latest.Amount);
            latest.Amount = request.Amount;
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(change);
        }

        // Saying what already applies writes nothing
        if (latest?.Amount != request.Amount)
        {
            db.Add(new CategoryLimit { Id = Guid.CreateVersion7(), CategoryId = categoryId, Month = month, Amount = request.Amount });
            await db.SaveChangesAsync(ct);
        }
        return TypedResults.Ok(new LimitChange(false, latest?.Amount));
    }

    /// <summary>Removes what was saved for the current month, so the earlier limit carries on</summary>
    private static async Task<NoContent> UndoFirstChange(Guid categoryId, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var month = CurrentMonth(clock);
        if (await db.Set<CategoryLimit>().SingleOrDefaultAsync(l => l.CategoryId == categoryId && l.Month == month, ct) is { } row)
        {
            row.DeletedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
        return TypedResults.NoContent();
    }

    private static DateOnly FirstDay(DateOnly day) => new(day.Year, day.Month, 1);

    private static DateOnly CurrentMonth(TimeProvider clock) => FirstDay(DateOnly.FromDateTime(clock.GetLocalNow().DateTime));

    private static ValidationProblem Refused(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    private sealed class Spending
    {
        public Guid CategoryId { get; init; }
        public decimal Spent { get; init; }
    }
}
