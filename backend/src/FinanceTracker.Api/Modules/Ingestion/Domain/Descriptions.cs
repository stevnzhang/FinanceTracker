using System.Net;
using System.Text.RegularExpressions;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>Cleans a bank description down to the part that names the merchant</summary>
public static partial class Descriptions
{
    /// <summary>Undoes what banks do to special characters: web codes such as &amp;amp; are read, a ? between letters was an apostrophe, and a ? on its own stood for a character that is lost</summary>
    public static string Repair(string text)
    {
        var s = LostApostrophe().Replace(WebUtility.HtmlDecode(text), "'");
        return LoneQuestionMark().Replace(s, "").Trim();
    }

    public static string Clean(string? description)
    {
        var s = (description ?? "").ToUpperInvariant();
        s = ReferenceTail().Replace(s, "");
        s = CheckoutPrefix().Replace(s.TrimStart(), "");
        s = StoreNumber().Replace(s, " ");
        s = BareNumber().Replace(s, " ");
        return Spaces().Replace(s, " ").Trim();
    }

    /// <summary>The part of a cleaned description a payee learns: before the first star (else after it), without words holding a digit</summary>
    public static string BankName(string cleaned)
    {
        var text = cleaned ?? "";
        var star = text.IndexOf('*');
        if (star >= 0)
            text = text[..star].Trim().Length > 0 ? text[..star] : text[(star + 1)..];

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !w.Any(char.IsDigit));
        var name = Limit(string.Join(' ', words));
        return name.Length > 0 ? name : Limit(Spaces().Replace(text, " ").Trim());
    }

    private static string Limit(string name) => name.Length <= MaxBankNameLength ? name : name[..MaxBankNameLength].TrimEnd();

    private const int MaxBankNameLength = 100;

    [GeneratedRegex(@"(?<=\p{L})\?(?=\p{L})")]
    private static partial Regex LostApostrophe();

    [GeneratedRegex(@"\s*(?<!\S)\?+(?!\S)")]
    private static partial Regex LoneQuestionMark();

    [GeneratedRegex(@"(WEB ID:|PPD ID:|TRANSACTION#:).*$")]
    private static partial Regex ReferenceTail();

    [GeneratedRegex(@"^(SQ\s*\*|TST\s*\*|SP\s)\s*")]
    private static partial Regex CheckoutPrefix();

    [GeneratedRegex(@"#\s*\d+")]
    private static partial Regex StoreNumber();

    [GeneratedRegex(@"(?<![\p{L}\d])\d{3,}(?![\p{L}\d])")]
    private static partial Regex BareNumber();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
