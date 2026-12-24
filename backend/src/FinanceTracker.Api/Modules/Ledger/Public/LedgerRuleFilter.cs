using FinanceTracker.Api.Modules.Ledger.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Modules.Ledger.Public;

/// <summary>Turns a broken ledger rule into a 400, for every module that calls the ledger</summary>
public static class LedgerRuleFilter
{
    // A broken rule becomes a 400 naming the input at fault, so a screen can show it next to that input
    public static async ValueTask<object?> ReportBrokenRules(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (LedgerRuleException error)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { [error.Field] = [error.Message] });
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } broken)
        {
            var message = broken.ConstraintName == "IX_Accounts_Name_LastFour"
                ? "Another account has that name and the same last 4 digits"
                : "That name is already in use";
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["name"] = [message] });
        }
    }
}
