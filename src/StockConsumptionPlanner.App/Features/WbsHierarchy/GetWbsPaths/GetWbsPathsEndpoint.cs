using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.GetWbsPaths;

public static class GetWbsPathsEndpoint
{
    public static IEndpointRouteBuilder MapGetWbsPathsEndpoint(this IEndpointRouteBuilder group)
    {
        group.MapGet("/paths", HandleAsync);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        GetWbsPathsHandler handler,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<WbsPathDto> paths = await handler.GetAsync(cancellationToken);
        return Results.Ok(paths);
    }
}
