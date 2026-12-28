namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>Where a charge is left out: Budget still counts it as spending, Everything counts it only in balances</summary>
public enum IgnoredFrom { None, Budget, Everything }
