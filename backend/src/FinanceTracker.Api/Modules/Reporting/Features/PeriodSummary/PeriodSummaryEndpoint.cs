using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Modules.Reporting.Features.PeriodSummary;

/// <summary>A category's total in the period; no category means Uncategorized</summary>
public sealed record CategoryAmount(Guid? CategoryId, decimal Amount);

/// <summary>Spending is positive when money went out; the savings rate is a fraction (0.25 = 25%) and empty when there is no income</summary>
public sealed record PeriodSummaryResponse(
    DateOnly From, DateOnly To, decimal Income, decimal Spending, decimal FixedSpending, decimal FlexibleSpending,
    decimal LeftOver, decimal Saved, decimal? SavingsRate, List<CategoryAmount> SpendingByCategory, List<CategoryAmount> IncomeByCategory);

public static class PeriodSummaryEndpoint
{
    public static void MapPeriodSummaryEndpoint(this IEndpointRouteBuilder reports) =>
        reports.MapGet("/summary", GetPeriodSummary).WithName("GetPeriodSummary");

    /// <summary>Income, spending, left over, saved and savings rate for the dates from and to, both included</summary>
    private static async Task<Results<Ok<PeriodSummaryResponse>, ValidationProblem>> GetPeriodSummary(DateOnly from, DateOnly to, AppDbContext db)
    {
        if (from > to)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["to"] = ["The end date must not be before the start date"] });

        var totals = await TotalsAsync(db, from, to);
        var categories = await CategoriesAsync(db, from, to);

        List<CategoryAmount> ByKind(string kind) =>
            categories.Where(c => c.Kind == kind).Select(c => new CategoryAmount(c.CategoryId, c.Amount)).ToList();

        return TypedResults.Ok(new PeriodSummaryResponse(from, to, totals.Income, totals.Spending, totals.FixedSpending,
            totals.FlexibleSpending, totals.LeftOver, totals.Saved, totals.SavingsRate, ByKind("Expense"), ByKind("Income")));
    }

    // Equity never counts; transfers count only as saved, from an account that doesn't count as saving into one that does
    internal static async Task<TotalsRow> TotalsAsync(AppDbContext db, DateOnly from, DateOnly to) =>
        (await db.Database.SqlQueryRaw<TotalsRow>($$"""
            SELECT "Income", "Spending", "FixedSpending", "Spending" - "FixedSpending" AS "FlexibleSpending",
                   "Income" - "Spending" AS "LeftOver", "Saved", "Saved" / NULLIF("Income", 0) AS "SavingsRate"
              FROM (SELECT coalesce(sum("Amount") FILTER (WHERE "Kind" = 'Income'), 0) AS "Income",
                           coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Expense'), 0) AS "Spending",
                           coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Expense' AND "IsFixed"), 0) AS "FixedSpending",
                           coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Transfer'
                               AND NOT "AccountCountsAsSaving" AND "TransferAccountCountsAsSaving"), 0) AS "Saved"
                      FROM {{LedgerReportLines.View}}
                     WHERE "Date" BETWEEN @from AND @to AND {{LedgerReportLines.Counted}}) AS totals
            """, Parameters(from, to)).ToListAsync()).Single();

    /// <summary>Each category's total in the period, largest first</summary>
    internal static Task<List<CategoryRow>> CategoriesAsync(AppDbContext db, DateOnly from, DateOnly to) =>
        db.Database.SqlQueryRaw<CategoryRow>($$"""
            SELECT "CategoryId", "Kind", bool_or("IsFixed") AS "IsFixed", CASE WHEN "Kind" = 'Expense' THEN -sum("Amount") ELSE sum("Amount") END AS "Amount"
              FROM {{LedgerReportLines.View}}
             WHERE "Date" BETWEEN @from AND @to AND "Kind" IN ('Income', 'Expense') AND {{LedgerReportLines.Counted}}
             GROUP BY "CategoryId", "Kind"
             ORDER BY "Amount" DESC, "CategoryId"
            """, Parameters(from, to)).ToListAsync();

    private static object[] Parameters(DateOnly from, DateOnly to) => [new NpgsqlParameter("from", from), new NpgsqlParameter("to", to)];

    internal sealed class TotalsRow
    {
        public decimal Income { get; init; }
        public decimal Spending { get; init; }
        public decimal FixedSpending { get; init; }
        public decimal FlexibleSpending { get; init; }
        public decimal LeftOver { get; init; }
        public decimal Saved { get; init; }
        public decimal? SavingsRate { get; init; }
    }

    internal sealed class CategoryRow
    {
        public Guid? CategoryId { get; init; }
        public bool IsFixed { get; init; }
        public string Kind { get; init; } = "";
        public decimal Amount { get; init; }
    }
}
