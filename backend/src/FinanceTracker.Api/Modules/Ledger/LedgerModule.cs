using FinanceTracker.Api.Modules.Ledger.Features.ManageAccounts;
using FinanceTracker.Api.Modules.Ledger.Features.ManageCategories;
using FinanceTracker.Api.Modules.Ledger.Features.ManagePayees;
using FinanceTracker.Api.Modules.Ledger.Features.ManageRules;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTags;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.ManageTransfers;
using FinanceTracker.Api.Modules.Ledger.Features.SearchTransactions;
using FinanceTracker.Api.Modules.Ledger.Features.TransactionHistory;
using FinanceTracker.Api.Modules.Ledger.Public;

namespace FinanceTracker.Api.Modules.Ledger;

public static class LedgerModule
{
    public static void MapLedgerEndpoints(this IEndpointRouteBuilder app)
    {
        var ledger = app.MapGroup("/api")
            .AddEndpointFilter(LedgerRuleFilter.ReportBrokenRules)
            .ProducesValidationProblem();

        ledger.MapAccountEndpoints();
        ledger.MapCategoryEndpoints();
        ledger.MapPayeeEndpoints();
        ledger.MapRuleEndpoints();
        ledger.MapTagEndpoints();
        ledger.MapSearchTransactionsEndpoints();
        ledger.MapNoteworthyEndpoint();
        ledger.MapTransactionEndpoints();
        ledger.MapTransactionHistoryEndpoints();
        ledger.MapTransferEndpoints();
    }
}
