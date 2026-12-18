using FinanceTracker.Api.Modules.Ingestion.Features.ImportFiles;
using FinanceTracker.Api.Modules.Ingestion.Features.ImportFormats;
using FinanceTracker.Api.Modules.Ingestion.Features.Inbox;
using FinanceTracker.Api.Modules.Ingestion.Features.ManageImports;

namespace FinanceTracker.Api.Modules.Ingestion;

public static class IngestionModule
{
    public static void AddIngestion(this IServiceCollection services)
    {
        services.AddScoped<ImportPlanner>();
        services.AddScoped<MergeFinder>();
    }

    public static void MapIngestionEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").ProducesValidationProblem();
        api.MapImportEndpoints();
        api.MapManageImportsEndpoints();
        api.MapImportFormatEndpoints();
        api.MapInboxEndpoints();
    }
}
