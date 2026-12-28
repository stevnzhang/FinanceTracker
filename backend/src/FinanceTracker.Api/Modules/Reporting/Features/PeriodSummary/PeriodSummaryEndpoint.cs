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

        // Equity never counts; transfers count only as saved, from an account that doesn't count as saving into one that does
        var totals = (await db.Database.SqlQueryRaw<TotalsRow>($$"""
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

        var categories = await db.Database.SqlQueryRaw<CategoryRow>($$"""
            SELECT "CategoryId", "Kind", CASE WHEN "Kind" = 'Expense' THEN -sum("Amount") ELSE sum("Amount") END AS "Amount"
              FROM {{LedgerReportLines.View}}
             WHERE "Date" BETWEEN @from AND @to AND "Kind" IN ('Income', 'Expense') AND {{LedgerReportLines.Counted}}
             GROUP BY "CategoryId", "Kind"
             ORDER BY "Amount" DESC
            """, Parameters(from, to)).ToListAsync();

        List<CategoryAmount> ByKind(string kind) =>
            categories.Where(c => c.Kind == kind).Select(c => new CategoryAmount(c.CategoryId, c.Amount)).ToList();

        return TypedResults.Ok(new PeriodSummaryResponse(from, to, totals.Income, totals.Spending, totals.FixedSpending,
            totals.FlexibleSpending, totals.LeftOver, totals.Saved, totals.SavingsRate, ByKind("Expense"), ByKind("Income")));
    }

    private static object[] Parameters(DateOnly from, DateOnly to) => [new NpgsqlParameter("from", from), new NpgsqlParameter("to", to)];

    private sealed class TotalsRow
    {
        public decimal Income { get; init; }
        public decimal Spending { get; init; }
        public decimal FixedSpending { get; init; }
        public decimal FlexibleSpending { get; init; }
        public decimal LeftOver { get; init; }
        public decimal Saved { get; init; }
        public decimal? SavingsRate { get; init; }
    }

    private sealed class CategoryRow
    {
        public Guid? CategoryId { get; init; }
        public string Kind { get; init; } = "";
        public decimal Amount { get; init; }
    }
}
