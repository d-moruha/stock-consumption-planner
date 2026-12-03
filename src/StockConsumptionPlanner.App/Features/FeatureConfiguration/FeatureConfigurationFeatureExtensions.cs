using Microsoft.Extensions.DependencyInjection.Extensions;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.GetFulfillmentConfiguration;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentConfiguration;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration;

public static class FeatureConfigurationFeatureExtensions
{
    public static IServiceCollection AddFeatureConfigurationFeature(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<GetFulfillmentConfigurationHandler>();
        services.AddSingleton<SetFulfillmentConfigurationHandler>();

        return services;
    }

    public static IEndpointRouteBuilder MapFeatureConfigurationEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/feature-configuration")
            .DisableAntiforgery();

        group.MapGetFulfillmentConfigurationEndpoint();
        group.MapSetFulfillmentConfigurationEndpoint();

        return endpoints;
    }
}
