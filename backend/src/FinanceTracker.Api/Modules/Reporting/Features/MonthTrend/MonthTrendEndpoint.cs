using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Modules.Reporting.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Modules.Reporting.Features.MonthTrend;

/// <summary>A category's spending in a month; no category means Uncategorized, Usual is for the days so far on the current month unless the category is fixed, and Difference is above zero when more than usual was spent</summary>
public sealed record TrendCategory(Guid? CategoryId, decimal Amount, decimal? Usual, decimal? Difference);

/// <summary>
/// A month's flexible spending beside the usual, which is that of the newest month shown: UsualMonth is for a full month and UsualByToday, only on the current month, for the days so far;
/// Change is a fraction (0.25 = 25% more) of the one that is fair to compare with, and all are empty without enough history
/// </summary>
public sealed record TrendMonth(
    DateOnly Month, bool IsCurrent, decimal Flexible, decimal? UsualMonth, decimal? UsualByToday, decimal? Change,
    decimal Saved, List<TrendCategory> Categories);

/// <summary>Oldest month first; LatestMonth is the newest one up to today with any income or spending, empty when there is none</summary>
public sealed record MonthTrendResponse(List<TrendMonth> Months, DateOnly? LatestMonth);

public static class MonthTrendEndpoint
{
    private const int MonthsShown = 6;

    public static void MapMonthTrendEndpoint(this IEndpointRouteBuilder reports) =>
        reports.MapGet("/trend", GetMonthTrend).WithName("GetMonthTrend");

    /// <summary>The six months up to today's, or for an older month the six before those, and so on, so choosing a month shown never moves the others; nothing dated after today counts</summary>
    private static async Task<Results<Ok<MonthTrendResponse>, ValidationProblem>> GetMonthTrend(DateOnly month, DateOnly today, AppDbContext db)
    {
        var chosen = FirstDay(month);
        var current = FirstDay(today);
        if (chosen > current)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["month"] = ["The month must not be after today"] });

        var monthsAgo = (current.Year - chosen.Year) * 12 + current.Month - chosen.Month;
        var last = current.AddMonths(-(monthsAgo / MonthsShown * MonthsShown));
        var span = (await db.Database.SqlQueryRaw<Span>($$"""
            SELECT min("Date") AS "Start", max("Date") FILTER (WHERE "Kind" IN ('Income', 'Expense') AND "Date" <= @today AND {{LedgerReportLines.Counted}}) AS "Latest"
              FROM {{LedgerReportLines.View}}
            """, new NpgsqlParameter("today", today)).ToListAsync()).Single();
        var ledgerStart = span.Start is { } s && s < last ? s : last;
        var months = Enumerable.Range(0, MonthsShown).Select(i => last.AddMonths(i - MonthsShown + 1)).Where(m => m >= FirstDay(ledgerStart)).ToList();

        // Rows without IsTotal are one category's spending; the others are the whole month
        var rows = await db.Database.SqlQueryRaw<Row>($$"""
            SELECT date_trunc('month', "Date")::date AS "Month", "CategoryId", GROUPING("CategoryId") = 1 AS "IsTotal", bool_or("IsFixed") AS "IsFixed",
                   coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Expense'), 0) AS "Spending",
                   coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Expense' AND extract(day FROM "Date") <= @day), 0) AS "SpendingByDay",
                   coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Expense' AND NOT "IsFixed"), 0) AS "Flexible",
                   coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Expense' AND NOT "IsFixed" AND extract(day FROM "Date") <= @day), 0) AS "FlexibleByDay",
                   coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Transfer'
                       AND NOT "AccountCountsAsSaving" AND "TransferAccountCountsAsSaving"), 0) AS "Saved"
              FROM {{LedgerReportLines.View}}
             WHERE "Date" BETWEEN @from AND @to AND {{LedgerReportLines.Counted}}
             GROUP BY GROUPING SETS ((1), (1, "CategoryId"))
            HAVING GROUPING("CategoryId") = 1 OR count(*) FILTER (WHERE "Kind" = 'Expense') > 0
             ORDER BY "Spending" DESC
            """,
            new NpgsqlParameter("day", today.Day),
            new NpgsqlParameter("from", last.AddMonths(-Usual.MonthCount)),
            new NpgsqlParameter("to", last == current ? today : last.AddMonths(1).AddDays(-1))).ToListAsync();

        var totals = rows.Where(r => r.IsTotal).ToDictionary(r => r.Month);
        var categories = rows.Where(r => !r.IsTotal).ToLookup(r => r.Month);

        // The months shown share one usual, so the chart's line and every comparison agree
        var before = Usual.MonthsBefore(last, ledgerStart);
        var usualMonth = Usual.Average(before.Select(m => totals.GetValueOrDefault(m)?.Flexible ?? 0).ToList());

        return TypedResults.Ok(new MonthTrendResponse(months.Select(Trend).ToList(), span.Latest is { } latest ? FirstDay(latest) : null));

        TrendMonth Trend(DateOnly shown)
        {
            var isCurrent = shown == current;
            var total = totals.GetValueOrDefault(shown);
            var flexible = total?.Flexible ?? 0;
            var usualByToday = isCurrent ? Usual.Average(before.Select(m => totals.GetValueOrDefault(m)?.FlexibleByDay ?? 0).ToList()) : null;

            return new TrendMonth(shown, isCurrent, flexible, usualMonth, usualByToday,
                Usual.Change(flexible, isCurrent ? usualByToday : usualMonth), total?.Saved ?? 0,
                categories[shown].Select(c => Category(c, isCurrent)).ToList());
        }

        // A fixed cost posts once a month, on a day that can shift, so it is always compared with whole months
        TrendCategory Category(Row category, bool isCurrent)
        {
            var byToday = isCurrent && !category.IsFixed;
            var usual = Usual.Average(before
                .Select(m => categories[m].FirstOrDefault(c => c.CategoryId == category.CategoryId))
                .Select(c => (byToday ? c?.SpendingByDay : c?.Spending) ?? 0).ToList());
            return new TrendCategory(category.CategoryId, category.Spending, usual, category.Spending - usual);
        }
    }

    private static DateOnly FirstDay(DateOnly day) => new(day.Year, day.Month, 1);

    private sealed class Span
    {
        public DateOnly? Start { get; init; }
        public DateOnly? Latest { get; init; }
    }

    private sealed class Row
    {
        public DateOnly Month { get; init; }
        public Guid? CategoryId { get; init; }
        public bool IsTotal { get; init; }
        public bool IsFixed { get; init; }
        public decimal Spending { get; init; }
        public decimal SpendingByDay { get; init; }
        public decimal Flexible { get; init; }
        public decimal FlexibleByDay { get; init; }
        public decimal Saved { get; init; }
    }
}
