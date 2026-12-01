using Microsoft.Extensions.DependencyInjection.Extensions;
using StockConsumptionPlanner.App.Features.MaterialDocuments.ImportMaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.InspectMaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments;

public static class MaterialDocumentsFeatureExtensions
{
    public static IServiceCollection AddMaterialDocumentsFeature(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IMb51ExcelInspector, InspectMaterialDocumentsHandler>();
        services.AddSingleton<IMb51ExcelParser, Mb51WorkbookParser>();
        services.AddSingleton<IMaterialDocumentRepository, EfCoreMaterialDocumentRepository>();
        services.AddSingleton<IMaterialDocumentImporter, ImportMaterialDocumentsHandler>();

        return services;
    }

    public static IEndpointRouteBuilder MapMaterialDocumentEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/material-documents")
            .DisableAntiforgery();

        group.MapInspectMaterialDocumentsEndpoint();
        group.MapImportMaterialDocumentsEndpoint();

        return endpoints;
    }
}
