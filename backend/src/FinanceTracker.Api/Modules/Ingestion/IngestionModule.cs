using FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;
using FinanceTracker.Api.Modules.Ingestion.Features.ImportFiles;
using FinanceTracker.Api.Modules.Ingestion.Features.ImportFormats;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ingestion.Features.ManageImports;
using FinanceTracker.Api.Modules.Ledger.Public;

namespace FinanceTracker.Api.Modules.Ingestion;

public static class IngestionModule
{
    public static void AddIngestion(this IServiceCollection services)
    {
        services.AddScoped<ImportPlanner>();
        services.AddScoped<MergeFinder>();
        services.AddHttpClient<PlaidClient>();
        services.AddScoped<BankSync>();
        services.AddSingleton<BankSyncGate>();
        services.AddHostedService<BankSyncJob>();
    }

    public static void MapIngestionEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").AddEndpointFilter(LedgerRuleFilter.ReportBrokenRules).ProducesValidationProblem();
        api.MapImportEndpoints();
        api.MapManageImportsEndpoints();
        api.MapImportFormatEndpoints();
        api.MapInboxEndpoints();
        api.MapBankConnectionEndpoints();
    }
}
