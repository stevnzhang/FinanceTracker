namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>Suggests what each column means so the user only fixes what is wrong</summary>
public static class ColumnGuess
{
    public static ColumnMapping Guess(CsvTable table)
    {
        var names = table.Header.Select(h => h.Trim().ToLowerInvariant()).ToList();
        var roles = names.Select(_ => ColumnRole.Ignore).ToArray();

        var date = FirstMatch(names, n => n == "transaction date", n => n == "date", n => n == "trans date",
            n => n.Contains("date") && !n.Contains("post"), n => n.Contains("date"));
        var description = FirstMatch(names, n => n == "description", n => n.Contains("description"),
            n => n == "details", n => n is "payee" or "merchant" or "name");
        var amount = FirstMatch(names, n => n == "amount");

        if (date >= 0) roles[date] = ColumnRole.Date;
        if (description >= 0 && description != date) roles[description] = ColumnRole.Description;
        var category = FirstMatch(names, n => n == "category");
        if (amount >= 0) roles[amount] = ColumnRole.Amount;
        if (category >= 0 && roles[category] == ColumnRole.Ignore) roles[category] = ColumnRole.Category;

        var layout = date < 0
            ? DateLayouts.MonthFirst
            : DateLayouts.Detect(table.Rows.Select(r => date < r.Count ? r[date] : ""));
        return new ColumnMapping(roles, false, layout);
    }

    // The first column matching the earliest predicate, or -1
    private static int FirstMatch(List<string> names, params Func<string, bool>[] preferences)
    {
        foreach (var matches in preferences)
        {
            var index = names.FindIndex(n => matches(n));
            if (index >= 0)
                return index;
        }
        return -1;
    }
}
