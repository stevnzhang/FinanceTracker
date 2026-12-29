using FinanceTracker.Api.Modules.Recurring.Features.Items;

namespace FinanceTracker.Api.Modules.Recurring;

public static class RecurringModule
{
    public static void MapRecurringEndpoints(this IEndpointRouteBuilder app)
    {
        var recurring = app.MapGroup("/api/recurring").WithTags("Recurring").ProducesValidationProblem();
        recurring.MapRecurringItemEndpoints();
    }
}
