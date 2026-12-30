using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Modules.Reporting.Domain;
using FinanceTracker.Api.Modules.Reporting.Public;
using FinanceTracker.Api.Modules.Reporting.Features.PeriodSummary;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Modules.Reporting.Features.SpendingReport;

/// <summary>A category's net spending in the period; share and change are fractions (0.25 = 25%), empty where a percent means nothing; picked days have no change</summary>
public sealed record SpendingCategory(Guid? CategoryId, decimal Amount, decimal? Share, decimal? Change);

/// <summary>One transaction's spending lines added up; the category is that of its largest line</summary>
public sealed record LargestPurchase(Guid TransactionId, DateOnly Date, Guid? PayeeId, Guid? CategoryId, bool IsSplit, decimal Amount);

/// <summary>A payee with several purchases in the period, how many, and what they come to on average and together</summary>
public sealed record FrequentPayee(Guid PayeeId, int Count, decimal Average, decimal Total);

/// <summary>Net spending of the parts carrying a tag, and how many transactions those are in</summary>
public sealed record SpendingTag(Guid TagId, decimal Amount, int Count);

/// <summary>A week, month or year with its income and all its spending, bills included</summary>
public sealed record SpendingPeriod(DateOnly From, DateOnly To, decimal Income, decimal Spending);

/// <summary>
/// Spending is what isn't a bill; Total is what the categories add up, which takes in bills only when asked, and TotalChange is how it changed as a category's Change
/// </summary>
public sealed record SpendingReportResponse(
    DateOnly From, DateOnly To, decimal Income, decimal Bills, decimal Spending, decimal Saved, decimal Total, decimal? TotalChange,
    List<SpendingCategory> Categories, int UncategorizedCount, decimal UncategorizedAmount,
    int IgnoredCount, decimal IgnoredAmount, int TransferCount, List<LargestPurchase> Largest, List<FrequentPayee> Frequent,
    List<SpendingTag> Tags);

public static class SpendingReportEndpoint
{
    private const int LargestShown = 3;
    private const int FrequentFrom = 3;

    // One row per purchase; a refund adds up to less than nothing, so only money out is left
    private const string Purchases = $"""
        SELECT "TransactionId", "Date", "PayeeId", (array_agg("CategoryId" ORDER BY "Amount"))[1] AS "CategoryId",
               count(*) > 1 AS "IsSplit", -sum("Amount") AS "Amount"
          FROM {LedgerReportLines.View}
         WHERE "Date" BETWEEN @from AND @to AND "Kind" = 'Expense' AND (@bills OR NOT "IsFixed") AND {LedgerReportLines.Counted}
         GROUP BY "TransactionId", "Date", "PayeeId"
        HAVING sum("Amount") < 0
        """;

    public static void MapSpendingReportEndpoint(this IEndpointRouteBuilder reports)
    {
        reports.MapGet("/spending", GetSpendingReport).WithName("GetSpendingReport");
        reports.MapGet("/spending/periods", GetSpendingPeriods).WithName("GetSpendingPeriods");
    }

