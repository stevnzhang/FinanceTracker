using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Modules.Recurring.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FinanceTracker.Api.Modules.Recurring.Features.Items;

/// <summary>Amount is signed, negative for money out; Yearly is what it adds up to in a year, always positive</summary>
public sealed record RecurringItem(
    string Key, string Name, Guid AccountId, Guid? PayeeId, Guid? TransferAccountId, Guid? CategoryId, RecurringType Type,
    RecurringFrequency Frequency, decimal Amount, DateOnly LastDate, DateOnly NextDate, bool Inactive, decimal Yearly);

public sealed record UpcomingEntry(string Key, DateOnly Date);

/// <summary>Count and Total are the bills among the entries; card payments, income and transfers are listed but not added</summary>
public sealed record UpcomingSection(int Count, decimal Total, List<UpcomingEntry> Entries);

/// <summary>A coming day and what is expected on it</summary>
public sealed record UpcomingDay(DateOnly Date, List<string> Keys);

/// <summary>What the active items of a type add up to in a year</summary>
public sealed record TypeTotal(RecurringType Type, decimal Yearly);

public sealed record HiddenItem(string Key, string Name, Guid AccountId);

public sealed record RecurringResponse(
    List<RecurringItem> Items, List<UpcomingDay> Days, UpcomingSection NextSevenDays, UpcomingSection Later,
    List<TypeTotal> Totals, List<HiddenItem> Hidden);

/// <summary>A charge that was paid, or one still expected</summary>
public sealed record CalendarEntry(DateOnly Date, string Key, decimal Amount, bool Paid);

/// <summary>What an item's charges add up to in a month, always positive</summary>
public sealed record RecurringMonth(DateOnly Month, decimal Amount);

/// <summary>Amount is signed, negative for money out; Ignored is one left out of the budget or of everything</summary>
public sealed record RecurringCharge(Guid TransactionId, DateOnly Date, decimal Amount, bool Ignored);

/// <summary>Every charge, newest first, those ignored from everything listed but not added up, and the last 12 months, oldest first; Total is over the last Over of them, those since the first charge; Estimated is false once the next amount was edited</summary>
public sealed record RecurringHistory(bool Estimated, List<RecurringMonth> Months, decimal Total, int Over, List<RecurringCharge> Charges);

/// <summary>Only what is given changes; Amount is positive</summary>
public sealed record EditRecurringRequest(
    RecurringType? Type, Guid? CategoryId, RecurringFrequency? Frequency, decimal? Amount, DateOnly? NextDate);

public static class RecurringEndpoints
{
    private const decimal TooLarge = 1_000_000_000_000m;
    // More than the widest screen has room for
    private const int StripDays = 28;
    private const int HistoryMonths = 12;

    public static void MapRecurringItemEndpoints(this IEndpointRouteBuilder recurring)
    {
        recurring.MapGet("", ListRecurring).WithName("ListRecurring");
        recurring.MapGet("/calendar", GetCalendar).WithName("GetRecurringCalendar");
        recurring.MapGet("/{key}/history", GetHistory).WithName("GetRecurringHistory");
        recurring.MapPut("/{key}", Edit).WithName("EditRecurring");
        recurring.MapPost("/{key}/activate", Activate).WithName("ActivateRecurring");
        recurring.MapPost("/{key}/hide", Hide).WithName("HideRecurring");
        recurring.MapPost("/{key}/restore", Restore).WithName("RestoreRecurring");
    }

    private static async Task<Ok<RecurringResponse>> ListRecurring(DateOnly today, AppDbContext db, CancellationToken ct)
    {
        var (groups, settings) = await RecurringGroups.LoadAsync(db, today, ct);
        var shown = groups.Where(g => g.Setting?.Hidden != true).OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var active = shown.Where(g => !g.Inactive(today)).ToList();

        var days = Enumerable.Range(0, StripDays).Select(i => today.AddDays(i)).ToList();
        var due = active.SelectMany(g => g.Due(days[^1]).Select(date => (date, g.Key))).ToLookup(d => d.date, d => d.Key);

        var week = today.AddDays(6);
        var upcoming = active.OrderBy(g => g.NextDate).ToList();
        UpcomingSection Section(IEnumerable<Group> of)
        {
            var list = of.ToList();
            var bills = list.Where(g => g.Type == RecurringType.Bill).ToList();
            return new(bills.Count, bills.Sum(g => g.Amount), list.Select(g => new UpcomingEntry(g.Key, g.NextDate)).ToList());
        }

        return TypedResults.Ok(new RecurringResponse(
            shown.Select(g => new RecurringItem(
                g.Key, g.Name, g.AccountId, g.PayeeId, g.TransferAccountId, g.CategoryId, g.Type, g.Frequency,
                g.Sign * g.Amount, g.Paid[^1].Date, g.NextDate, g.Inactive(today), g.Yearly)).ToList(),
            days.Select(d => new UpcomingDay(d, due[d].ToList())).ToList(),
            Section(upcoming.Where(g => g.NextDate <= week)),
            Section(upcoming.Where(g => g.NextDate > week)),
            Enum.GetValues<RecurringType>().Select(t => new TypeTotal(t, active.Where(g => g.Type == t).Sum(g => g.Yearly))).ToList(),
            settings.Values.Where(s => s.Setting.Hidden).OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .Select(s => new HiddenItem(s.Key, s.Name, s.AccountId)).ToList()));
    }

