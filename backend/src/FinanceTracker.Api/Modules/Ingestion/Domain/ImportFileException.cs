namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>A file that cannot be read as an import; the message is safe to show to the user</summary>
public sealed class ImportFileException(string message) : Exception(message);
