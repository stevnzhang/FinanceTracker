using System.Globalization;
using FinanceTracker.Api.Modules.Ledger.Public;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>Why a category was suggested</summary>
public enum SuggestionReason { UsualForPayee, FromBank, NewPayee, None, Rule }

/// <summary>Where an imported row sits in the Inbox</summary>
public enum InboxSection { NeedsYou, LooksRight }

/// <summary>What the app makes of one imported row; a new payee has no id because it isn't created until the row is confirmed</summary>
public sealed record Suggestion(
    Guid? PayeeId, string PayeeName, bool IsNewPayee, bool IsSure, Guid? CategoryId, SuggestionReason Reason, Guid? TransferAccountId = null)
{
    public InboxSection Section => IsSure && Reason is SuggestionReason.UsualForPayee or SuggestionReason.Rule ? InboxSection.LooksRight : InboxSection.NeedsYou;
}

/// <summary>Works out the payee and category of an imported row from what the app has learned</summary>
public static class Matching
{
    private const int MinGuessLength = 4;
    public const int MaxPayeeNameLength = 60;

    /// <summary>A payee's usual transfer account is suggested unless it is the row's own account or has been archived</summary>
    public static Suggestion Suggest(
        string cleaned, string? bankCategory, IReadOnlyList<InboxPayee> payees, IReadOnlyList<InboxCategory> categories,
        Guid accountId, IReadOnlySet<Guid> activeAccountIds, string? merchantName = null)
    {
        var suggestion = FromText(cleaned, bankCategory, payees, categories, accountId, activeAccountIds);
        if (!suggestion.IsNewPayee || string.IsNullOrEmpty(merchantName))
            return suggestion;
        // The bank's merchant name may already be one of your payees, and is tidier than its text for a new one
        var named = FromText(Descriptions.Clean(merchantName), bankCategory, payees, categories, accountId, activeAccountIds);
        return named.IsNewPayee ? named with { PayeeName = merchantName } : named;
    }

    /// <summary>
    /// Puts what your rules decide over the guess: a rule's category is certain, and a payee it names brings that payee's usual
    /// category when no rule sets one. A guess that is a transfer stays as it is, rules and all
    /// </summary>
    public static (Suggestion Guess, RuleDecision Rule) WithRules(
        Suggestion guess, RuleBook rules, string? bankName, decimal amount, Guid accountId, DateOnly date,
        IReadOnlyList<InboxPayee> payees, IReadOnlyList<InboxCategory> categories)
    {
        if (guess.TransferAccountId != null || categories.Any(c => c.IsTransfer && c.Id == guess.CategoryId))
            return (guess, RuleDecision.None);
        var rule = rules.Decide(bankName, guess.PayeeName, amount, accountId, date);
        if (rule.PayeeName is { } name)
        {
            var named = payees.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            guess = guess with { PayeeId = named?.Id, PayeeName = name, IsNewPayee = named is null };
            if (named?.UsualCategoryId is { } usual && categories.Any(c => c.Id == usual))
                guess = guess with { CategoryId = usual, Reason = SuggestionReason.UsualForPayee };
        }
        if (rule.CategoryId is { } category)
            guess = guess with { CategoryId = category, IsSure = true, Reason = SuggestionReason.Rule };
        return (guess, rule);
    }

    private static Suggestion FromText(
        string cleaned, string? bankCategory, IReadOnlyList<InboxPayee> payees, IReadOnlyList<InboxCategory> categories,
        Guid accountId, IReadOnlySet<Guid> activeAccountIds)
    {
        var active = categories.ToDictionary(c => c.Id);
        var (payee, sure) = FindPayee(cleaned, payees);

        Guid? categoryId = null;
        Guid? transferAccountId = null;
        var reason = SuggestionReason.None;
        if (payee?.UsualTransferAccountId is { } account && account != accountId && activeAccountIds.Contains(account))
            (transferAccountId, reason) = (account, SuggestionReason.UsualForPayee);
        else if (payee?.UsualCategoryId is { } usual && active.ContainsKey(usual))
            (categoryId, reason) = (usual, SuggestionReason.UsualForPayee);
        else if (FromBank(bankCategory, categories) is { } bank)
            (categoryId, reason) = (bank.Id, SuggestionReason.FromBank);
        else if (payee is null)
            reason = SuggestionReason.NewPayee;

        return payee is null
            ? new Suggestion(null, NewPayeeName(cleaned), true, false, categoryId, reason)
            : new Suggestion(payee.Id, payee.Name, false, sure, categoryId, reason, transferAccountId);
    }

    /// <summary>The payee owning the longest bank name in the text, else the payee whose name starts the text, else none</summary>
    private static (InboxPayee? Payee, bool Sure) FindPayee(string cleaned, IReadOnlyList<InboxPayee> payees)
    {
        var padded = " " + cleaned + " ";
        var sure = payees
            .SelectMany(p => p.BankNames.Where(n => n.Length > 0).Select(n => (Payee: p, Name: n)))
            .Where(x => padded.Contains(" " + x.Name + " ", StringComparison.Ordinal))
            .OrderByDescending(x => x.Name.Length)
            .Select(x => x.Payee)
            .FirstOrDefault();
        if (sure is not null)
            return (sure, true);

        var letters = LettersAndDigits(cleaned);
        var guess = payees
            .Select(p => (Payee: p, Key: LettersAndDigits(p.Name)))
            .Where(x => x.Key.Length >= MinGuessLength && letters.StartsWith(x.Key, StringComparison.Ordinal))
            .OrderByDescending(x => x.Key.Length)
            .Select(x => x.Payee)
            .FirstOrDefault();
        return (guess, false);
    }

    private static InboxCategory? FromBank(string? bankCategory, IReadOnlyList<InboxCategory> categories)
    {
        var name = bankCategory?.Trim();
        return string.IsNullOrEmpty(name)
            ? null
            : categories.FirstOrDefault(c => string.Equals(c.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
    }

    private static string LettersAndDigits(string text) =>
        new(text.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private static string NewPayeeName(string cleaned)
    {
        var words = Descriptions.BankName(cleaned).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant());
        var name = string.Join(' ', words);
        return (name.Length <= MaxPayeeNameLength ? name : name[..MaxPayeeNameLength]).Trim();
    }
}
