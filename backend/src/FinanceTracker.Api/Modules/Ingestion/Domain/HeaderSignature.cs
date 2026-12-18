using System.Text.RegularExpressions;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>A key that recognises a file layout by its header row</summary>
public static partial class HeaderSignature
{
    public static string Of(IReadOnlyList<string> header) =>
        string.Join('|', header.Select(h => Spaces().Replace(h.Trim(), " ").ToLowerInvariant()));

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
