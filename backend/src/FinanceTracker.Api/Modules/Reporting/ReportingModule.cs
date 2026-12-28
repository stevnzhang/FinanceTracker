using FinanceTracker.Api.Modules.Reporting.Features.AccountBalances;
using FinanceTracker.Api.Modules.Reporting.Features.MonthTrend;
using FinanceTracker.Api.Modules.Reporting.Features.PeriodSummary;
using FinanceTracker.Api.Modules.Reporting.Features.SpendingReport;

namespace FinanceTracker.Api.Modules.Reporting;

/// <summary>Read-only totals, computed in SQL from the ledger's report lines</summary>
public static class ReportingModule
{
    public static void MapReportingEndpoints(this IEndpointRouteBuilder app)
    {
        var reports = app.MapGroup("/api/reports").WithTags("Reports").ProducesValidationProblem();
        reports.MapPeriodSummaryEndpoint();
        reports.MapAccountBalancesEndpoint();
        reports.MapMonthTrendEndpoint();
        reports.MapSpendingReportEndpoint();
    }
}
