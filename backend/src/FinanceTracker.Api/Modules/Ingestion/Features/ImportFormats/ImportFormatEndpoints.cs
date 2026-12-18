using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.ImportFormats;

/// <summary>An account whose CSV columns are remembered</summary>
public sealed record ImportFormatResponse(Guid AccountId);

public static class ImportFormatEndpoints
{
    public static void MapImportFormatEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/import-formats", ListFormats).WithName("ListImportFormats").WithTags("Imports");
        api.MapDelete("/accounts/{accountId:guid}/import-format", ForgetFormat).WithName("ForgetImportFormat").WithTags("Imports");
        api.MapPost("/accounts/{accountId:guid}/import-format/restore", RestoreFormat).WithName("RestoreImportFormat").WithTags("Imports");
    }

    private static async Task<Ok<List<ImportFormatResponse>>> ListFormats(AppDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await db.Set<ImportFormat>().Select(f => new ImportFormatResponse(f.AccountId)).ToListAsync(ct));

    /// <summary>Forgets the account's saved columns; the next file asks again</summary>
    private static async Task<Results<NoContent, NotFound>> ForgetFormat(Guid accountId, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Set<ImportFormat>().SingleOrDefaultAsync(f => f.AccountId == accountId, ct) is not { } format)
            return TypedResults.NotFound();
        format.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Brings back the columns forgotten last, unless the account has saved new ones since</summary>
    private static async Task<Results<NoContent, NotFound, ValidationProblem>> RestoreFormat(Guid accountId, AppDbContext db, CancellationToken ct)
    {
        if (await db.Set<ImportFormat>().AnyAsync(f => f.AccountId == accountId, ct))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["accountId"] = ["This account already has columns saved"] });

        var forgotten = await db.Set<ImportFormat>().IgnoreQueryFilters()
            .Where(f => f.AccountId == accountId && f.DeletedAt != null)
            .OrderByDescending(f => f.DeletedAt)
            .FirstOrDefaultAsync(ct);
        if (forgotten is null)
            return TypedResults.NotFound();
        forgotten.DeletedAt = null;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }
}
