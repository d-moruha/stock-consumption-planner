using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.GetRules;

public static class GetRulesEndpoint
{
    public static IEndpointRouteBuilder MapGetRulesEndpoint(this IEndpointRouteBuilder group)
    {
        group.MapGet("/rules", HandleAsync);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        GetRulesHandler handler,
        CancellationToken cancellationToken)
    {
        WbsRulesDto rules = await handler.GetAsync(cancellationToken);
        return Results.Ok(rules);
    }
}
