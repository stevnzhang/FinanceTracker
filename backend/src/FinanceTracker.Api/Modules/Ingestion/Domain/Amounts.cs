using System.Globalization;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>Reads the money amounts banks write in CSV files</summary>
public static class Amounts
{
    /// <summary>The amount, or null when blank; throws ImportFileException for anything else that is not an amount</summary>
    public static decimal? Parse(string? text)
    {
        var s = text?.Replace("$", "").Trim() ?? "";
        if (s.Length == 0)
            return null;

        var negative = false;
        if (s.StartsWith('(') && s.EndsWith(')'))
        {
            negative = true;
            s = s[1..^1].Trim();
        }
        if (s.Length > 0 && s[0] is '-' or '−' or '–' or '+')
        {
            negative ^= s[0] != '+';
            s = s[1..].Trim();
        }
        s = s.Replace(",", "").Replace(" ", "");

        const NumberStyles style = NumberStyles.AllowDecimalPoint;
        if (s.Length == 0 || !decimal.TryParse(s, style, CultureInfo.InvariantCulture, out var value))
            throw new ImportFileException("An amount could not be read");
        if (decimal.Round(value, 2) != value)
            throw new ImportFileException("An amount has more than 2 decimal places");
        return negative ? -value : value;
    }
}
