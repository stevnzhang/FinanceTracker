using System.Globalization;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;

public enum TransactionSort { Newest, Oldest, AmountHighToLow, AmountLowToHigh }

/// <summary>From and to are inclusive; isFixed keeps only fixed (true) or flexible (false) spending; q matches a payee's name, the notes or an exact amount; uncategorized keeps what still needs a category; ignored keeps what is ignored from everything; purchasesFrom keeps a payee's purchases, so money out that isn't ignored from everything; tagId keeps what has a part with the tag, and that part is the one the category, type and isFixed filters must hold for</summary>
public sealed record TransactionFilter(
    [FromQuery(Name = "from")] DateOnly? From, [FromQuery(Name = "to")] DateOnly? To,
    [FromQuery(Name = "accountId")] Guid? AccountId, [FromQuery(Name = "categoryId")] Guid? CategoryId,
    [FromQuery(Name = "type")] TransactionType? Type, [FromQuery(Name = "isFixed")] bool? IsFixed,
    [FromQuery(Name = "review")] ReviewStatus? Review, [FromQuery(Name = "q")] string? Q,
    [FromQuery(Name = "uncategorized")] bool? Uncategorized = null, [FromQuery(Name = "ignored")] bool? Ignored = null,
    [FromQuery(Name = "purchasesFrom")] Guid? PurchasesFrom = null, [FromQuery(Name = "tagId")] Guid? TagId = null);

/// <summary>One page of the list; next is the offset of the following page, empty after the last</summary>
public sealed record TransactionPage(List<TransactionResponse> Items, int? Next);

/// <summary>The transactions shown, a transfer pair counted once, and what the lines shown add up to, without those ignored from everything</summary>
public sealed record TransactionTotals(int Count, decimal Spent, decimal Income);

public static class SearchTransactionsEndpoints
{
    private const int DefaultLimit = 100;
    private const int MaxLimit = 500;

    public static void MapSearchTransactionsEndpoints(this IEndpointRouteBuilder api)
    {
        var search = api.MapGroup("/transactions/search").WithTags("Transactions");
        search.MapGet("", SearchTransactions).WithName("SearchTransactions");
        search.MapGet("/ids", GetSearchIds).WithName("GetSearchIds");
        search.MapGet("/totals", GetSearchTotals).WithName("GetSearchTotals");
    }

    /// <summary>Newest day first and each day in its saved order, unless sorted otherwise; one row per transfer unless an account is chosen</summary>
    private static async Task<Results<Ok<TransactionPage>, ValidationProblem>> SearchTransactions(
        [AsParameters] TransactionFilter filter, AppDbContext db, TransactionSort sort = TransactionSort.Newest, int offset = 0, int limit = DefaultLimit)
    {
        if (Refuse(filter) is { } problem)
            return problem;

        var take = Math.Clamp(limit, 1, MaxLimit);
        var skip = Math.Max(offset, 0);
        var page = await Sorted(await ShownAsync(db, filter), sort)
            .Include(t => t.AllLines)
            .Skip(skip)
            .Take(take + 1)
            .AsSplitQuery()
            .ToListAsync();

        var more = page.Count > take;
        return TypedResults.Ok(new TransactionPage(page.Take(take).Select(TransactionResponse.From).ToList(), more ? skip + take : null));
    }

    /// <summary>Every transaction the filters show, for marking them all at once</summary>
    private static async Task<Results<Ok<List<Guid>>, ValidationProblem>> GetSearchIds([AsParameters] TransactionFilter filter, AppDbContext db) =>
        Refuse(filter) is { } problem ? problem : TypedResults.Ok(await (await ShownAsync(db, filter)).Select(t => t.Id).ToListAsync());

    /// <summary>Totals of the whole filtered list, not just the rows loaded so far</summary>
    private static async Task<Results<Ok<TransactionTotals>, ValidationProblem>> GetSearchTotals([AsParameters] TransactionFilter filter, AppDbContext db)
    {
        if (Refuse(filter) is { } problem)
            return problem;

        var categories = await LedgerQueries.CategoriesAsync(db);
        var shown = await ShownAsync(db, filter);
        var lines = db.Set<TransactionLine>()
            .Where(l => shown.Where(t => t.Ignored != IgnoredFrom.Everything).Select(t => t.Id).Contains(l.TransactionId));
        if (filter.TagId is { } tagId)
            lines = lines.Where(l => l.TagIds.Contains(tagId));
        if (filter.CategoryId is { } categoryId)
            lines = lines.Where(l => l.CategoryId == categoryId);
        if (filter.Uncategorized == true)
            lines = lines.Where(l => l.CategoryId == null && l.DeletedAt == null);
        if (filter.Type is { } type)
            lines = OfType(lines, categories.Values, type);
        if (filter.IsFixed is { } isFixed)
            lines = Spending(lines, categories.Values, isFixed);

        var spending = TransactionTypes.CategoryIds(categories.Values, TransactionType.Spending);
        var income = TransactionTypes.CategoryIds(categories.Values, TransactionType.Income);
        var count = await shown.CountAsync();
        var spent = -await lines.Where(l => l.CategoryId == null || spending.Contains(l.CategoryId.Value)).SumAsync(l => l.Amount);
        var earned = await lines.Where(l => l.CategoryId != null && income.Contains(l.CategoryId.Value)).SumAsync(l => l.Amount);
        return TypedResults.Ok(new TransactionTotals(count, spent, earned));
    }

