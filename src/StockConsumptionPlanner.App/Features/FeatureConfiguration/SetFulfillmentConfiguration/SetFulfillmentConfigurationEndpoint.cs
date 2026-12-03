using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentConfiguration;

public static class SetFulfillmentConfigurationEndpoint
{
    public static IEndpointRouteBuilder MapSetFulfillmentConfigurationEndpoint(
        this IEndpointRouteBuilder group)
    {
        group.MapPut("/fulfillment", HandleAsync);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        SetFulfillmentConfigurationRequest request,
        SetFulfillmentConfigurationHandler handler,
        CancellationToken cancellationToken)
    {
        FeatureConfigurationResult<FulfillmentConfigurationDto> result =
            await handler.HandleAsync(request, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.Error!.ToHttpResult();
    }
}
