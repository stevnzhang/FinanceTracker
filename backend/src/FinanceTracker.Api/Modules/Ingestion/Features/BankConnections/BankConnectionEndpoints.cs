using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Api.Modules.Ingestion.Features.BankConnections;

public sealed record BankConnectionResponse(Guid Id, string InstitutionName, DateTimeOffset CreatedAt);
public sealed record BankConnectionsResponse(bool Configured, List<BankConnectionResponse> Connections);
public sealed record LinkTokenResponse(string LinkToken);
public sealed record ConnectBankRequest(string PublicToken, string InstitutionName);

public static class BankConnectionEndpoints
{
    public static void MapBankConnectionEndpoints(this IEndpointRouteBuilder api)
    {
        var banks = api.MapGroup("/bank-connections").WithTags("Banks");
        banks.MapGet("", List).WithName("ListBankConnections");
        banks.MapPost("/link-token", CreateLinkToken).WithName("CreateBankLinkToken");
        banks.MapPost("", Connect).WithName("ConnectBank");
    }

    private static async Task<Ok<BankConnectionsResponse>> List(AppDbContext db, PlaidClient plaid, CancellationToken ct) =>
        TypedResults.Ok(new BankConnectionsResponse(plaid.Configured, await db.Set<BankConnection>()
            .OrderBy(c => c.CreatedAt)
            .Select(c => new BankConnectionResponse(c.Id, c.InstitutionName, c.CreatedAt))
            .ToListAsync(ct)));

    private static async Task<Results<Ok<LinkTokenResponse>, ValidationProblem>> CreateLinkToken(PlaidClient plaid, CancellationToken ct)
    {
        try
        {
            return TypedResults.Ok(new LinkTokenResponse(await plaid.CreateLinkTokenAsync(ct)));
        }
        catch (PlaidException error)
        {
            return Problem(error.Message);
        }
    }

    private static async Task<Results<NoContent, ValidationProblem>> Connect(
        ConnectBankRequest request, AppDbContext db, PlaidClient plaid, IDataProtectionProvider protection, CancellationToken ct)
    {
        var name = request.InstitutionName.Trim();
        if (name.Length is 0 or > BankConnection.MaxNameLength)
            return Problem("The bank needs a name");
        try
        {
            var item = await plaid.ExchangeAsync(request.PublicToken, ct);
            db.Add(new BankConnection
            {
                Id = Guid.CreateVersion7(),
                PlaidItemId = item.ItemId,
                InstitutionName = name,
                ProtectedAccessToken = protection.CreateProtector("Plaid.AccessToken").Protect(item.AccessToken),
            });
            await db.SaveChangesAsync(ct);
            return TypedResults.NoContent();
        }
        catch (PlaidException error)
        {
            return Problem(error.Message);
        }
    }

    private static ValidationProblem Problem(string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["bank"] = [message] });
}
