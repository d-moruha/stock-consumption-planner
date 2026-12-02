using Microsoft.Extensions.DependencyInjection.Extensions;
using StockConsumptionPlanner.App.Features.WbsHierarchy.AssignWbsElements;
using StockConsumptionPlanner.App.Features.WbsHierarchy.GetHierarchy;
using StockConsumptionPlanner.App.Features.WbsHierarchy.GetRules;
using StockConsumptionPlanner.App.Features.WbsHierarchy.GetWbsElements;
using StockConsumptionPlanner.App.Features.WbsHierarchy.GetWbsPaths;
using StockConsumptionPlanner.App.Features.WbsHierarchy.ManageNodes;
using StockConsumptionPlanner.App.Features.WbsHierarchy.ManageRules;
using StockConsumptionPlanner.App.Features.WbsHierarchy.PreviewRule;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy;

/// <summary>Requires <c>AddStockReportFeature</c>, which registers persistence.</summary>
public static class WbsHierarchyFeatureExtensions
{
    public static IServiceCollection AddWbsHierarchyFeature(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(sp =>
        {
            IConfiguration runtimeConfig = sp.GetService<IConfiguration>() ?? configuration;
            WbsHierarchyOptions options = new();
            runtimeConfig.GetSection(WbsHierarchyOptions.SectionName).Bind(options);
            options.Validate();
            return options;
        });
        services.AddSingleton<WbsHierarchyReadModel>();

        services.AddSingleton<GetHierarchyHandler>();
        services.AddSingleton<ManageNodesHandler>();
        services.AddSingleton<GetWbsElementsHandler>();
        services.AddSingleton<AssignWbsElementsHandler>();
        services.AddSingleton<GetRulesHandler>();
        services.AddSingleton<ManageRulesHandler>();
        services.AddSingleton<PreviewRuleHandler>();
        services.AddSingleton<GetWbsPathsHandler>();

        return services;
    }

    public static IEndpointRouteBuilder MapWbsHierarchyEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/wbs-hierarchy")
            .DisableAntiforgery();

        group.MapGetHierarchyEndpoint();
        group.MapManageNodesEndpoints();
        group.MapGetWbsElementsEndpoint();
        group.MapAssignWbsElementsEndpoint();
        group.MapGetRulesEndpoint();
        group.MapManageRulesEndpoints();
        group.MapPreviewRuleEndpoint();
        group.MapGetWbsPathsEndpoint();

        return endpoints;
    }
}
