using StockConsumptionPlanner.App.Features.ConsumptionPlans.CreatePlan;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.GetPlanningSheet;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using static StockConsumptionPlanner.Tests.Features.ConsumptionPlans.ConsumptionPlanTestHost;

namespace StockConsumptionPlanner.Tests.Features.ConsumptionPlans;

public sealed class StockEntityGroupingTests
{
    private static readonly DateTimeOffset November10 = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RowsWithTheSameMaterialBatchAndWbs_AreOneStockEntity()
    {
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        await host.ImportAsync(
            Stock("0049000001", 4m, sourceRow: 2) with
            {
                BatchNumber = "261129/001",
                WbsElement = "PMO-UA10-25-D0100.01",
                StorageLocation = "1000"
            },
            Stock("0049000002", 6m, sourceRow: 3) with
            {
                MaterialNumber = "MAT-0049000001",
                BatchNumber = "261129/001",
                WbsElement = "PMO-UA10-25-D0100.01",
                StorageLocation = "2000"
            },
            Stock("0049000003", 1m, sourceRow: 4) with
            {
                BatchNumber = "261129/001",
                WbsElement = "PMO-UA10-25-D0100.02"
            });

        ConsumptionPlanResult<PlanningSheetDto> sheet = await host.Get<GetPlanningSheetHandler>()
            .HandleAsync(new PlanningSheetQuery(2026, 12));

        Assert.Equal(2, sheet.Value!.Rows.TotalCount);
        PlanningSheetRowDto group = sheet.Value.Rows.Items.Single(row =>
            row.WbsElement == "PMO-UA10-25-D0100.01");
        Assert.Equal(10m, group.CurrentStockQuantity);
        Assert.Equal(
            ["0049000001", "0049000002"],
            group.Members.Select(member => member.MaterialDocumentNumber));
        Assert.Equal(["1000", "2000"], group.Members.Select(member => member.StorageLocation));

        ConsumptionPlanResult<ConsumptionPlanDto> plan = await host.Get<CreatePlanHandler>()
            .HandleAsync(new CreateConsumptionPlanRequest(
                "MAT-0049000001",
                "261129/001",
                "PMO-UA10-25-D0100.01",
                2026,
                12,
                10m));
        Assert.True(plan.IsSuccess, plan.Error?.Message);

        ConsumptionPlanResult<ConsumptionPlanDto> over = await host.Get<CreatePlanHandler>()
            .HandleAsync(new CreateConsumptionPlanRequest(
                "MAT-0049000001",
                "261129/001",
                "PMO-UA10-25-D0100.01",
                2027,
                1,
                11m));
        Assert.Equal(ConsumptionPlanErrorCode.QuantityExceedsStock, over.Error?.Code);
    }
}
