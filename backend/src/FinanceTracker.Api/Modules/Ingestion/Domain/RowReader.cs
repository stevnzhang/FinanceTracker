using System.Text;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>A row read from a file; Amount follows the account's point of view and Raw is the row as received</summary>
public sealed record ParsedRow(int Line, DateOnly Date, decimal Amount, string Description, string Raw, string? BankCategory = null);

/// <summary>Turns a file's rows into dated, signed amounts using the chosen columns</summary>
public static class RowReader
{
    public static IReadOnlyList<ParsedRow> Read(CsvTable table, ColumnMapping mapping)
    {
        if (!mapping.IsComplete)
            throw new ImportFileException("Pick the date, description and amount columns");

        int Column(ColumnRole role) => mapping.Roles.ToList().IndexOf(role);
        var (dateAt, descriptionAt, amountAt, outAt, inAt, categoryAt) =
            (Column(ColumnRole.Date), Column(ColumnRole.Description), Column(ColumnRole.Amount),
             Column(ColumnRole.MoneyOut), Column(ColumnRole.MoneyIn), Column(ColumnRole.Category));

        var rows = new List<ParsedRow>();
        for (var i = 0; i < table.Rows.Count; i++)
        {
            var fields = table.Rows[i];
            if (fields.All(string.IsNullOrWhiteSpace))
                continue;

            var line = table.LineOf(i);
            string Field(int index) => index >= 0 && index < fields.Count ? fields[index] : "";
            try
            {
                var date = DateLayouts.Parse(Field(dateAt), mapping.DateLayout);
                var amount = AmountOf(Field(amountAt), Field(outAt), Field(inAt), mapping, amountAt >= 0)
                    ?? throw new ImportFileException("A row has no amount");
                var bankCategory = Descriptions.Repair(Field(categoryAt));
                rows.Add(new ParsedRow(line, date, amount, Descriptions.Repair(Field(descriptionAt)), ToCsv(fields),
                    bankCategory.Length == 0 ? null : bankCategory));
            }
            catch (ImportFileException e)
            {
                throw new ImportFileException($"Line {line}: {e.Message}");
            }
        }
        return rows;
    }

    private static decimal? AmountOf(string amount, string moneyOut, string moneyIn, ColumnMapping mapping, bool hasAmount)
    {
        if (hasAmount)
        {
            var value = Amounts.Parse(amount);
            return value is null ? null : mapping.PurchasesPositive ? -value : value;
        }
        var (outValue, inValue) = (Amounts.Parse(moneyOut), Amounts.Parse(moneyIn));
        if (outValue is null && inValue is null)
            return null;
        return Math.Abs(inValue ?? 0m) - Math.Abs(outValue ?? 0m);
    }

    private static string ToCsv(IReadOnlyList<string> fields)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < fields.Count; i++)
        {
            if (i > 0) sb.Append(',');
            var f = fields[i];
            if (f.AsSpan().IndexOfAny(",\"\r\n") >= 0)
                sb.Append('"').Append(f.Replace("\"", "\"\"")).Append('"');
            else
                sb.Append(f);
        }
        return sb.ToString();
    }
}
