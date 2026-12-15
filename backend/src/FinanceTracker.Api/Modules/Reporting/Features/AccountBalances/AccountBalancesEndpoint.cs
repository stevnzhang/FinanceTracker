using FinanceTracker.Api.Modules.Ledger.Public;
using FinanceTracker.Api.Platform.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinanceTracker.Api.Modules.Reporting.Features.AccountBalances;

/// <summary>A card's balance is negative when money is owed</summary>
public sealed record AccountBalance(Guid AccountId, decimal Balance);

/// <summary>Balances at the end of a date; Balance adds up asset accounts, Owed is what liability accounts owe as a positive amount, and net worth is Balance minus Owed</summary>
public sealed record AccountBalancesResponse(DateOnly AsOf, List<AccountBalance> Accounts, decimal Balance, decimal Owed, decimal NetWorth);

public static class AccountBalancesEndpoint
{
    public static void MapAccountBalancesEndpoint(this IEndpointRouteBuilder reports) =>
        reports.MapGet("/balances", GetAccountBalances).WithName("GetAccountBalances");

    /// <summary>Every account with a transaction on or before asOf, opening balance included</summary>
    private static async Task<Ok<AccountBalancesResponse>> GetAccountBalances(DateOnly asOf, AppDbContext db)
    {
        var rows = await db.Database.SqlQueryRaw<BalanceRow>($$"""
            SELECT "AccountId", sum("Amount") AS "Balance",
                   sum(CASE WHEN "AccountClass" = 'Asset' THEN sum("Amount") ELSE 0 END) OVER () AS "AssetTotal",
                   -sum(CASE WHEN "AccountClass" = 'Liability' THEN sum("Amount") ELSE 0 END) OVER () AS "Owed",
                   sum(sum("Amount")) OVER () AS "NetWorth"
              FROM {{LedgerReportLines.View}}
             WHERE "Date" <= @asOf
             GROUP BY "AccountId", "AccountClass"
            """, new NpgsqlParameter("asOf", asOf)).ToListAsync();

        var totals = rows.FirstOrDefault();
        return TypedResults.Ok(new AccountBalancesResponse(asOf, rows.Select(r => new AccountBalance(r.AccountId, r.Balance)).ToList(),
            totals?.AssetTotal ?? 0, totals?.Owed ?? 0, totals?.NetWorth ?? 0));
    }

    private sealed class BalanceRow
    {
        public Guid AccountId { get; init; }
        public decimal Balance { get; init; }
        public decimal AssetTotal { get; init; }
        public decimal Owed { get; init; }
        public decimal NetWorth { get; init; }
    }
}
