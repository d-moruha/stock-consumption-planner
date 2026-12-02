using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.GetPlanningSheet;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.UpdatePlan;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;
using StockConsumptionPlanner.Tests.Features.WbsHierarchy;

namespace StockConsumptionPlanner.Tests.Features.ConsumptionPlans.Fulfillment;

using static PlanFulfillmentTestHost;

public sealed class PlanFulfillmentTests
{
    private const string Document = "0049000001";

    private static readonly string Material = MaterialOf(Document);

    [Fact]
    public async Task Create_StoresTheRuleThatAppliesNow()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261", "201");
        await host.ImportAsync(PlanStock(Document));

        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document);

        Assert.Equal(
            new PlanFulfillmentRule(
                ["201", "261"],
                Material,
                Batch,
                FulfillmentWbsMatching.Strict,
                PlanWbs,
                null,
                null,
                15),
            plan.FulfillmentRule,
            new RuleComparer());
        Assert.Contains("\"wbsMatching\":\"Strict\"", await StoredRuleJsonAsync(host, plan.Id));
    }

    [Fact]
    public async Task Strict_OnlyAMatchingDocument_FulfillsThePlan()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261");
        await host.ImportAsync(PlanStock(Document));
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document);

        await host.ImportMovementsAsync(
            Movement(Material),
            Movement(Material, batch: "261129/002"),
            Movement(Material, batch: null),
            Movement("MAT-OTHER"),
            Movement(Material, movementType: "101"),
            Movement(Material, wbsElement: SiblingWbs),
            Movement(Material, wbsElement: null),
            Movement(Material, documentDate: new DateOnly(2027, 1, 1)));
        host.CloseDecember();

        ConsumptionPlanDto reloaded = await host.ReloadAsync(plan.Id);
        Assert.Equal(Fulfilled(1), Summary(reloaded.Fulfillment));
    }

    [Fact]
    public async Task WithoutAMatchingDocument_ThePlanIsNotFulfilledOnceTheMonthCloses()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261");
        await host.ImportAsync(PlanStock(Document));
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document);

        Assert.Equal(
            (PlanFulfillmentStatus.InProgress, 0, 0m, 0m),
            Summary(plan.Fulfillment));
        await host.ImportMovementsAsync(Movement(Material, movementType: "101"));
        host.CloseDecember();
        Assert.Equal(
            (PlanFulfillmentStatus.NotFulfilled, 0, 0m, 0m),
            Summary((await host.ReloadAsync(plan.Id)).Fulfillment));
    }

    [Fact]
    public async Task AbsoluteQuantitiesOfAllMatchingDocuments_AreSummed()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261", "262");
        await host.ImportAsync(PlanStock(Document));
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document, plannedQuantity: 5m);

        await host.ImportMovementsAsync(
            Movement(Material, quantity: -2m),
            Movement(Material, movementType: "262", quantity: 1.5m),
            Movement(Material, quantity: -1.5m),
            Movement(Material, batch: "261129/002", quantity: -10m));
        host.CloseDecember();

        Assert.Equal(
            (PlanFulfillmentStatus.Fulfilled, 3, 5m, 100m),
            Summary((await host.ReloadAsync(plan.Id)).Fulfillment));
    }

    [Fact]
    public async Task MatchedQuantityBelowThePlan_IsNotFulfilled_AndReportsTheAmount()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261");
        await host.ImportAsync(PlanStock(Document));
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document, plannedQuantity: 5m);

        await host.ImportMovementsAsync(
            Movement(Material, quantity: -2m),
            Movement(Material, quantity: -1m));
        host.CloseDecember();

        Assert.Equal(
            (PlanFulfillmentStatus.NotFulfilled, 2, 3m, 60m),
            Summary((await host.ReloadAsync(plan.Id)).Fulfillment));
    }

    [Fact]
    public async Task RaisingThePlannedQuantity_IsCheckedAgainstTheSameDocuments()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261");
        await host.ImportAsync(PlanStock(Document));
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document, plannedQuantity: 2m);
        await host.ImportMovementsAsync(Movement(Material, quantity: -2m));
        Assert.Equal(
            (PlanFulfillmentStatus.InProgress, 1, 2m, 100m),
            Summary((await host.ReloadAsync(plan.Id)).Fulfillment));

        ConsumptionPlanResult<ConsumptionPlanDto> updated = await host.Get<UpdatePlanHandler>()
            .HandleAsync(plan.Id, new UpdateConsumptionPlanRequest(3m, plan.Version));

        Assert.True(updated.IsSuccess, updated.Error?.Message);
        Assert.Equal(
            (PlanFulfillmentStatus.InProgress, 1, 2m, 66.7m),
            Summary(updated.Value!.Fulfillment));
        host.CloseDecember();
        Assert.Equal(
            PlanFulfillmentStatus.NotFulfilled,
            (await host.ReloadAsync(plan.Id)).Fulfillment!.Status);
    }

    [Fact]
    public async Task StatusStaysInProgressThroughTheClosingDay_InTheBusinessTimeZone()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261");
        await host.ImportAsync(PlanStock(Document));
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document);
        await host.ImportMovementsAsync(Movement(Material));

        host.Clock.UtcNow = new DateTimeOffset(2027, 1, 15, 21, 30, 0, TimeSpan.Zero);
        PlanFulfillmentDto onClosingDay = (await host.ReloadAsync(plan.Id)).Fulfillment!;
        host.Clock.UtcNow = new DateTimeOffset(2027, 1, 15, 22, 30, 0, TimeSpan.Zero);
        PlanFulfillmentDto afterClosingDay = (await host.ReloadAsync(plan.Id)).Fulfillment!;

        Assert.Equal(new DateOnly(2027, 1, 15), onClosingDay.ClosesOn);
        Assert.Equal(PlanFulfillmentStatus.InProgress, onClosingDay.Status);
        Assert.Equal(100m, onClosingDay.FulfillmentPercent);
        Assert.Equal(PlanFulfillmentStatus.Fulfilled, afterClosingDay.Status);
    }

    [Fact]
    public async Task TheClosingDay_IsStoredWithThePlan()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ImportAsync(PlanStock(Document));
        await host.ConfigureWithClosingDayAsync(5, "261");
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document);
        await host.ConfigureWithClosingDayAsync(20, "261");
        await host.ImportMovementsAsync(Movement(Material, quantity: -0.25m));

        host.Clock.UtcNow = new DateTimeOffset(2027, 1, 6, 9, 0, 0, TimeSpan.Zero);
        ConsumptionPlanDto reloaded = await host.ReloadAsync(plan.Id);

        Assert.Equal(5, reloaded.FulfillmentRule!.ClosingDay);
        Assert.Equal(new DateOnly(2027, 1, 5), reloaded.Fulfillment!.ClosesOn);
        Assert.Equal(
            (PlanFulfillmentStatus.NotFulfilled, 1, 0.25m, 25m),
            Summary(reloaded.Fulfillment));
    }

    [Fact]
    public void ARuleWithoutAClosingDay_ClosesOnTheDefaultDay()
    {
        PlanFulfillmentRule? rule = PlanFulfillmentRule.Deserialize(
            "{\"movementTypes\":[\"261\"],\"materialNumber\":\"M\",\"wbsMatching\":\"Strict\"}");

        Assert.Null(rule!.ClosingDay);
        Assert.Equal(new DateOnly(2027, 1, 15), rule.ClosesOn(new PlanTargetMonth(2026, 12)));
    }

    [Fact]
    public async Task TheDocumentDate_NotThePostingDate_DecidesTheMonth()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261");
        await host.ImportAsync(PlanStock(Document));
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document);

        await host.ImportMovementsAsync(
            Movement(
                Material,
                documentDate: new DateOnly(2026, 11, 30),
                postingDate: new DateOnly(2026, 12, 2)),
            Movement(
                Material,
                documentDate: new DateOnly(2026, 12, 31),
                postingDate: new DateOnly(2027, 1, 2)));

        Assert.Equal(1, (await host.ReloadAsync(plan.Id)).Fulfillment!.MatchedDocumentItemCount);
    }

    [Fact]
    public async Task ConfigurationChangesAfterCreation_DoNotChangeAnExistingPlansRule()
    {
        const string secondDocument = "0049000002";
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ImportAsync(PlanStock(Document), PlanStock(secondDocument, sourceRow: 3));
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261");
        ConsumptionPlanDto first = await host.CreatePlanAsync(Document);
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "201");
        ConsumptionPlanDto second = await host.CreatePlanAsync(secondDocument);

        await host.ImportMovementsAsync(
            Movement(Material, movementType: "261"),
            Movement(MaterialOf(secondDocument), movementType: "261"));
        host.CloseDecember();

        ConsumptionPlanDto firstReloaded = await host.ReloadAsync(first.Id);
        ConsumptionPlanDto secondReloaded = await host.ReloadAsync(second.Id);
        Assert.Equal(["261"], firstReloaded.FulfillmentRule!.MovementTypes);
        Assert.Equal(PlanFulfillmentStatus.Fulfilled, firstReloaded.Fulfillment!.Status);
        Assert.Equal(["201"], secondReloaded.FulfillmentRule!.MovementTypes);
        Assert.Equal(PlanFulfillmentStatus.NotFulfilled, secondReloaded.Fulfillment!.Status);
    }

    [Theory]
    [InlineData(1, SiblingWbs, PlanFulfillmentStatus.Fulfilled)]
    [InlineData(2, SiblingWbs, PlanFulfillmentStatus.NotFulfilled)]
    [InlineData(2, SameNodeWbs, PlanFulfillmentStatus.Fulfilled)]
    [InlineData(2, PlanWbs, PlanFulfillmentStatus.Fulfilled)]
    [InlineData(1, UnmappedWbs, PlanFulfillmentStatus.NotFulfilled)]
    public async Task HierarchyLevel_RequiresTheSameNodesOnEveryLevelUpToIt(
        int level,
        string documentWbs,
        PlanFulfillmentStatus expected)
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        (WbsNodeDto main, WbsNodeDto departmentA, _) = await BuildTreeAsync(host);
        await host.ConfigureAsync(FulfillmentWbsMatching.HierarchyLevel, level, "261");
        await host.ImportAsync(PlanStock(Document));
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document);

        await host.ImportMovementsAsync(Movement(Material, wbsElement: documentWbs));
        host.CloseDecember();

        ConsumptionPlanDto reloaded = await host.ReloadAsync(plan.Id);
        Assert.Equal(
            new[] { main, departmentA }.Take(level).Select(node => (node.Id, node.Name)),
            reloaded.FulfillmentRule!.WbsPath!.Select(node => (node.Id, node.Name)));
        Assert.Equal(expected, reloaded.Fulfillment!.Status);
    }

    [Fact]
    public async Task HierarchyChangeAfterCreation_KeepsThePathStoredWithThePlan()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        (_, WbsNodeDto departmentA, WbsNodeDto departmentB) = await BuildTreeAsync(host);
        await host.ConfigureAsync(FulfillmentWbsMatching.HierarchyLevel, 2, "261");
        await host.ImportAsync(PlanStock(Document));
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document);

        await host.MapAsync(departmentB.Id, PlanWbs);
        await host.ImportMovementsAsync(
            Movement(Material, wbsElement: SameNodeWbs),
            Movement(Material, wbsElement: PlanWbs));
        host.CloseDecember();

        ConsumptionPlanDto reloaded = await host.ReloadAsync(plan.Id);
        Assert.Equal(departmentA.Id, reloaded.FulfillmentRule!.WbsPath![^1].Id);
        Assert.Equal(Fulfilled(1), Summary(reloaded.Fulfillment));
    }

    [Fact]
    public async Task HierarchyLevel_WhenThePlansWbsIsNotOnTheHierarchy_MatchesStrictly()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await BuildTreeAsync(host);
        await host.ConfigureAsync(FulfillmentWbsMatching.HierarchyLevel, 1, "261");
        await host.ImportAsync(PlanStock(Document, wbsElement: UnmappedWbs));
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document);

        await host.ImportMovementsAsync(
            Movement(Material, wbsElement: UnmappedWbs),
            Movement(Material, wbsElement: SiblingWbs));
        host.CloseDecember();

        ConsumptionPlanDto reloaded = await host.ReloadAsync(plan.Id);
        Assert.Equal(FulfillmentWbsMatching.HierarchyLevel, reloaded.FulfillmentRule!.WbsMatching);
        Assert.Null(reloaded.FulfillmentRule.WbsPath);
        Assert.Equal(Fulfilled(1), Summary(reloaded.Fulfillment));
    }

    [Fact]
    public async Task APlanStoredWithoutARule_HasNoFulfillment()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ImportAsync(PlanStock(Document));
        int planId;
        await using (PlannerDbContext dbContext = await host
                         .Get<IDbContextFactory<PlannerDbContext>>()
                         .CreateDbContextAsync())
        {
            ConsumptionPlan stored = ConsumptionPlan.Create(
                new StockDocumentKey(2026, Document, "0001"),
                new PlanTargetMonth(2026, 12),
                1m,
                Material,
                "Material",
                Now);
            dbContext.ConsumptionPlans.Add(stored);
            await dbContext.SaveChangesAsync();
            planId = stored.Id;
        }

        await host.ImportMovementsAsync(Movement(Material));

        ConsumptionPlanDto reloaded = await host.ReloadAsync(planId);
        Assert.Null(reloaded.FulfillmentRule);
        Assert.Null(reloaded.Fulfillment);
    }

    [Fact]
    public async Task PlanningSheet_ReportsFulfillmentOnEveryPlanOfARow()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261");
        await host.ImportAsync(PlanStock(Document));
        ConsumptionPlanDto december = await host.CreatePlanAsync(Document);
        ConsumptionPlanDto january = await host.CreatePlanAsync(Document, 2027, 1);
        await host.ImportMovementsAsync(Movement(Material));
        host.CloseDecember();

        ConsumptionPlanResult<PlanningSheetDto> sheet = await host.Get<GetPlanningSheetHandler>()
            .HandleAsync(new PlanningSheetQuery(2027, 1));

        PlanningSheetRowDto row = Assert.Single(sheet.Value!.Rows.Items);
        Assert.Equal(
            [
                (december.Id, PlanFulfillmentStatus.Fulfilled),
                (january.Id, PlanFulfillmentStatus.InProgress)
            ],
            row.Plans.Select(plan => (plan.Id, plan.Fulfillment!.Status)));
    }

    [Fact]
    public void Rule_RoundTripsThroughItsJson()
    {
        PlanFulfillmentRule rule = new(
            ["261"],
            Material,
            null,
            FulfillmentWbsMatching.HierarchyLevel,
            PlanWbs,
            2,
            [new PlanFulfillmentWbsNode(1, "Main"), new PlanFulfillmentWbsNode(2, "Dept A")],
            10);

        PlanFulfillmentRule? parsed = PlanFulfillmentRule.Deserialize(rule.Serialize());

        Assert.Equal(rule, parsed, new RuleComparer());
        Assert.Null(PlanFulfillmentRule.Deserialize(null));
    }

    private static async Task<(WbsNodeDto Main, WbsNodeDto DepartmentA, WbsNodeDto DepartmentB)>
        BuildTreeAsync(ConsumptionPlanTestHost host)
    {
        WbsNodeDto main = await host.CreateNodeAsync("Main");
        WbsNodeDto departmentA = await host.CreateNodeAsync("Dept A", main.Id);
        WbsNodeDto departmentB = await host.CreateNodeAsync("Dept B", main.Id);
        await host.MapAsync(departmentA.Id, PlanWbs, SameNodeWbs);
        await host.MapAsync(departmentB.Id, SiblingWbs);
        return (main, departmentA, departmentB);
    }

    private static (PlanFulfillmentStatus, int, decimal, decimal) Fulfilled(int count) =>
        (PlanFulfillmentStatus.Fulfilled, count, count, count * 100m);

    private static async Task<string> StoredRuleJsonAsync(ConsumptionPlanTestHost host, int planId)
    {
        await using PlannerDbContext dbContext = await host
            .Get<IDbContextFactory<PlannerDbContext>>()
            .CreateDbContextAsync();
        return (await dbContext.ConsumptionPlans.SingleAsync(plan => plan.Id == planId))
            .FulfillmentRuleJson!;
    }

    private sealed class RuleComparer : IEqualityComparer<PlanFulfillmentRule?>
    {
        public bool Equals(PlanFulfillmentRule? x, PlanFulfillmentRule? y)
        {
            return x is not null
                && y is not null
                && x.MovementTypes.SequenceEqual(y.MovementTypes)
                && x.MaterialNumber == y.MaterialNumber
                && x.Batch == y.Batch
                && x.WbsMatching == y.WbsMatching
                && x.WbsElement == y.WbsElement
                && x.WbsHierarchyLevel == y.WbsHierarchyLevel
                && x.ClosingDay == y.ClosingDay
                && (x.WbsPath ?? []).SequenceEqual(y.WbsPath ?? []);
        }

        public int GetHashCode(PlanFulfillmentRule? obj) => obj?.MaterialNumber.GetHashCode() ?? 0;
    }
}
