using System.Net.Http.Json;
using FinanceTracker.Api.Modules.Reporting.Features.AccountBalances;
using FinanceTracker.Api.Modules.Reporting.Features.PeriodSummary;
using FinanceTracker.Tests.Ledger;

namespace FinanceTracker.Tests.Reporting;

/// <summary>Calls the reports API the way the frontend does</summary>
internal static class ReportsApi
{
    public static async Task<PeriodSummaryResponse> SummaryAsync(this HttpClient api, DateOnly from, DateOnly to) =>
        (await api.GetFromJsonAsync<PeriodSummaryResponse>($"/api/reports/summary?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}", LedgerApi.Json))!;

    public static async Task<AccountBalancesResponse> BalancesAsync(this HttpClient api, DateOnly asOf) =>
        (await api.GetFromJsonAsync<AccountBalancesResponse>($"/api/reports/balances?asOf={asOf:yyyy-MM-dd}", LedgerApi.Json))!;
}