    /// <summary>Everything the Spending screen shows for the week, month or year a day falls in, or without a kind for the days from it to another, both included</summary>
    private static async Task<Results<Ok<SpendingReportResponse>, ValidationProblem>> GetSpendingReport(
        PeriodKind? by, DateOnly day, DateOnly? to, DateOnly today, bool includeBills, AppDbContext db)
    {
        if (by is null && (to is null || to < day))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["to"] = ["The end date must not be before the start date"] });
        // Comparing steps back from the start, which must stay inside what a date can hold
        if (day > today || day.Year < 1900 || today.Year > 9000 || to?.Year > 9000)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["day"] = ["The day is out of range"] });

        var (from, end) = by is { } kind ? Periods.Of(kind, day, today) : (day, to!.Value);

        var totals = await PeriodSummaryEndpoint.TotalsAsync(db, from, end);
        var total = includeBills ? totals.Spending : totals.FlexibleSpending;
        var earlier = by is { } whole && Periods.Before(whole, day, today) is var previous
            ? await PeriodSummaryEndpoint.CategoriesAsync(db, previous.From, previous.To)
            : [];
        var before = earlier
            .Where(c => c.Kind == "Expense" && (includeBills || !c.IsFixed)).ToDictionary(c => c.CategoryId ?? Guid.Empty, c => c.Amount);
        var shown = (await PeriodSummaryEndpoint.CategoriesAsync(db, from, end))
            .Where(c => c.Kind == "Expense" && (includeBills || !c.IsFixed)).ToList();
        // Money back in one category would push the other shares past 100%
        var spent = shown.Where(c => c.Amount > 0).Sum(c => c.Amount);
        var categories = shown
            .Select(c => new SpendingCategory(c.CategoryId, c.Amount,
                c.Amount > 0 ? c.Amount / spent : null,
                Usual.Change(c.Amount, before.GetValueOrDefault(c.CategoryId ?? Guid.Empty))))
            .ToList();
        var counts = (await CountsAsync(db, from, end)).Single();

        return TypedResults.Ok(new SpendingReportResponse(from, end, totals.Income, totals.FixedSpending, totals.FlexibleSpending,
            totals.Saved, total, Usual.Change(total, before.Values.Sum()), categories, counts.UncategorizedCount, counts.UncategorizedAmount,
            counts.IgnoredCount, counts.IgnoredAmount, counts.TransferCount,
            await LargestAsync(db, from, end, includeBills), await FrequentAsync(db, from, end, includeBills), await TagsAsync(db, from, end, includeBills)));
    }

    // What needs a category, and what is left out of spending
    private static Task<List<Counts>> CountsAsync(AppDbContext db, DateOnly from, DateOnly to) =>
        db.Database.SqlQueryRaw<Counts>($$"""
            SELECT (count(DISTINCT "TransactionId") FILTER (WHERE "Kind" = 'Expense' AND "CategoryId" IS NULL AND {{LedgerReportLines.Counted}}))::int AS "UncategorizedCount",
                   coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Expense' AND "CategoryId" IS NULL AND {{LedgerReportLines.Counted}}), 0) AS "UncategorizedAmount",
                   (count(DISTINCT "TransactionId") FILTER (WHERE "Kind" = 'Expense' AND NOT ({{LedgerReportLines.Counted}})))::int AS "IgnoredCount",
                   coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Expense' AND NOT ({{LedgerReportLines.Counted}})), 0) AS "IgnoredAmount",
                   (count(DISTINCT coalesce("TransferGroupId", "TransactionId")) FILTER (WHERE "Kind" = 'Transfer'))::int AS "TransferCount"
              FROM {{LedgerReportLines.View}}
             WHERE "Date" BETWEEN @from AND @to
            """, new NpgsqlParameter("from", from), new NpgsqlParameter("to", to)).ToListAsync();

    private static Task<List<LargestPurchase>> LargestAsync(AppDbContext db, DateOnly from, DateOnly to, bool includeBills) =>
        db.Database.SqlQueryRaw<LargestPurchase>($$"""
            {{Purchases}}
             ORDER BY "Amount" DESC, "Date" DESC, "TransactionId"
             LIMIT {{LargestShown}}
            """, new NpgsqlParameter("from", from), new NpgsqlParameter("to", to), new NpgsqlParameter("bills", includeBills)).ToListAsync();

    // Most often first, then the larger total
    private static Task<List<FrequentPayee>> FrequentAsync(AppDbContext db, DateOnly from, DateOnly to, bool includeBills) =>
        db.Database.SqlQueryRaw<FrequentPayee>($$"""
            SELECT "PayeeId", count(*)::int AS "Count", round(avg("Amount"), 2) AS "Average", sum("Amount") AS "Total"
              FROM ({{Purchases}}) AS purchases
             WHERE "PayeeId" IS NOT NULL
             GROUP BY "PayeeId"
            HAVING count(*) >= {{FrequentFrom}}
             ORDER BY "Count" DESC, "Total" DESC, "PayeeId"
            """, new NpgsqlParameter("from", from), new NpgsqlParameter("to", to), new NpgsqlParameter("bills", includeBills)).ToListAsync();

    // A part with two tags counts in full under each, so these don't add up to a total
    private static Task<List<SpendingTag>> TagsAsync(AppDbContext db, DateOnly from, DateOnly to, bool includeBills) =>
        db.Database.SqlQueryRaw<SpendingTag>($$"""
            SELECT tag AS "TagId", -sum("Amount") AS "Amount", count(DISTINCT "TransactionId")::int AS "Count"
              FROM {{LedgerReportLines.View}} CROSS JOIN unnest("TagIds") AS tag
             WHERE "Date" BETWEEN @from AND @to AND "Kind" = 'Expense' AND (@bills OR NOT "IsFixed") AND {{LedgerReportLines.Counted}}
             GROUP BY tag
             ORDER BY "Amount" DESC, tag
            """, new NpgsqlParameter("from", from), new NpgsqlParameter("to", to), new NpgsqlParameter("bills", includeBills)).ToListAsync();

    /// <summary>Every period from the ledger's first to the one still running, oldest first; empty before the first transaction</summary>
    private static async Task<Ok<List<SpendingPeriod>>> GetSpendingPeriods(PeriodKind by, DateOnly today, AppDbContext db)
    {
        // PostgreSQL's weeks start on Monday
        var start = by == PeriodKind.Week ? """date_trunc('week', "Date" + 1)::date - 1""" : $"""date_trunc('{(by == PeriodKind.Month ? "month" : "year")}', "Date")::date""";
        var rows = await db.Database.SqlQueryRaw<PeriodTotals>($$"""
            SELECT {{start}} AS "From",
                   coalesce(sum("Amount") FILTER (WHERE "Kind" = 'Income' AND {{LedgerReportLines.Counted}}), 0) AS "Income",
                   coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Expense' AND {{LedgerReportLines.Counted}}), 0) AS "Spending"
              FROM {{LedgerReportLines.View}}
             WHERE "Date" <= @today
             GROUP BY 1
            """, new NpgsqlParameter("today", today)).ToListAsync();
        if (rows.Count == 0)
            return TypedResults.Ok(new List<SpendingPeriod>());

        var byStart = rows.ToDictionary(r => r.From);
        var periods = new List<SpendingPeriod>();
        for (var from = byStart.Keys.Min(); from <= today; from = Periods.Step(by, from, 1))
            periods.Add(new SpendingPeriod(from, Periods.Of(by, from, today).To,
                byStart.GetValueOrDefault(from)?.Income ?? 0, byStart.GetValueOrDefault(from)?.Spending ?? 0));
        return TypedResults.Ok(periods);
    }

    private sealed class Counts
    {
        public int UncategorizedCount { get; init; }
        public decimal UncategorizedAmount { get; init; }
        public int IgnoredCount { get; init; }
        public decimal IgnoredAmount { get; init; }
        public int TransferCount { get; init; }
    }

    private sealed class PeriodTotals
    {
        public DateOnly From { get; init; }
        public decimal Income { get; init; }
        public decimal Spending { get; init; }
    }
}
