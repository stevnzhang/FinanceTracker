using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>A name a bank uses for a payee on its statements, in upper case; each name belongs to one payee</summary>
public sealed class PayeeBankName : Record
{
    public const int MaxLength = 100;

    public Guid PayeeId { get; set; }
    public string Name { get; set; } = "";
}
