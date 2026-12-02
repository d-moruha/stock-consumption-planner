using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.GetHierarchy;

public static class GetHierarchyEndpoint
{
    public static IEndpointRouteBuilder MapGetHierarchyEndpoint(this IEndpointRouteBuilder group)
    {
        group.MapGet("/", HandleAsync);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        GetHierarchyHandler handler,
        CancellationToken cancellationToken)
    {
        WbsHierarchyDto hierarchy = await handler.GetAsync(cancellationToken);
        return Results.Ok(hierarchy);
    }
}
