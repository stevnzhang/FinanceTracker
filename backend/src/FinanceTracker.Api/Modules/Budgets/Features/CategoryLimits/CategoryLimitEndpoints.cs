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
        var first = MonthlyAmounts.FirstDay(month);
        var end = first.AddMonths(1).AddDays(-1);
        var spending = await db.Database.SqlQueryRaw<Spending>($$"""
            SELECT "CategoryId", -sum("Amount") AS "Spent"
              FROM {{LedgerReportLines.View}}
             WHERE "Kind" = 'Expense' AND "CategoryId" IS NOT NULL AND "Date" BETWEEN @from AND @to AND {{LedgerReportLines.Budgeted}}
             GROUP BY "CategoryId"
            """,
            new NpgsqlParameter("from", first),
            new NpgsqlParameter("to", today < end ? today : end)).ToDictionaryAsync(s => s.CategoryId, s => s.Spent, ct);

        return TypedResults.Ok((await InMonthAsync(db, first, spending.ContainsKey, ct)).Select(l =>
        {
            var spent = spending.GetValueOrDefault(l.CategoryId);
            return new LimitResponse(l.CategoryId, l.Limit, spent, l.Limit - spent);
        }).ToList());
    }

    /// <summary>The limits that show in a month; a merged category's is gone with it, and an archived one only matters where money was spent</summary>
    internal static async Task<List<(Guid CategoryId, decimal Limit, bool IsFixed)>> InMonthAsync(
        AppDbContext db, DateOnly month, Func<Guid, bool> spentIn, CancellationToken ct)
    {
        var categories = (await LedgerCategories.SpendingAsync(db, ct)).ToDictionary(c => c.Id);
        return (await db.Set<CategoryLimit>().Where(l => l.Month <= month).ToListAsync(ct))
            .GroupBy(l => l.CategoryId)
            .Select(g => g.MaxBy(l => l.Month)!)
            .Where(l => l.Amount != null && categories.TryGetValue(l.CategoryId, out var category)
                && !category.Merged && (!category.Archived || spentIn(l.CategoryId)))
            .Select(l => (l.CategoryId, l.Amount!.Value, categories[l.CategoryId].IsFixed))
            .ToList();
    }

    /// <summary>Takes effect from the current month, so earlier months keep theirs</summary>
    private static async Task<Results<Ok<LimitChange>, ValidationProblem>> SetLimit(
        Guid categoryId, SetLimitRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (request.Amount is { } amount && CategoryLimit.Problem(amount) is { } problem)
            return Refused("amount", problem);
        if (!(await LedgerCategories.SpendingAsync(db, ct)).Any(c => c.Id == categoryId && !c.Archived))
            return Refused("categoryId", "Only an active spending category can have a limit");

        var month = MonthlyAmounts.CurrentMonth(clock);
        return TypedResults.Ok(await MonthlyAmounts.SetAsync(db, db.Set<CategoryLimit>().Where(l => l.CategoryId == categoryId), month, request.Amount,
            () => new CategoryLimit { Id = Guid.CreateVersion7(), CategoryId = categoryId, Month = month, Amount = request.Amount }, ct));
    }

    /// <summary>Removes what was saved for the current month, so the earlier limit carries on</summary>
    private static async Task<NoContent> UndoFirstChange(Guid categoryId, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        await MonthlyAmounts.UndoAsync(db, db.Set<CategoryLimit>().Where(l => l.CategoryId == categoryId), clock, ct);
        return TypedResults.NoContent();
    }

    private static ValidationProblem Refused(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    private sealed class Spending
    {
        public Guid CategoryId { get; init; }
        public decimal Spent { get; init; }
    }
}
