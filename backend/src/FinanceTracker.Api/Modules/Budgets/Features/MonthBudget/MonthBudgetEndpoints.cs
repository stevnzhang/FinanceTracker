using FinanceTracker.Api.Modules.Budgets.Domain;
using FinanceTracker.Api.Modules.Budgets.Features.CategoryLimits;
using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Modules.Reporting.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Modules.Budgets.Features.MonthBudget;

/// <summary>One of the budget's own lines; Budgeted and Remaining are empty when nothing is set and there is no full month to estimate from, and PerDay is only for Everything Else on the current month</summary>
public sealed record BudgetLine(decimal? Budgeted, bool Estimated, decimal Actual, decimal? Remaining, decimal? PerDay = null);

/// <summary>A flexible category with a limit; Remaining below zero is over and PerDay is only for the current month</summary>
public sealed record BudgetCategory(Guid CategoryId, decimal Budgeted, decimal Actual, decimal Remaining, decimal? PerDay);

/// <summary>A category that spends from Everything Else; no category means Uncategorized</summary>
public sealed record UnbudgetedCategory(Guid? CategoryId, decimal Actual);

/// <summary>Bills and spending together; Budgeted and Remaining are empty when one of them has no budget</summary>
public sealed record BudgetTotal(decimal? Budgeted, decimal Actual, decimal? Remaining);

/// <summary>One month of the strip to choose from</summary>
public sealed record BudgetMonth(DateOnly Month, decimal? Budgeted, decimal Actual);

/// <summary>A month's budget; SavedSoFar is the actual income less bills and spending, LeftToSpend below zero is over, PerDay is only for the current month, and a total that needs an empty line is empty</summary>
public sealed record MonthBudgetResponse(
    DateOnly Month, BudgetLine Income, BudgetLine Bills, List<BudgetCategory> Categories, BudgetLine EverythingElse, List<UnbudgetedCategory> Unbudgeted,
    decimal? SpendingBudget, decimal FlexibleSpent, decimal? LeftToSpend, decimal? PerDay, decimal? LeftForSavings,
    decimal SavedSoFar, BudgetTotal Total);

/// <summary>No amount goes back to the one worked out for you, from the current month on</summary>
public sealed record SetBudgetAmountRequest(decimal? Amount);

public static class MonthBudgetEndpoints
{
    public static void MapMonthBudgetEndpoints(this IEndpointRouteBuilder budgets)
    {
        budgets.MapGet("/month", GetMonthBudget).WithName("GetMonthBudget");
        budgets.MapGet("/months", ListMonths).WithName("ListBudgetMonths");
        budgets.MapPut("/amounts/{kind}", SetAmount).WithName("SetBudgetAmount");
        budgets.MapPut("/everything-else", SetEverythingElse).WithName("SetEverythingElse");
        budgets.MapDelete("/amounts/{kind}", UndoFirstChange).WithName("UndoFirstBudgetAmountChange");
    }

    /// <summary>The month's budget, with actuals counted up to today</summary>
    private static async Task<Results<Ok<MonthBudgetResponse>, ValidationProblem>> GetMonthBudget(
        DateOnly month, DateOnly today, AppDbContext db, CancellationToken ct)
    {
        if (MonthlyAmounts.FirstDay(month) > MonthlyAmounts.FirstDay(today))
            return Refused("month", "The month must not be after today");
        return TypedResults.Ok(await MonthAsync(month, today, db, ct));
    }

    /// <summary>The last twelve months, oldest first, from the one the ledger starts in</summary>
    private static async Task<Ok<List<BudgetMonth>>> ListMonths(DateOnly today, AppDbContext db, CancellationToken ct)
    {
        var current = MonthlyAmounts.FirstDay(today);
        var start = await MonthlyAmounts.LedgerStartAsync(db, ct) is { } day ? MonthlyAmounts.FirstDay(day) : current;
        var months = new List<BudgetMonth>();
        // shortcut: works out each month on its own, about five small queries each; one query over all months if this gets slow
        for (var month = current.AddMonths(-11); month <= current; month = month.AddMonths(1))
        {
            if (month < start && month != current)
                continue;
            var total = (await MonthAsync(month, today, db, ct)).Total;
            months.Add(new BudgetMonth(month, total.Budgeted, total.Actual));
        }
        return TypedResults.Ok(months);
    }

