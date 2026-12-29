using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Modules.Recurring.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Modules.Recurring.Features.Items;

/// <summary>A detected group with the owner's changes applied; Sign is -1 for money out; Paid are the charges that paid it, Charges all that count and LeftOut those ignored from everything, oldest first</summary>
internal sealed record Group(
    string Key, string Name, Guid AccountId, Guid? PayeeId, Guid? TransferAccountId, Guid? CategoryId, RecurringType Type,
    RecurringFrequency Frequency, int UsualDay, int Sign, decimal Amount, DateOnly NextDate, IReadOnlyList<Charge> Paid,
    IReadOnlyList<RecurringCharge> Charges, IReadOnlyList<RecurringCharge> LeftOut, RecurringSetting? Setting)
{
    public bool Inactive(DateOnly today) => RecurringSchedule.IsInactive(NextDate, Frequency, UsualDay, today);

    public decimal Yearly => Amount * RecurringSchedule.PerYear(Frequency);

    /// <summary>Its expected dates from the next one through the given day</summary>
    public IEnumerable<DateOnly> Due(DateOnly until)
    {
        for (var date = NextDate; date <= until; date = RecurringSchedule.After(date, 1, Frequency, UsualDay))
            yield return date;
    }
}

/// <summary>A stored change under the key it has now, hidden ones included even when nothing is detected for them</summary>
internal sealed record Stored(string Key, string Name, Guid AccountId, RecurringSetting Setting);

internal sealed record Recurring(List<Group> Groups, Dictionary<string, Stored> Settings);

/// <summary>Works the groups out of the ledger's report lines each time they are asked for</summary>
internal static class RecurringGroups
{
    private const string CardPaymentCategory = "Credit card payment";

    public static async Task<Recurring> LoadAsync(AppDbContext db, DateOnly today, CancellationToken ct)
    {
        var payees = (await LedgerNames.PayeesAsync(db, ct)).ToDictionary(p => p.Id);
        var accounts = (await LedgerNames.AccountsAsync(db, ct)).ToDictionary(a => a.Id);
        var categories = (await LedgerNames.CategoriesAsync(db, ct)).ToDictionary(c => c.Id);
        // shortcut: every line is read each time, cache the result if a long history makes Home slow
        var lines = await db.Database.SqlQueryRaw<Line>($$"""
            SELECT "TransactionId", "AccountId", "PayeeId", "Date", "DayOrder", "TransferGroupId", "TransferAccountId",
                   "CategoryId", "Kind", "IsFixed", "Amount",
                   {{LedgerReportLines.Counted}} AS "Counted", NOT ({{LedgerReportLines.Budgeted}}) AS "Ignored"
              FROM {{LedgerReportLines.View}}
             WHERE "Date" <= @today AND "Kind" <> 'Equity'
            """, new NpgsqlParameter("today", today)).ToListAsync(ct);

        // A split is one charge, described by its largest line
        var charges = lines.GroupBy(l => l.TransactionId)
            .Select(g => g.MaxBy(l => Math.Abs(l.Amount))! with { Amount = g.Sum(l => l.Amount) });
        // A linked transfer is one charge, its paying side when that one counts
        charges = charges.GroupBy(c => c.TransferGroupId ?? c.TransactionId).Select(g => g.MinBy(l => l.Amount)!);

        var settings = Resolve(await db.Set<RecurringSetting>().ToListAsync(ct), payees, accounts);
        var groups = new List<Group>();
        foreach (var group in charges.Where(c => c.Amount != 0).GroupBy(KeyOf).Where(g => g.Key != null))
        {
            var all = group.OrderBy(l => l.Date).ThenBy(l => l.DayOrder).ToList();
            var ordered = all.Where(l => l.Counted).ToList();
            if (ordered.Count == 0)
                continue;
            var latest = ordered[^1];
            var setting = settings.GetValueOrDefault(group.Key!)?.Setting;
            var transfer = latest.TransferGroupId != null && latest.TransferAccountId != null;
            var flexible = !transfer && latest.Kind == "Expense" && !latest.IsFixed;
            var expected = setting is { NextDate: { } date, NextDateAfter: { } after } ? (after, date) : ((DateOnly, DateOnly)?)null;
            var pattern = RecurringSchedule.Detect(
                ordered.Select(l => new Charge(l.Date, Math.Abs(l.Amount))).ToList(), flexible, setting?.Frequency, expected);
            if (pattern == null)
                continue;

            var (from, to) = transfer ? Sides(latest) : (latest.AccountId, (Guid?)null);
            var frequency = setting?.Frequency ?? pattern.Frequency;
            var next = setting?.NextDate is { } edited && setting.NextDateAfter == pattern.Last.Date
                ? edited
                : RecurringSchedule.After(pattern.Last.Date, 1, frequency, pattern.UsualDay);
            var chosen = setting?.CategoryId is { } stored && categories.TryGetValue(stored, out var found) ? found : null;
            while (chosen?.MergedIntoId is { } into && categories.TryGetValue(into, out var target))
                chosen = target;
            var categoryId = chosen?.Id ?? latest.CategoryId;
            var type = setting?.Type
                ?? (chosen is not null ? TypeOf(chosen, false) : (RecurringType?)null)
                ?? (transfer ? accounts[to!.Value].IsLiability ? RecurringType.CardPayment : RecurringType.Transfer
                    : latest.Kind == "Transfer" && accounts[latest.AccountId].IsLiability ? RecurringType.CardPayment
                    : latest.CategoryId is { } id && categories.TryGetValue(id, out var category) ? TypeOf(category, latest.Amount > 0)
                    : latest.Amount > 0 ? RecurringType.Income : RecurringType.Bill);
            groups.Add(new Group(
                group.Key!, transfer ? accounts[to!.Value].Name : payees[latest.PayeeId!.Value].Name, from,
                transfer ? null : latest.PayeeId, to, categoryId, type, frequency, pattern.UsualDay,
                transfer || latest.Amount < 0 ? -1 : 1, setting?.Amount ?? pattern.Last.Amount, next, pattern.Paid,
                ordered.Select(l => new RecurringCharge(l.TransactionId, l.Date, l.Amount, l.Ignored)).ToList(),
                all.Where(l => !l.Counted).Select(l => new RecurringCharge(l.TransactionId, l.Date, l.Amount, true)).ToList(), setting));
        }
        return new Recurring(groups, settings);
    }

