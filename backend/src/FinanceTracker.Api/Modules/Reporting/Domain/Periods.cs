namespace FinanceTracker.Api.Modules.Reporting.Domain;

/// <summary>Weeks start on Sunday, like the app's calendar</summary>
public enum PeriodKind { Week, Month, Year }

/// <summary>Calendar weeks, months and years; the one still running ends today</summary>
public static class Periods
{
    public static DateOnly Start(PeriodKind kind, DateOnly day) => kind switch
    {
        PeriodKind.Week => day.AddDays(-(int)day.DayOfWeek),
        PeriodKind.Month => new DateOnly(day.Year, day.Month, 1),
        _ => new DateOnly(day.Year, 1, 1),
    };

    /// <summary>The same day a number of periods away, or the month's last day if it is shorter</summary>
    public static DateOnly Step(PeriodKind kind, DateOnly day, int periods) => kind switch
    {
        PeriodKind.Week => day.AddDays(7 * periods),
        PeriodKind.Month => day.AddMonths(periods),
        _ => day.AddYears(periods),
    };

    /// <summary>The period a day falls in</summary>
    public static (DateOnly From, DateOnly To) Of(PeriodKind kind, DateOnly day, DateOnly today)
    {
        var from = Start(kind, day);
        var end = Step(kind, from, 1).AddDays(-1);
        return (from, end < today ? end : today);
    }

    /// <summary>The whole period before, or the part of it up to the same day while this one is unfinished</summary>
    public static (DateOnly From, DateOnly To) Before(PeriodKind kind, DateOnly day, DateOnly today)
    {
        var (from, to) = Of(kind, day, today);
        var finished = to.AddDays(1) == Step(kind, from, 1);
        return (Step(kind, from, -1), finished ? from.AddDays(-1) : Step(kind, to, -1));
    }
}
