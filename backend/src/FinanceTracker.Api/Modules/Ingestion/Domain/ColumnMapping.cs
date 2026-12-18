namespace FinanceTracker.Api.Modules.Ingestion.Domain;

public enum ColumnRole { Date, Description, Amount, MoneyOut, MoneyIn, Ignore, Category }

/// <summary>What each column of a file means, how its amounts are signed and how its dates are written</summary>
public sealed record ColumnMapping(IReadOnlyList<ColumnRole> Roles, bool PurchasesPositive, string DateLayout)
{
    /// <summary>A date, a description, and either one Amount or both MoneyOut and MoneyIn; each role at most once, Category optional</summary>
    public bool IsComplete
    {
        get
        {
            int Count(ColumnRole role) => Roles.Count(r => r == role);
            var (date, description, amount, moneyOut, moneyIn) =
                (Count(ColumnRole.Date), Count(ColumnRole.Description), Count(ColumnRole.Amount),
                 Count(ColumnRole.MoneyOut), Count(ColumnRole.MoneyIn));
            if (date != 1 || description != 1 || amount > 1 || moneyOut > 1 || moneyIn > 1 || Count(ColumnRole.Category) > 1)
                return false;
            return amount == 1 ? moneyOut == 0 && moneyIn == 0 : moneyOut == 1 && moneyIn == 1;
        }
    }
}