    private static async Task<MonthBudgetResponse> MonthAsync(DateOnly month, DateOnly today, AppDbContext db, CancellationToken ct)
    {
        var first = MonthlyAmounts.FirstDay(month);
        var current = MonthlyAmounts.FirstDay(today);
        var end = first == current ? today : first.AddMonths(1).AddDays(-1);

        var spending = await SpendingAsync(db, first, end, ct);
        var spent = spending.Where(s => s.CategoryId != null).ToDictionary(s => s.CategoryId!.Value, s => s.Spent);
        // A limit on a fixed cost is already inside Bills
        var limits = await FlexibleLimitsAsync(db, first, spent.ContainsKey, ct);

        var months = await db.Database.SqlQueryRaw<MonthTotals>($$"""
            SELECT date_trunc('month', "Date")::date AS "Month",
                   coalesce(sum("Amount") FILTER (WHERE "Kind" = 'Income'), 0) AS "Income",
                   coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Expense' AND "IsFixed"), 0) AS "Bills",
                   coalesce(-sum("Amount") FILTER (WHERE "Kind" = 'Expense' AND NOT "IsFixed"), 0) AS "Flexible"
              FROM {{LedgerReportLines.View}}
             WHERE "Date" BETWEEN @from AND @to AND {{LedgerReportLines.Budgeted}}
             GROUP BY 1
            """,
            new NpgsqlParameter("from", first.AddMonths(-Usual.MonthCount)),
            new NpgsqlParameter("to", end)).ToDictionaryAsync(m => m.Month, ct);
        var ledgerStart = await MonthlyAmounts.LedgerStartAsync(db, ct);
        var before = ledgerStart is { } start ? Usual.MonthsBefore(first, start) : [];
        var amounts = (await db.Set<BudgetAmount>().Where(a => a.Month <= first).ToListAsync(ct))
            .GroupBy(a => a.Kind)
            .ToDictionary(g => g.Key, g => g.MaxBy(a => a.Month)!.Amount);
        var now = months.GetValueOrDefault(first);

        BudgetLine Line(BudgetKind kind, Func<MonthTotals, decimal> of)
        {
            var chosen = amounts.GetValueOrDefault(kind);
            var usual = Usual.Average(before.Select(m => months.TryGetValue(m, out var totals) ? of(totals) : 0).ToList());
            var budgeted = chosen ?? (usual is { } average ? decimal.Round(average, 2, MidpointRounding.AwayFromZero) : null);
            var actual = now is null ? 0 : of(now);
            return new BudgetLine(budgeted, chosen is null && budgeted is not null, actual, budgeted - actual);
        }

        var income = Line(BudgetKind.Income, m => m.Income);
        var bills = Line(BudgetKind.Bills, m => m.Bills);
        var flexible = now?.Flexible ?? 0;
        var limited = limits.Sum(l => l.Limit);
        var set = amounts.GetValueOrDefault(BudgetKind.Spending);
        var rest = MonthlyBudget.EverythingElse(set ?? MonthlyBudget.DefaultSpending(income.Budgeted, bills.Budgeted), limited);
        var unbudgeted = spending.Where(s => !s.IsFixed && limits.All(l => l.CategoryId != s.CategoryId))
            .Select(s => new UnbudgetedCategory(s.CategoryId, s.Spent)).ToList();
        var restSpent = unbudgeted.Sum(c => c.Actual);
        var everythingElse = new BudgetLine(rest, set is null && rest is not null, restSpent, rest - restSpent, PerDay(rest - restSpent));
        var categories = limits
            .Select(l => (l.CategoryId, l.Limit, Spent: spent.GetValueOrDefault(l.CategoryId)))
            .Select(l => new BudgetCategory(l.CategoryId, l.Limit, l.Spent, l.Limit - l.Spent, PerDay(l.Limit - l.Spent)))
            .ToList();
        var spendingBudget = rest + limited;
        var left = spendingBudget - flexible;

        return new MonthBudgetResponse(first, income, bills, categories, everythingElse, unbudgeted, spendingBudget, flexible, left,
            PerDay(left), MonthlyBudget.LeftForSavings(income.Budgeted, bills.Budgeted, spendingBudget),
            income.Actual - bills.Actual - flexible,
            new BudgetTotal(bills.Budgeted + spendingBudget, bills.Actual + flexible, bills.Remaining + left));

        decimal? PerDay(decimal? remaining) => first == current && remaining is { } amount ? MonthlyBudget.PerDay(amount, today) : null;
    }

