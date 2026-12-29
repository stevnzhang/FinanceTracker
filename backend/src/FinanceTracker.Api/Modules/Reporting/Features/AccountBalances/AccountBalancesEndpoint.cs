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

    /// <summary>
    /// Every account with a transaction on or before asOf, opening balance included. A connected account has the bank's number,
    /// less what was dated after asOf when asOf is in the past; pending charges are in none
    /// </summary>
    private static async Task<Ok<AccountBalancesResponse>> GetAccountBalances(DateOnly asOf, AppDbContext db, TimeProvider clock)
    {
        var rows = await db.Database.SqlQueryRaw<BalanceRow>($$"""
            SELECT "AccountId", "Balance",
                   sum(CASE WHEN "AccountClass" = 'Asset' THEN "Balance" ELSE 0 END) OVER () AS "AssetTotal",
                   -sum(CASE WHEN "AccountClass" = 'Liability' THEN "Balance" ELSE 0 END) OVER () AS "Owed",
                   sum("Balance") OVER () AS "NetWorth"
              FROM (SELECT "AccountId", "AccountClass",
                           coalesce("AccountBankBalance" - coalesce(sum("Amount") FILTER (WHERE "Date" > @asOf AND "Date" <= @today AND NOT "IsPending"), 0),
                                    sum("Amount") FILTER (WHERE "Date" <= @asOf AND NOT "IsPending")) AS "Balance"
                      FROM {{LedgerReportLines.View}}
                     GROUP BY "AccountId", "AccountClass", "AccountBankBalance"
                    HAVING bool_or("Date" <= @asOf AND NOT "IsPending")) accounts
            """, new NpgsqlParameter("asOf", asOf), new NpgsqlParameter("today", DateOnly.FromDateTime(clock.GetLocalNow().DateTime))).ToListAsync();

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
