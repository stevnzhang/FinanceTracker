using FinanceTracker.Api.Modules.Recurring.Domain;
using static FinanceTracker.Api.Modules.Recurring.Domain.RecurringFrequency;

namespace FinanceTracker.Tests.Recurring;

public class RecurringScheduleTests
{
    private static DateOnly Day(int month, int day = 1, int year = 2027) => new(year, month, day);

    private static List<Charge> Every(DateOnly first, int days, params decimal[] amounts) =>
        amounts.Select((a, i) => new Charge(first.AddDays(i * days), a)).ToList();

    private static List<Charge> EachMonth(int day, params decimal[] amounts) =>
        amounts.Select((a, i) => new Charge(Day(1, day).AddMonths(i), a)).ToList();

    [Theory]
    [InlineData(7, Weekly)]
    [InlineData(14, Biweekly)]
    public void R70_Three_evenly_spaced_charges_are_recurring(int days, RecurringFrequency frequency)
    {
        Assert.Equal(frequency, RecurringSchedule.Detect(Every(Day(1, 4), days, 10, 10, 10), flexible: true)!.Frequency);
        Assert.Null(RecurringSchedule.Detect(Every(Day(1, 4), days, 10, 10), flexible: false));
    }

    [Fact]
    public void R70_Monthly_quarterly_and_yearly_have_their_own_tolerance()
    {
        Charge[] Charges(params DateOnly[] dates) => dates.Select(d => new Charge(d, 30)).ToArray();

        Assert.Equal(Monthly, RecurringSchedule.Detect(Charges(Day(1, 10), Day(2, 14), Day(3, 10)), false)!.Frequency);
        Assert.Null(RecurringSchedule.Detect(Charges(Day(1, 10), Day(2, 20), Day(3, 10)), false));
        Assert.Equal(Quarterly, RecurringSchedule.Detect(Charges(Day(1, 10), Day(4, 16), Day(7, 12)), false)!.Frequency);
        Assert.Equal(Yearly, RecurringSchedule.Detect(Charges(Day(3, 1, 2026), Day(3, 9)), true)!.Frequency);
        Assert.Null(RecurringSchedule.Detect(Charges(Day(3, 1, 2026), Day(3, 20)), false));
    }

    [Fact]
    public void R70_Weekly_groceries_are_not_listed_but_a_utility_bill_with_changing_amounts_is()
    {
        var groceries = Every(Day(1, 2), 7, 42.10m, 88.35m, 61.00m, 120.50m, 39.99m, 75.20m, 101.10m, 55.00m);
        Assert.Null(RecurringSchedule.Detect(groceries, flexible: true));

        var utility = EachMonth(12, 60, 110, 45, 98);
        Assert.Equal(Monthly, RecurringSchedule.Detect(utility, flexible: false)!.Frequency);
        Assert.Null(RecurringSchedule.Detect(utility, flexible: true));

        // Three even weeks by chance don't keep flexible spending listed once it varies again
        Assert.Null(RecurringSchedule.Detect(Every(Day(1, 2), 7, 50, 52, 51, 120), flexible: true));
    }

    [Fact]
    public void R71_The_next_date_keeps_the_usual_day_of_the_month()
    {
        var charges = new List<Charge> { new(Day(12, 31, 2026), 1), new(Day(1, 31), 1), new(Day(2, 28), 1) };
        var pattern = RecurringSchedule.Detect(charges, false)!;

        Assert.Equal(31, pattern.UsualDay);
        Assert.Equal(Day(3, 31), RecurringSchedule.After(pattern.Last.Date, 1, Monthly, pattern.UsualDay));
        Assert.Equal(Day(4, 30), RecurringSchedule.After(pattern.Last.Date, 2, Monthly, pattern.UsualDay));
        // A charge posted after the month turned doesn't skip that month's
        Assert.Equal(Day(3, 31), RecurringSchedule.After(Day(3, 2), 1, Monthly, 31));
        Assert.Equal(Day(1, 18), RecurringSchedule.After(Day(1, 4), 1, Biweekly, 4));
        Assert.Equal(Day(5, 15), RecurringSchedule.After(Day(2, 15), 1, Quarterly, 15));
        Assert.Equal(Day(2, 28), RecurringSchedule.After(Day(2, 29, 2028), 1, Yearly, 29).AddYears(-2));
    }

    [Fact]
    public void R72_A_missed_month_turns_inactive_and_a_new_charge_brings_it_back()
    {
        var charges = EachMonth(15, 20, 20, 20);
        var pattern = RecurringSchedule.Detect(charges, false)!;
        var next = RecurringSchedule.After(pattern.Last.Date, 1, Monthly, pattern.UsualDay);
        Assert.Equal(Day(4, 15), next);
        Assert.False(RecurringSchedule.IsInactive(next, Monthly, 15, Day(5, 15)));
        Assert.True(RecurringSchedule.IsInactive(next, Monthly, 15, Day(5, 16)));

        charges.Add(new(Day(5, 16), 22));
        Assert.Equal(Day(5, 16), RecurringSchedule.Detect(charges, false)!.Last.Date);
        Assert.Equal(Day(5, 16), RecurringSchedule.Detect(charges, true)!.Last.Date);
    }

    [Fact]
    public void R72_A_charge_off_the_schedule_pays_nothing()
    {
        var charges = EachMonth(15, 20, 20, 20);
        charges.Add(new(Day(3, 27), 20));
        Assert.Equal(Day(3, 15), RecurringSchedule.Detect(charges, false)!.Last.Date);

        // Unless it is on the date the owner gave
        Assert.Equal(Day(3, 27), RecurringSchedule.Detect(charges, false, expected: (Day(3, 15), Day(3, 28)))!.Last.Date);
    }
}
