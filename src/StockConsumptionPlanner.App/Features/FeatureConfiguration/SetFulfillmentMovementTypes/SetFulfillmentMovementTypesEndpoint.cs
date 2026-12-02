using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentMovementTypes;

public static class SetFulfillmentMovementTypesEndpoint
{
    public static IEndpointRouteBuilder MapSetFulfillmentMovementTypesEndpoint(
        this IEndpointRouteBuilder group)
    {
        group.MapPut("/fulfillment-movement-types", HandleAsync);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        SetFulfillmentMovementTypesRequest request,
        SetFulfillmentMovementTypesHandler handler,
        CancellationToken cancellationToken)
    {
        FeatureConfigurationResult<FulfillmentMovementTypesDto> result =
            await handler.HandleAsync(request, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.Error!.ToHttpResult();
    }
}
