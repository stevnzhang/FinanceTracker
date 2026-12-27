using FinanceTracker.Api.Platform.Database;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>A bank connected through Plaid</summary>
public sealed class BankConnection : Record
{
    public const int MaxNameLength = 200;

    public required string PlaidItemId { get; set; }
    public required string InstitutionName { get; set; }
    public required string ProtectedAccessToken { get; set; }
}
