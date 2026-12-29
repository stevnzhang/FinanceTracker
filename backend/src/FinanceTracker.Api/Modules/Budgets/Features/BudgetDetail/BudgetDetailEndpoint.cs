using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Modules.Budgets.Features.CategoryLimits;
using FinanceTracker.Api.Modules.Reporting.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Modules.Budgets.Features.BudgetDetail;

public enum BudgetPart { Income, Bills, Spending, EverythingElse, Category }

/// <summary>What one part of the budget came to in a month</summary>
public sealed record BudgetDetailMonth(DateOnly Month, decimal Amount);

/// <summary>A transaction with the sum of its lines that count here, money out below zero, and the category of the largest of them</summary>
public sealed record BudgetDetailTransaction(Guid TransactionId, DateOnly Date, Guid? PayeeId, Guid? CategoryId, decimal Amount);

/// <summary>Twelve months, oldest first, then the chosen one: its transactions newest first and what they add up to; Average and Largest are empty without any; Usual is the average of the UsualMonths full months before it, empty without one</summary>
public sealed record BudgetDetailResponse(
    List<BudgetDetailMonth> Months, decimal Total, decimal? Average, decimal? Largest, List<BudgetDetailTransaction> Transactions,
    decimal? Usual, int UsualMonths);

public static class BudgetDetailEndpoint
{
    private const int MonthsShown = 12;

    public static void MapBudgetDetailEndpoint(this IEndpointRouteBuilder budgets) =>
        budgets.MapGet("/detail", GetDetail).WithName("GetBudgetDetail");

    /// <summary>What counts toward income, bills or one category, up to today; Category without an id is Uncategorized</summary>
    private static async Task<Results<Ok<BudgetDetailResponse>, ValidationProblem>> GetDetail(
        BudgetPart part, Guid? categoryId, DateOnly month, DateOnly today, AppDbContext db, CancellationToken ct)
    {
        var chosen = MonthlyAmounts.FirstDay(month);
        var current = MonthlyAmounts.FirstDay(today);
        if (chosen > current)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["month"] = ["The month must not be after today"] });

        // The bars stay put while a month among them is chosen
        var last = chosen > current.AddMonths(-MonthsShown) ? current : chosen;
        var first = last.AddMonths(1 - MonthsShown);
        var counts = part switch
        {
            BudgetPart.Income => "\"Kind\" = 'Income'",
            BudgetPart.Bills => "\"Kind\" = 'Expense' AND \"IsFixed\"",
            BudgetPart.Spending => "\"Kind\" = 'Expense' AND NOT \"IsFixed\"",
            BudgetPart.EverythingElse => "\"Kind\" = 'Expense' AND NOT \"IsFixed\" AND (\"CategoryId\" IS NULL OR \"CategoryId\" <> ALL (@limited))",
            _ => "\"Kind\" = 'Expense' AND \"CategoryId\" IS NOT DISTINCT FROM @category"
        };
        var end = last == current ? today : last.AddMonths(1).AddDays(-1);
        var rows = $$"""
            SELECT "TransactionId", "Date", "DayOrder", "PayeeId", sum("Amount") AS "Amount",
                   (array_agg("CategoryId" ORDER BY abs("Amount") DESC))[1] AS "CategoryId"
              FROM {{LedgerReportLines.View}}
             WHERE {{counts}} AND "Date" BETWEEN @from AND @to AND {{LedgerReportLines.Budgeted}}
             GROUP BY "TransactionId", "Date", "DayOrder", "PayeeId"
            """;
        // The chosen month's limits decide what is in Everything Else, for the months before it too
        var limited = part == BudgetPart.EverythingElse
            ? (await CategoryLimitEndpoints.InMonthAsync(db, chosen, _ => true, ct)).Select(l => l.CategoryId).ToArray()
            : [];
        var sign = part == BudgetPart.Income ? "" : "-";
        var months = await db.Database.SqlQueryRaw<MonthFigures>($"""
            SELECT date_trunc('month', "Date")::date AS "Month", sum({sign}"Amount") AS "Total",
                   round(avg({sign}"Amount"), 2) AS "Average", max({sign}"Amount") AS "Largest"
              FROM ({rows}) t
             GROUP BY 1
            """, Parameters(first, end)).ToDictionaryAsync(m => m.Month, ct);
        var chosenEnd = chosen == current ? today : chosen.AddMonths(1).AddDays(-1);
        var transactions = await db.Database.SqlQueryRaw<BudgetDetailTransaction>(
            $"""SELECT "TransactionId", "Date", "PayeeId", "CategoryId", "Amount" FROM ({rows}) t ORDER BY "Date" DESC, "DayOrder" DESC""",
            Parameters(chosen, chosenEnd)).ToListAsync(ct);

        var shown = months.GetValueOrDefault(chosen);
        var before = await MonthlyAmounts.LedgerStartAsync(db, ct) is { } start ? Usual.MonthsBefore(chosen, start) : [];
        // Months before the bars have no figure here, so only the ones shown count
        before.RemoveAll(m => m < first);
        var usual = Usual.Average(before.Select(m => months.GetValueOrDefault(m)?.Total ?? 0).ToList());
        return TypedResults.Ok(new BudgetDetailResponse(
            Enumerable.Range(0, MonthsShown).Select(i => first.AddMonths(i)).Select(m => new BudgetDetailMonth(m, months.GetValueOrDefault(m)?.Total ?? 0)).ToList(),
            shown?.Total ?? 0, shown?.Average, shown?.Largest, transactions,
            usual is { } average ? decimal.Round(average, 2, MidpointRounding.AwayFromZero) : null, before.Count));

        object[] Parameters(DateOnly from, DateOnly to) =>
        [
            new NpgsqlParameter("category", NpgsqlTypes.NpgsqlDbType.Uuid) { Value = (object?)categoryId ?? DBNull.Value },
            new NpgsqlParameter("limited", limited),
            new NpgsqlParameter("from", from),
            new NpgsqlParameter("to", to)
        ];
    }

    private sealed class MonthFigures
    {
        public DateOnly Month { get; init; }
        public decimal Total { get; init; }
        public decimal Average { get; init; }
        public decimal Largest { get; init; }
    }
}
