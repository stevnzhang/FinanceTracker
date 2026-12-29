using FinanceTracker.Api.Modules.Budgets.Features.CategoryLimits;
using FinanceTracker.Api.Modules.Budgets.Features.BudgetDetail;
using FinanceTracker.Api.Modules.Budgets.Features.MonthBudget;

namespace FinanceTracker.Api.Modules.Budgets;

public static class BudgetsModule
{
    public static void MapBudgetsEndpoints(this IEndpointRouteBuilder app)
    {
        var budgets = app.MapGroup("/api/budgets").WithTags("Budgets").ProducesValidationProblem();
        budgets.MapCategoryLimitEndpoints();
        budgets.MapMonthBudgetEndpoints();
        budgets.MapBudgetDetailEndpoint();
    }
}
