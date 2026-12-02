namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.GetFulfillmentMovementTypes;

public static class GetFulfillmentMovementTypesEndpoint
{
    public static IEndpointRouteBuilder MapGetFulfillmentMovementTypesEndpoint(
        this IEndpointRouteBuilder group)
    {
        group.MapGet("/fulfillment-movement-types", HandleAsync);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        GetFulfillmentMovementTypesHandler handler,
        CancellationToken cancellationToken)
    {
        return Results.Ok(await handler.GetAsync(cancellationToken));
    }
}