    /// <summary>Takes effect from the current month, so earlier months keep theirs</summary>
    private static async Task<Results<Ok<LimitChange>, ValidationProblem>> SetAmount(
        BudgetKind kind, SetBudgetAmountRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (!Enum.IsDefined(kind))
            return Refused("kind", "No such budget amount");
        if (request.Amount is { } amount && BudgetAmount.Problem(amount) is { } problem)
            return Refused("amount", problem);

        return TypedResults.Ok(await StoreAsync(db, kind, MonthlyAmounts.CurrentMonth(clock), request.Amount, ct));
    }

    /// <summary>Sets the spending budget to the limits plus this amount; the change it returns is the spending budget's, so Undo sets that</summary>
    private static async Task<Results<Ok<LimitChange>, ValidationProblem>> SetEverythingElse(
        SetBudgetAmountRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (request.Amount is { } amount && BudgetAmount.Problem(amount) is { } problem)
            return Refused("amount", problem);

        var month = MonthlyAmounts.CurrentMonth(clock);
        var spent = (await SpendingAsync(db, month, DateOnly.FromDateTime(clock.GetLocalNow().DateTime), ct)).Select(s => s.CategoryId).ToHashSet();
        var limited = (await FlexibleLimitsAsync(db, month, id => spent.Contains(id), ct)).Sum(l => l.Limit);
        return TypedResults.Ok(await StoreAsync(db, BudgetKind.Spending, month, request.Amount + limited, ct));
    }

    private static Task<LimitChange> StoreAsync(AppDbContext db, BudgetKind kind, DateOnly month, decimal? amount, CancellationToken ct) =>
        MonthlyAmounts.SetAsync(db, db.Set<BudgetAmount>().Where(a => a.Kind == kind), month, amount,
            () => new BudgetAmount { Id = Guid.CreateVersion7(), Kind = kind, Month = month, Amount = amount }, ct);

    /// <summary>What each category spent, most first</summary>
    private static Task<List<CategorySpent>> SpendingAsync(AppDbContext db, DateOnly from, DateOnly to, CancellationToken ct) =>
        db.Database.SqlQueryRaw<CategorySpent>($$"""
            SELECT "CategoryId", "IsFixed", -sum("Amount") AS "Spent"
              FROM {{LedgerReportLines.View}}
             WHERE "Kind" = 'Expense' AND "Date" BETWEEN @from AND @to AND {{LedgerReportLines.Budgeted}}
             GROUP BY "CategoryId", "IsFixed"
             ORDER BY "Spent" DESC
            """, new NpgsqlParameter("from", from), new NpgsqlParameter("to", to)).ToListAsync(ct);

    private static async Task<List<(Guid CategoryId, decimal Limit, bool IsFixed)>> FlexibleLimitsAsync(
        AppDbContext db, DateOnly month, Func<Guid, bool> spentIn, CancellationToken ct) =>
        (await CategoryLimitEndpoints.InMonthAsync(db, month, spentIn, ct)).Where(l => !l.IsFixed).ToList();

    /// <summary>Removes what was saved for the current month, so the earlier amount carries on</summary>
    private static async Task<NoContent> UndoFirstChange(BudgetKind kind, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        await MonthlyAmounts.UndoAsync(db, db.Set<BudgetAmount>().Where(a => a.Kind == kind), clock, ct);
        return TypedResults.NoContent();
    }

    private static ValidationProblem Refused(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    private sealed class CategorySpent
    {
        public Guid? CategoryId { get; init; }
        public bool IsFixed { get; init; }
        public decimal Spent { get; init; }
    }

    private sealed class MonthTotals
    {
        public DateOnly Month { get; init; }
        public decimal Income { get; init; }
        public decimal Bills { get; init; }
        public decimal Flexible { get; init; }
    }

}
