using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Modules.Reporting.Features.AccountBalances;

/// <summary>A card's balance is negative when money is owed</summary>
public sealed record AccountBalance(Guid AccountId, decimal Balance);

/// <summary>Balances at the end of a date; net worth adds up every account, though accounts tracked by balance have no balances to add yet</summary>
public sealed record AccountBalancesResponse(DateOnly AsOf, List<AccountBalance> Accounts, decimal NetWorth);

public static class AccountBalancesEndpoint
{
    public static void MapAccountBalancesEndpoint(this IEndpointRouteBuilder reports) =>
        reports.MapGet("/balances", GetAccountBalances).WithName("GetAccountBalances");

    /// <summary>Every account with a transaction on or before asOf, opening balance included</summary>
    private static async Task<Ok<AccountBalancesResponse>> GetAccountBalances(DateOnly asOf, AppDbContext db)
    {
        var rows = await db.Database.SqlQueryRaw<BalanceRow>($$"""
            SELECT "AccountId", sum("Amount") AS "Balance", sum(sum("Amount")) OVER () AS "NetWorth"
              FROM {{LedgerReportLines.View}}
             WHERE "Date" <= @asOf
             GROUP BY "AccountId"
            """, new NpgsqlParameter("asOf", asOf)).ToListAsync();

        return TypedResults.Ok(new AccountBalancesResponse(asOf,
            rows.Select(r => new AccountBalance(r.AccountId, r.Balance)).ToList(), rows.FirstOrDefault()?.NetWorth ?? 0));
    }

    private sealed class BalanceRow
    {
        public Guid AccountId { get; init; }
        public decimal Balance { get; init; }
        public decimal NetWorth { get; init; }
    }
}