    private static ValidationProblem? Refuse(TransactionFilter filter) =>
        filter.From > filter.To
            ? TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["to"] = ["The end date must not be before the start date"] })
            : null;

    // The transactions the list shows for these filters, in no particular order
    internal static async Task<IQueryable<Transaction>> ShownAsync(AppDbContext db, TransactionFilter filter)
    {
        var all = db.Set<Transaction>();
        var shown = all.Where(t => !t.IsWaiting && (filter.From == null || t.Date >= filter.From) && (filter.To == null || t.Date <= filter.To));

        // With every account shown, a transfer between two tracked accounts appears once, as its outgoing side
        shown = filter.AccountId is { } accountId
            ? shown.Where(t => t.AccountId == accountId)
            : shown.Where(t => !(t.TransferGroupId != null && t.Amount > 0 && all.Any(o => o.TransferGroupId == t.TransferGroupId && o.Id != t.Id)));

        if (filter.Review is { } review)
            shown = shown.Where(t => t.Review == review);
        if (filter.CategoryId is { } categoryId)
            shown = shown.Where(t => t.AllLines.Any(l => l.CategoryId == categoryId));
        if (filter.Uncategorized == true)
            shown = shown.Where(t => t.Ignored != IgnoredFrom.Everything && t.AllLines.Any(l => l.CategoryId == null && l.DeletedAt == null));
        if (filter.Ignored == true)
            shown = shown.Where(t => t.Ignored == IgnoredFrom.Everything);
        if (filter.Type is { } type)
        {
            var ofType = OfType(db.Set<TransactionLine>(), (await LedgerQueries.CategoriesAsync(db)).Values, type);
            shown = shown.Where(t => ofType.Any(l => l.TransactionId == t.Id));
        }
        if (filter.IsFixed is { } isFixed)
        {
            var spending = Spending(db.Set<TransactionLine>(), (await LedgerQueries.CategoriesAsync(db)).Values, isFixed);
            shown = shown.Where(t => spending.Any(l => l.TransactionId == t.Id));
        }
        if (filter.PurchasesFrom is { } payeeId)
        {
            var categories = (await LedgerQueries.CategoriesAsync(db)).Values;
            var spending = filter.IsFixed is { } onlyFixed
                ? Spending(db.Set<TransactionLine>(), categories, onlyFixed)
                : OfType(db.Set<TransactionLine>(), categories, TransactionType.Spending);
            // A refund adds up to more than nothing
            shown = shown.Where(t => t.PayeeId == payeeId && t.Ignored != IgnoredFrom.Everything
                && spending.Where(l => l.TransactionId == t.Id && l.DeletedAt == null).Sum(l => l.Amount) < 0);
        }
        if (filter.TagId is { } tagId)
        {
            var tagged = db.Set<TransactionLine>().Where(l => l.TagIds.Contains(tagId));
            var categories = (await LedgerQueries.CategoriesAsync(db)).Values;
            if (filter.CategoryId is { } category)
                tagged = tagged.Where(l => l.CategoryId == category);
            if (filter.Uncategorized == true)
                tagged = tagged.Where(l => l.CategoryId == null);
            if (filter.Type is { } ofType)
                tagged = OfType(tagged, categories, ofType);
            if (filter.IsFixed is { } fixedOnly)
                tagged = Spending(tagged, categories, fixedOnly);
            shown = shown.Where(t => tagged.Any(l => l.TransactionId == t.Id && l.DeletedAt == null));
        }
        if (!string.IsNullOrWhiteSpace(filter.Q))
            shown = Matching(db, shown, filter.Q.Trim());
        return shown;
    }

    private static IQueryable<TransactionLine> OfType(IQueryable<TransactionLine> lines, IEnumerable<Category> categories, TransactionType type)
    {
        var ids = TransactionTypes.CategoryIds(categories, type);
        return type == TransactionType.Spending
            ? lines.Where(l => l.CategoryId == null || ids.Contains(l.CategoryId.Value))
            : lines.Where(l => l.CategoryId != null && ids.Contains(l.CategoryId.Value));
    }

    // A line with no category is flexible, as in every report
    private static IQueryable<TransactionLine> Spending(IQueryable<TransactionLine> lines, IEnumerable<Category> categories, bool isFixed)
    {
        var fixedIds = categories.Where(c => c.IsFixed).Select(c => c.Id).ToArray();
        return OfType(lines, categories, TransactionType.Spending)
            .Where(l => (l.CategoryId != null && fixedIds.Contains(l.CategoryId.Value)) == isFixed);
    }

    // Part of a payee's name or the notes, ignoring case; text that reads as an amount also finds that amount, in or out
    private static IQueryable<Transaction> Matching(AppDbContext db, IQueryable<Transaction> shown, string q)
    {
        var pattern = "%" + q.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        var payees = db.Set<Payee>().Where(p => EF.Functions.ILike(p.Name, pattern, "\\")).Select(p => p.Id);
        var amount = AsAmount(q);
        return shown.Where(t =>
            (t.PayeeId != null && payees.Contains(t.PayeeId.Value))
            || (t.Notes != null && EF.Functions.ILike(t.Notes, pattern, "\\"))
            || (amount != null && (t.Amount == amount || t.Amount == -amount)));
    }

    private static decimal? AsAmount(string q)
    {
        var digits = q.Replace("$", "").Replace(",", "").Replace(" ", "").TrimStart('+', '-', '−');
        return decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    internal static IQueryable<Transaction> Sorted(IQueryable<Transaction> shown, TransactionSort sort) => sort switch
    {
        TransactionSort.Oldest => shown.OrderBy(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id),
        TransactionSort.AmountHighToLow => shown.OrderByDescending(t => Math.Abs(t.Amount))
            .ThenByDescending(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id),
        TransactionSort.AmountLowToHigh => shown.OrderBy(t => Math.Abs(t.Amount))
            .ThenByDescending(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id),
        _ => shown.OrderByDescending(t => t.Date).ThenBy(t => t.DayOrder).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id),
    };
}
