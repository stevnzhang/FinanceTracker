namespace FinanceTracker.Api.Modules.Recurring.Domain;

public enum RecurringFrequency { Weekly, Biweekly, Monthly, Quarterly, Yearly }

/// <summary>One charge of a group; Amount is positive</summary>
public sealed record Charge(DateOnly Date, decimal Amount);

/// <summary>A group that repeats: how often, on which day of the month, and the charges that paid it, oldest first</summary>
public sealed record Pattern(RecurringFrequency Frequency, int UsualDay, IReadOnlyList<Charge> Paid, decimal Median)
{
    public Charge Last => Paid[^1];
}

/// <summary>Finds repeating charges from their dates and amounts alone</summary>
public static class RecurringSchedule
{
    private const decimal Spread = 0.2m;

    private static readonly RecurringFrequency[] Shorter =
        [RecurringFrequency.Weekly, RecurringFrequency.Biweekly, RecurringFrequency.Monthly, RecurringFrequency.Quarterly];

    /// <summary>
    /// Replays a group's charges, oldest first. It repeats once the latest ones are evenly spaced; after that a charge on schedule, skipped periods included, pays it.
    /// Any other charge is ignored, except in a flexible category, where it ends the pattern so that everyday shopping doesn't stay listed
    /// </summary>
    public static Pattern? Detect(
        IReadOnlyList<Charge> charges, bool flexible, RecurringFrequency? frequency = null, (DateOnly After, DateOnly Date)? expected = null)
    {
        Pattern? pattern = null;
        var paid = new SortedSet<int>();
        for (var i = 0; i < charges.Count; i++)
        {
            var found = Shorter.Select(f => Evenly(charges, i, f, flexible)).FirstOrDefault(p => p != null);
            if (found == null && pattern != null && Pays(pattern, charges[i], flexible, frequency ?? pattern.Frequency, expected))
            {
                paid.Add(i);
                pattern = pattern with { Paid = paid.Select(n => charges[n]).ToList() };
                continue;
            }
            found ??= Evenly(charges, i, RecurringFrequency.Yearly, flexible);
            if (found != null)
            {
                paid.UnionWith(Enumerable.Range(i - found.Paid.Count + 1, found.Paid.Count));
                pattern = found with { Paid = paid.Select(n => charges[n]).ToList() };
            }
            else if (flexible)
            {
                pattern = null;
                paid.Clear();
            }
        }
        return pattern;
    }

    /// <summary>The date a number of periods after one, on the usual day of the month or its last day when that is shorter</summary>
    public static DateOnly After(DateOnly from, int periods, RecurringFrequency frequency, int usualDay)
    {
        if (frequency is RecurringFrequency.Weekly or RecurringFrequency.Biweekly)
            return from.AddDays(periods * (frequency == RecurringFrequency.Weekly ? 7 : 14));

        var target = from.AddMonths(periods * (12 / PerYear(frequency)));
        // The usual day nearest the plain date, so a charge posted a few days into the next month still counts for its own
        return Enumerable.Range(-1, 3)
            .Select(offset => target.AddMonths(offset))
            .Select(m => new DateOnly(m.Year, m.Month, Math.Min(usualDay, DateTime.DaysInMonth(m.Year, m.Month))))
            .MinBy(d => Math.Abs(d.DayNumber - target.DayNumber));
    }

    /// <summary>A whole period has passed since it was expected</summary>
    public static bool IsInactive(DateOnly expected, RecurringFrequency frequency, int usualDay, DateOnly today) =>
        today > After(expected, 1, frequency, usualDay);

    public static int PerYear(RecurringFrequency frequency) => frequency switch
    {
        RecurringFrequency.Weekly => 52,
        RecurringFrequency.Biweekly => 26,
        RecurringFrequency.Monthly => 12,
        RecurringFrequency.Quarterly => 4,
        _ => 1,
    };

    private static int Tolerance(RecurringFrequency frequency) => frequency switch
    {
        RecurringFrequency.Weekly => 1,
        RecurringFrequency.Biweekly => 2,
        RecurringFrequency.Monthly => 4,
        RecurringFrequency.Quarterly => 7,
        _ => 10,
    };

    private static bool Near(DateOnly a, DateOnly b, RecurringFrequency frequency) => Math.Abs(a.DayNumber - b.DayNumber) <= Tolerance(frequency);

    private static bool Close(decimal amount, decimal median) => Math.Abs(amount - median) <= median * Spread;

    // The pattern the charges ending at this one make, if the last three (two when yearly) are evenly spaced
    private static Pattern? Evenly(IReadOnlyList<Charge> charges, int end, RecurringFrequency frequency, bool flexible)
    {
        var count = frequency == RecurringFrequency.Yearly ? 2 : 3;
        if (end + 1 < count)
            return null;
        var window = charges.Skip(end + 1 - count).Take(count).ToList();
        var day = UsualDay(window);
        for (var i = 1; i < count; i++)
            if (!Near(window[i].Date, After(window[i - 1].Date, 1, frequency, day), frequency))
                return null;

        var sorted = window.Select(c => c.Amount).Order().ToList();
        var median = (sorted[(count - 1) / 2] + sorted[count / 2]) / 2;
        return !flexible || window.All(c => Close(c.Amount, median)) ? new Pattern(frequency, day, window, median) : null;
    }

    private static bool Pays(
        Pattern pattern, Charge charge, bool flexible, RecurringFrequency frequency, (DateOnly After, DateOnly Date)? expected)
    {
        if (flexible && !Close(charge.Amount, pattern.Median))
            return false;
        if (expected is { } e && e.After == pattern.Last.Date && Near(charge.Date, e.Date, frequency))
            return true;
        for (var periods = 1; ; periods++)
        {
            var due = After(pattern.Last.Date, periods, frequency, pattern.UsualDay);
            if (Near(charge.Date, due, frequency))
                return true;
            if (due > charge.Date)
                return false;
        }
    }

    // The day of the month most of these fall on, a month's last day also standing for any later one, so the 31st survives February
    private static int UsualDay(IReadOnlyList<Charge> charges)
    {
        bool Falls(DateOnly date, int day) => date.Day == day || day > date.Day && date.Day == DateTime.DaysInMonth(date.Year, date.Month);
        return charges.Select(c => c.Date.Day).Reverse().MaxBy(day => charges.Count(c => Falls(c.Date, day)));
    }
}