    /// <summary>One month: the charges that paid an item, and the dates active items are still expected on</summary>
    private static async Task<Ok<List<CalendarEntry>>> GetCalendar(DateOnly month, DateOnly today, AppDbContext db, CancellationToken ct)
    {
        var first = new DateOnly(month.Year, month.Month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var (groups, _) = await RecurringGroups.LoadAsync(db, today, ct);
        var entries = new List<CalendarEntry>();
        foreach (var g in groups.Where(g => g.Setting?.Hidden != true))
        {
            entries.AddRange(g.Paid.Where(c => c.Date >= first && c.Date <= last)
                .Select(c => new CalendarEntry(c.Date, g.Key, g.Sign * c.Amount, true)));
            if (!g.Inactive(today))
                entries.AddRange(g.Due(last).Where(d => d >= first).Select(d => new CalendarEntry(d, g.Key, g.Sign * g.Amount, false)));
        }
        return TypedResults.Ok(entries.OrderBy(e => e.Date).ToList());
    }

    /// <summary>Everything charged by an item, on its schedule or not</summary>
    private static async Task<Results<Ok<RecurringHistory>, NotFound>> GetHistory(string key, DateOnly today, AppDbContext db, CancellationToken ct)
    {
        var (groups, _) = await RecurringGroups.LoadAsync(db, today, ct);
        if (groups.FirstOrDefault(g => g.Key == key) is not { } group)
            return TypedResults.NotFound();
        var byMonth = group.Charges.ToLookup(c => new DateOnly(c.Date.Year, c.Date.Month, 1), c => Math.Abs(c.Amount));
        var current = new DateOnly(today.Year, today.Month, 1);
        var months = Enumerable.Range(1 - HistoryMonths, HistoryMonths).Select(i => current.AddMonths(i))
            .Select(m => new RecurringMonth(m, byMonth[m].Sum())).ToList();
        var first = byMonth.Min(m => m.Key);
        return TypedResults.Ok(new RecurringHistory(
            group.Setting?.Amount == null, months, months.Sum(m => m.Amount), months.Count(m => m.Month >= first),
            group.Charges.Concat(group.LeftOut).Reverse().OrderByDescending(c => c.Date).ToList()));
    }

    /// <summary>Changes how an item is listed and what is expected of it; no past transaction changes</summary>
    private static async Task<Results<NoContent, NotFound, ValidationProblem>> Edit(
        string key, EditRecurringRequest request, DateOnly today, AppDbContext db, CancellationToken ct)
    {
        var recurring = await RecurringGroups.LoadAsync(db, today, ct);
        if (recurring.Groups.FirstOrDefault(g => g.Key == key) is not { } group)
            return TypedResults.NotFound();
        if (request.Amount is { } amount && (amount <= 0 || amount >= TooLarge || decimal.Round(amount, 2) != amount))
            return Refused("amount", "Enter an amount above zero in whole cents");
        if (request.NextDate is { } next && next <= group.Paid[^1].Date)
            return Refused("nextDate", "Pick a date after the last charge");
        if (request.CategoryId is { } categoryId && !(await LedgerNames.CategoriesAsync(db, ct)).Any(c => c.Id == categoryId && c.MergedIntoId == null))
            return Refused("categoryId", "Pick a category");

        var row = Row(db, recurring, key);
        if (request.CategoryId != null)
            (row.CategoryId, row.Type) = (request.CategoryId, request.Type);
        else
            row.Type = request.Type ?? row.Type;
        row.Frequency = request.Frequency ?? row.Frequency;
        row.Amount = request.Amount ?? row.Amount;
        if (request.NextDate != null)
            (row.NextDate, row.NextDateAfter) = (request.NextDate, group.Paid[^1].Date);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Expects an inactive item on its next usual day from today; an active one stays as it is</summary>
    private static async Task<Results<NoContent, NotFound>> Activate(string key, DateOnly today, AppDbContext db, CancellationToken ct)
    {
        var recurring = await RecurringGroups.LoadAsync(db, today, ct);
        if (recurring.Groups.FirstOrDefault(g => g.Key == key) is not { } group)
            return TypedResults.NotFound();
        if (group.Inactive(today))
        {
            var row = Row(db, recurring, key);
            (row.NextDate, row.NextDateAfter) = (group.Due(DateOnly.MaxValue).First(d => d >= today), group.Paid[^1].Date);
            await db.SaveChangesAsync(ct);
        }
        return TypedResults.NoContent();
    }

    private static Task<Results<NoContent, NotFound>> Hide(string key, DateOnly today, AppDbContext db, CancellationToken ct) =>
        SetHidden(key, true, today, db, ct);

    private static Task<Results<NoContent, NotFound>> Restore(string key, DateOnly today, AppDbContext db, CancellationToken ct) =>
        SetHidden(key, false, today, db, ct);

    private static async Task<Results<NoContent, NotFound>> SetHidden(string key, bool hidden, DateOnly today, AppDbContext db, CancellationToken ct)
    {
        var recurring = await RecurringGroups.LoadAsync(db, today, ct);
        if (!recurring.Settings.ContainsKey(key) && recurring.Groups.All(g => g.Key != key))
            return TypedResults.NotFound();
        Row(db, recurring, key).Hidden = hidden;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    // The row holding this group's changes, moved to its current key, or a new one
    private static RecurringSetting Row(AppDbContext db, Recurring recurring, string key)
    {
        if (recurring.Settings.GetValueOrDefault(key)?.Setting is { } row)
        {
            row.Key = key;
            return row;
        }
        row = new RecurringSetting { Id = Guid.CreateVersion7(), Key = key };
        db.Add(row);
        return row;
    }

    private static ValidationProblem Refused(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
