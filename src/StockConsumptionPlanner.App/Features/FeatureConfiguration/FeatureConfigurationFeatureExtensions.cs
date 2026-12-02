using Microsoft.Extensions.DependencyInjection.Extensions;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.GetFulfillmentMovementTypes;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentMovementTypes;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration;

public static class FeatureConfigurationFeatureExtensions
{
    public static IServiceCollection AddFeatureConfigurationFeature(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<GetFulfillmentMovementTypesHandler>();
        services.AddSingleton<SetFulfillmentMovementTypesHandler>();

        return services;
    }

    public static IEndpointRouteBuilder MapFeatureConfigurationEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/feature-configuration")
            .DisableAntiforgery();

        group.MapGetFulfillmentMovementTypesEndpoint();
        group.MapSetFulfillmentMovementTypesEndpoint();

        return endpoints;
    }
}
