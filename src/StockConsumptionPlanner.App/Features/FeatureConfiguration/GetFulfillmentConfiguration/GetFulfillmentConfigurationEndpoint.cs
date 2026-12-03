namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.GetFulfillmentConfiguration;

public static class GetFulfillmentConfigurationEndpoint
{
    public static IEndpointRouteBuilder MapGetFulfillmentConfigurationEndpoint(
        this IEndpointRouteBuilder group)
    {
        group.MapGet("/fulfillment", HandleAsync);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        GetFulfillmentConfigurationHandler handler,
        CancellationToken cancellationToken)
    {
        return Results.Ok(await handler.GetAsync(cancellationToken));
    }
}
