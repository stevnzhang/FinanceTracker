using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransfers;
using FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.TransactionHistory;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Modules.Ledger;

public static class LedgerModule
{
    public static void MapLedgerEndpoints(this IEndpointRouteBuilder app)
    {
        var ledger = app.MapGroup("/api")
            .AddEndpointFilter(ReportBrokenRules)
            .ProducesValidationProblem();

        ledger.MapAccountEndpoints();
        ledger.MapCategoryEndpoints();
        ledger.MapPayeeEndpoints();
        ledger.MapSearchTransactionsEndpoints();
        ledger.MapTransactionEndpoints();
        ledger.MapTransactionHistoryEndpoints();
        ledger.MapTransferEndpoints();
    }

    // A broken rule becomes a 400 naming the input at fault, so a screen can show it next to that input
    private static async ValueTask<object?> ReportBrokenRules(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (LedgerRuleException error)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { [error.Field] = [error.Message] });
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["That name is already in use"] });
        }
    }
}
