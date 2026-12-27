namespace FinanceTracker.Api.Modules.Ledger.Domain;

/// <summary>Whether you have looked at a transaction; it changes no total. Skipped means left for later</summary>
public enum ReviewStatus { Unreviewed, Reviewed, Skipped }
