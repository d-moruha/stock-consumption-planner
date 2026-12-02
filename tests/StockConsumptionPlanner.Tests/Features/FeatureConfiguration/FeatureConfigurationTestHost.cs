using StockConsumptionPlanner.App.Features.FeatureConfiguration;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.GetFulfillmentConfiguration;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentConfiguration;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Features.MaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;

namespace StockConsumptionPlanner.Tests.Features.FeatureConfiguration;

internal static class FeatureConfigurationTestHost
{
    public static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    public static Task<ConsumptionPlanTestHost> StartAsync()
    {
        return ConsumptionPlanTestHost.StartAsync(
            Now,
            services =>
            {
                services.AddMaterialDocumentsFeature();
                services.AddFeatureConfigurationFeature();
            });
    }

    public static Task ImportMovementsAsync(
        this ConsumptionPlanTestHost host,
        params (string MovementType, string? Text)[] movements)
    {
        List<Mb51Record> records = movements
            .Select((movement, index) => new Mb51Record
            {
                SourceRowNumber = index + 2,
                EntryDate = new DateOnly(2026, 11, 3),
                PostingDate = new DateOnly(2026, 11, 3),
                DocumentDate = new DateOnly(2026, 11, 3),
                MaterialDocument = $"49{index:D8}",
                MaterialDocumentItem = "0001",
                MaterialDocumentYear = 2026,
                Material = "1000123",
                MovementType = movement.MovementType,
                MovementTypeText = movement.Text,
                Quantity = -1m,
                BaseUnitOfMeasure = "ШТ"
            })
            .ToList();
        return host.Get<IMaterialDocumentRepository>().UpsertAsync(records, "mb51.xlsx");
    }

    public static Task<FulfillmentConfigurationDto> GetMovementTypesAsync(
        this ConsumptionPlanTestHost host)
    {
        return host.Get<GetFulfillmentConfigurationHandler>().GetAsync();
    }

    public static Task<FeatureConfigurationResult<FulfillmentConfigurationDto>>
        SetMovementTypesAsync(
        this ConsumptionPlanTestHost host,
        int revision,
        params string[] movementTypes)
    {
        return host.Get<SetFulfillmentConfigurationHandler>().HandleAsync(
            new SetFulfillmentConfigurationRequest(movementTypes, revision));
    }

    public static Task<FeatureConfigurationResult<FulfillmentConfigurationDto>>
        SetFulfillmentAsync(
        this ConsumptionPlanTestHost host,
        int revision,
        FulfillmentWbsMatching wbsMatching,
        int? wbsHierarchyLevel,
        params string[] movementTypes)
    {
        return host.Get<SetFulfillmentConfigurationHandler>().HandleAsync(
            new SetFulfillmentConfigurationRequest(
                movementTypes,
                revision,
                wbsMatching,
                wbsHierarchyLevel));
    }
}
