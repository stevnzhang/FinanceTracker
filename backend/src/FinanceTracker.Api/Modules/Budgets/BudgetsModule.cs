using FinanceTracker.Api.Modules.Budgets.Features.CategoryLimits;

namespace FinanceTracker.Api.Modules.Budgets;

public static class BudgetsModule
{
    public static void MapBudgetsEndpoints(this IEndpointRouteBuilder app)
    {
        var budgets = app.MapGroup("/api/budgets").WithTags("Budgets").ProducesValidationProblem();
        budgets.MapCategoryLimitEndpoints();
    }
}