    private static RecurringType TypeOf(LedgerCategory category, bool moneyIn) => category.Kind switch
    {
        "Income" => RecurringType.Income,
        "Transfer" => category.Name == CardPaymentCategory ? RecurringType.CardPayment : RecurringType.Transfer,
        _ => moneyIn ? RecurringType.Income : RecurringType.Bill,
    };

    private static (Guid From, Guid? To) Sides(Line leg) =>
        leg.Amount < 0 ? (leg.AccountId, leg.TransferAccountId) : (leg.TransferAccountId!.Value, leg.AccountId);

    // Payee, account and direction; a linked transfer has no payee and goes by its account pair
    private static string? KeyOf(Line line)
    {
        if (line.TransferGroupId != null && line.TransferAccountId != null)
        {
            var (from, to) = Sides(line);
            return $"t.{from:N}.{to:N}";
        }
        return line.PayeeId is { } payee ? PayeeKey(payee, line.AccountId, line.Amount > 0) : null;
    }

    private static string PayeeKey(Guid payee, Guid account, bool moneyIn) => $"p.{payee:N}.{account:N}.{(moneyIn ? "in" : "out")}";

    // Changes stored for a merged payee follow it, unless the payee it went into has its own
    private static Dictionary<string, Stored> Resolve(
        List<RecurringSetting> rows, Dictionary<Guid, LedgerPayee> payees, Dictionary<Guid, LedgerAccount> accounts)
    {
        var resolved = new List<Stored>();
        foreach (var row in rows)
        {
            var parts = row.Key.Split('.');
            if (parts[0] == "t")
            {
                var (from, to) = (Guid.Parse(parts[1]), Guid.Parse(parts[2]));
                if (accounts.TryGetValue(to, out var account))
                    resolved.Add(new(row.Key, account.Name, from, row));
                continue;
            }
            if (!payees.TryGetValue(Guid.Parse(parts[1]), out var payee))
                continue;
            while (payee.MergedIntoId is { } into && payees.TryGetValue(into, out var target))
                payee = target;
            var accountId = Guid.Parse(parts[2]);
            resolved.Add(new(PayeeKey(payee.Id, accountId, parts[3] == "in"), payee.Name, accountId, row));
        }
        return resolved.GroupBy(s => s.Key)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.Setting.Key == g.Key).ThenByDescending(s => s.Setting.UpdatedAt).First());
    }

    private sealed record Line
    {
        public Guid TransactionId { get; init; }
        public Guid AccountId { get; init; }
        public Guid? PayeeId { get; init; }
        public DateOnly Date { get; init; }
        public int DayOrder { get; init; }
        public Guid? TransferGroupId { get; init; }
        public Guid? TransferAccountId { get; init; }
        public Guid? CategoryId { get; init; }
        public string Kind { get; init; } = "";
        public bool IsFixed { get; init; }
        public decimal Amount { get; init; }
        public bool Counted { get; init; }
        public bool Ignored { get; init; }
    }
}
