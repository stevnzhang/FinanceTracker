using System.Globalization;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>The date formats a file can use; the month-first one is preferred when a file fits several</summary>
public static class DateLayouts
{
    public const string MonthFirst = "M/d/yyyy";
    public const string Iso = "yyyy-MM-dd";
    public const string DayFirst = "d/M/yyyy";

    public static IReadOnlyList<string> Supported { get; } = [MonthFirst, Iso, DayFirst];

    public static bool TryParse(string? value, string layout, out DateOnly date) =>
        DateOnly.TryParseExact(value?.Trim(), layout, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    public static DateOnly Parse(string value, string layout)
    {
        if (!Supported.Contains(layout))
            throw new ImportFileException("That date format is not supported");
        if (!TryParse(value, layout, out var date))
            throw new ImportFileException("A date could not be read");
        return date;
    }

    /// <summary>The first layout that reads every non-blank value, or the month-first one when none does</summary>
    public static string Detect(IEnumerable<string> values)
    {
        var samples = values.Where(v => !string.IsNullOrWhiteSpace(v)).ToList();
        if (samples.Count == 0)
            return MonthFirst;
        return Supported.FirstOrDefault(layout => samples.All(v => TryParse(v, layout, out _))) ?? MonthFirst;
    }
}
