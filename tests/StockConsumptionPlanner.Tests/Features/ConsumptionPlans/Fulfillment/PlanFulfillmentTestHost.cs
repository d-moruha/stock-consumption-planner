using Microsoft.Extensions.Configuration;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.CreatePlan;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.GetPlans;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.FeatureConfiguration;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentConfiguration;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Features.MaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy;
using StockConsumptionPlanner.App.Features.WbsHierarchy.AssignWbsElements;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.Tests.Features.FeatureConfiguration;

namespace StockConsumptionPlanner.Tests.Features.ConsumptionPlans.Fulfillment;

internal static class PlanFulfillmentTestHost
{
    public const string Batch = "261129/001";

    public const string PlanWbs = "PMO-UA10-25-D0100.01";

    public const string SiblingWbs = "PMO-UA10-25-D0100.02";

    public const string SameNodeWbs = "PMO-UA10-25-D0100.03";

    public const string UnmappedWbs = "PRI-UA10-25-D0200.01";

    public static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    public static readonly DateOnly December10 = new(2026, 12, 10);

    public static readonly DateTimeOffset AfterDecemberCloses =
        new(2027, 1, 16, 9, 0, 0, TimeSpan.Zero);

    private static int _nextDocument;

    public static Task<ConsumptionPlanTestHost> StartAsync()
    {
        IConfiguration configuration = new ConfigurationBuilder().Build();
        return ConsumptionPlanTestHost.StartAsync(
            Now,
            services =>
            {
                services.AddMaterialDocumentsFeature();
                services.AddFeatureConfigurationFeature();
                services.AddWbsHierarchyFeature(configuration);
            });
    }

    public static string MaterialOf(string document) => $"MAT-{document}";

    public static StockReportItem PlanStock(
        string document,
        string? batch = Batch,
        string? wbsElement = PlanWbs,
        int sourceRow = 2)
    {
        return ConsumptionPlanTestHost.Stock(document, 10m, sourceRow: sourceRow) with
        {
            BatchNumber = batch,
            WbsElement = wbsElement
        };
    }

    public static async Task ConfigureAsync(
        this ConsumptionPlanTestHost host,
        FulfillmentWbsMatching wbsMatching,
        int? wbsHierarchyLevel,
        params string[] movementTypes)
    {
        int revision = (await host.GetMovementTypesAsync()).Revision;
        FeatureConfigurationResult<FulfillmentConfigurationDto> result = await host
            .SetFulfillmentAsync(revision, wbsMatching, wbsHierarchyLevel, movementTypes);
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    public static async Task ConfigureWithClosingDayAsync(
        this ConsumptionPlanTestHost host,
        int closingDay,
        params string[] movementTypes)
    {
        int revision = (await host.GetMovementTypesAsync()).Revision;
        FeatureConfigurationResult<FulfillmentConfigurationDto> result = await host
            .Get<SetFulfillmentConfigurationHandler>()
            .HandleAsync(new SetFulfillmentConfigurationRequest(
                movementTypes,
                revision,
                FulfillmentClosingDay: closingDay));
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    public static void CloseDecember(this ConsumptionPlanTestHost host)
    {
        host.Clock.UtcNow = AfterDecemberCloses;
    }

    public static (PlanFulfillmentStatus, int, decimal, decimal) Summary(
        PlanFulfillmentDto? fulfillment)
    {
        Assert.NotNull(fulfillment);
        return (
            fulfillment.Status,
            fulfillment.MatchedDocumentItemCount,
            fulfillment.MatchedQuantity,
            fulfillment.FulfillmentPercent);
    }

    public static async Task<ConsumptionPlanDto> CreatePlanAsync(
        this ConsumptionPlanTestHost host,
        string document,
        int targetYear = 2026,
        int targetMonth = 12,
        decimal plannedQuantity = 1m)
    {
        ConsumptionPlanResult<ConsumptionPlanDto> result = await host.Get<CreatePlanHandler>()
            .HandleAsync(new CreateConsumptionPlanRequest(
                2026,
                document,
                "0001",
                targetYear,
                targetMonth,
                plannedQuantity));
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value!;
    }

    public static async Task<ConsumptionPlanDto> ReloadAsync(
        this ConsumptionPlanTestHost host,
        int planId)
    {
        ConsumptionPlanDto? plan = await host.Get<GetPlansHandler>().GetByIdAsync(planId);
        Assert.NotNull(plan);
        return plan;
    }

    public static Mb51Record Movement(
        string material,
        string movementType = "261",
        string? batch = Batch,
        string? wbsElement = PlanWbs,
        DateOnly? documentDate = null,
        DateOnly? postingDate = null,
        decimal quantity = -1m)
    {
        DateOnly date = documentDate ?? December10;
        return new Mb51Record
        {
            SourceRowNumber = 2,
            EntryDate = postingDate ?? date,
            PostingDate = postingDate ?? date,
            DocumentDate = date,
            MaterialDocument = $"49{Interlocked.Increment(ref _nextDocument):D8}",
            MaterialDocumentItem = "0001",
            MaterialDocumentYear = date.Year,
            Material = material,
            Batch = batch,
            MovementType = movementType,
            Quantity = quantity,
            BaseUnitOfMeasure = "ШТ",
            WbsElement = wbsElement
        };
    }

    public static Task ImportMovementsAsync(
        this ConsumptionPlanTestHost host,
        params Mb51Record[] movements)
    {
        return host.Get<IMaterialDocumentRepository>().UpsertAsync(movements, "mb51.xlsx");
    }

    public static async Task MapAsync(
        this ConsumptionPlanTestHost host,
        int nodeId,
        params string[] wbsElements)
    {
        WbsHierarchyResult<AssignWbsElementsResultDto> result = await host
            .Get<AssignWbsElementsHandler>()
            .HandleAsync(new AssignWbsElementsRequest(nodeId, wbsElements));
        Assert.True(result.IsSuccess, result.Error?.Message);
    }
}
