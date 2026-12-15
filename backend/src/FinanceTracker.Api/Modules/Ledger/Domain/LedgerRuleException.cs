namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>A request that breaks a ledger rule; Field names the input at fault</summary>
public sealed class LedgerRuleException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}

internal static class Names
{
    public const int MaxLength = 60;

    /// <summary>A trimmed, non-empty name of at most 60 characters</summary>
    public static string Clean(string? value, string field = "name")
    {
        var name = value?.Trim() ?? "";
        if (name.Length == 0)
            throw new LedgerRuleException(field, "Enter a name");
        if (name.Length > MaxLength)
            throw new LedgerRuleException(field, $"Use at most {MaxLength} characters");
        return name;
    }
}
