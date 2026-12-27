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

    /// <summary>The part of a cleaned description a payee learns: before the first star (else after it), without words holding a digit other than an account's last 4 or the phone number a payment went to</summary>
    public static string BankName(string cleaned)
    {
        var text = cleaned ?? "";
        text = CardUse().Replace(text, "").Trim();
        var star = text.IndexOf('*');
        if (star >= 0)
            text = text[..star].Trim().Length > 0 ? text[..star] : text[(star + 1)..];

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !w.Any(char.IsDigit) || KeptNumber().IsMatch(w));
        var name = Limit(string.Join(' ', words));
        return name.Length > 0 ? name : Limit(Spaces().Replace(text, " ").Trim());
    }

    /// <summary>The bank name a payee may learn: none for a payment that names nobody, since it would match every such payment</summary>
    public static string LearnedName(string cleaned)
    {
        var name = BankName(cleaned);
        return PaymentToNobody().IsMatch(name) ? "" : name;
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

    // Leaves the last 4 digits of an account, as in ...1234 or ENDING IN 1234, and a phone number standing for a person, as in PAYMENT TO 5550100123
    [GeneratedRegex(@"(?<![\p{L}\d])(?!(?<=\.\.|ENDING IN )\d{4}(?![\p{L}\d]))(?!(?<=PAYMENT (TO|FROM)\s+)\d{10,11}(?![\p{L}\d]))\d{3,}(?![\p{L}\d])")]
    private static partial Regex BareNumber();

    // Cleaning leaves a bare number this long only when it is an account's or a person's phone
    [GeneratedRegex(@"^((\.{2,})?\d{4}|\d{10,11})$")]
    private static partial Regex KeptNumber();

    [GeneratedRegex(@"\bPAYMENT (TO|FROM)$")]
    private static partial Regex PaymentToNobody();

    // How the card was used, such as Sig Pur or Pin Purchase
    [GeneratedRegex(@"(?<!\S)((SIG|PIN|POS) PUR(CHASE)?|PURCHASE-(SIG|PIN))(?!\S)")]
    private static partial Regex CardUse();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
