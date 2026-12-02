using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentMovementTypes;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Persistence;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;

namespace StockConsumptionPlanner.Tests.Features.FeatureConfiguration;

public sealed class FulfillmentMovementTypesHandlerTests
{
    [Fact]
    public async Task Get_OnAnEmptyDatabase_ReturnsRevisionZeroAndNoTypes()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();

        FulfillmentMovementTypesDto result = await host.GetMovementTypesAsync();

        Assert.Equal(0, result.Revision);
        Assert.Empty(result.MovementTypes);
    }

    [Fact]
    public async Task Get_ListsImportedMovementTypes_WithCountsAndTheMostCommonText()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await host.ImportMovementsAsync(
            ("261", "Витрата на замовлення"),
            ("261", "Витрата на замовлення"),
            ("261", "GI for order"),
            ("101", null),
            ("201", "Витрата на МВВ"));

        FulfillmentMovementTypesDto result = await host.GetMovementTypesAsync();

        Assert.Equal(
            [
                new FulfillmentMovementTypeDto("101", null, 1, false),
                new FulfillmentMovementTypeDto("201", "Витрата на МВВ", 1, false),
                new FulfillmentMovementTypeDto("261", "Витрата на замовлення", 3, false)
            ],
            result.MovementTypes);
    }

    [Fact]
    public async Task Set_StoresNormalizedDistinctTypes_AndBumpsTheRevision()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await host.ImportMovementsAsync(("261", "Витрата на замовлення"), ("101", null));

        FeatureConfigurationResult<FulfillmentMovementTypesDto> result =
            await host.SetMovementTypesAsync(0, " 261", "z61", "261");

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(1, result.Value!.Revision);
        Assert.Equal(
            [
                new FulfillmentMovementTypeDto("101", null, 1, false),
                new FulfillmentMovementTypeDto("261", "Витрата на замовлення", 1, true),
                new FulfillmentMovementTypeDto("Z61", null, 0, true)
            ],
            result.Value.MovementTypes);
        FulfillmentMovementTypesDto reloaded = await host.GetMovementTypesAsync();
        Assert.Equal(result.Value.Revision, reloaded.Revision);
        Assert.Equal(result.Value.MovementTypes, reloaded.MovementTypes);
    }

    [Fact]
    public async Task Set_RemovesUnselectedTypes_AndKeepsWhenTheOthersWereAdded()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await host.SetMovementTypesAsync(0, "261", "201");
        host.Clock.Advance(TimeSpan.FromDays(1));

        FeatureConfigurationResult<FulfillmentMovementTypesDto> result =
            await host.SetMovementTypesAsync(1, "261", "221");

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(["221", "261"], result.Value!.Selected);
        Dictionary<string, DateTimeOffset> stored = await StoredAsync(host);
        Assert.Equal(FeatureConfigurationTestHost.Now, stored["261"]);
        Assert.Equal(FeatureConfigurationTestHost.Now.AddDays(1), stored["221"]);
        Assert.DoesNotContain("201", stored.Keys);
    }

    [Fact]
    public async Task Set_AnEmptyList_ClearsTheSelection()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await host.SetMovementTypesAsync(0, "261");

        FeatureConfigurationResult<FulfillmentMovementTypesDto> result =
            await host.SetMovementTypesAsync(1);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(2, result.Value!.Revision);
        Assert.Empty(result.Value.MovementTypes);
        Assert.Empty(await StoredAsync(host));
    }

    [Fact]
    public async Task Set_WithAStaleRevision_ReturnsStaleVersion_AndChangesNothing()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await host.SetMovementTypesAsync(0, "261");

        FeatureConfigurationResult<FulfillmentMovementTypesDto> result =
            await host.SetMovementTypesAsync(0, "201");

        Assert.Equal(FeatureConfigurationErrorCode.StaleVersion, result.Error?.Code);
        FulfillmentMovementTypesDto current = await host.GetMovementTypesAsync();
        Assert.Equal(1, current.Revision);
        Assert.Equal(["261"], current.Selected);
    }

    [Theory]
    [InlineData("2611")]
    [InlineData("")]
    [InlineData("26-")]
    public async Task Set_AnInvalidMovementType_ReturnsValidation(string movementType)
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();

        FeatureConfigurationResult<FulfillmentMovementTypesDto> result =
            await host.SetMovementTypesAsync(0, "261", movementType);

        Assert.Equal(FeatureConfigurationErrorCode.Validation, result.Error?.Code);
        Assert.Contains($"'{movementType}'", result.Error!.Message);
        Assert.Equal(0, (await host.GetMovementTypesAsync()).Revision);
    }

    [Fact]
    public async Task Set_WithoutAList_ReturnsValidation()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();

        FeatureConfigurationResult<FulfillmentMovementTypesDto> result =
            await host.Get<SetFulfillmentMovementTypesHandler>()
                .HandleAsync(new SetFulfillmentMovementTypesRequest(null, 0));

        Assert.Equal(FeatureConfigurationErrorCode.Validation, result.Error?.Code);
    }

    [Fact]
    public async Task Set_MoreThanTheLimit_ReturnsValidation()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        string[] codes = Enumerable
            .Range(0, SetFulfillmentMovementTypesHandler.MaxMovementTypes + 1)
            .Select(number => number.ToString("D3"))
            .ToArray();

        FeatureConfigurationResult<FulfillmentMovementTypesDto> result =
            await host.SetMovementTypesAsync(0, codes);

        Assert.Equal(FeatureConfigurationErrorCode.Validation, result.Error?.Code);
    }

    [Fact]
    public async Task Schema_CreatesBothTables_AndSeedsTheRevision()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await using PlannerDbContext dbContext = await host
            .Get<IDbContextFactory<PlannerDbContext>>()
            .CreateDbContextAsync();

        Assert.Equal(
            "FulfillmentMovementTypes",
            dbContext.Model.FindEntityType(typeof(FulfillmentMovementType))!.GetTableName());
        Assert.Equal(
            "FeatureConfigurationRevisions",
            dbContext.Model.FindEntityType(typeof(FeatureConfigurationRevision))!.GetTableName());
        FeatureConfigurationRevision revision =
            await dbContext.FeatureConfigurationRevisions.SingleAsync();
        Assert.Equal(FeatureConfigurationRevision.SingletonId, revision.Id);
        Assert.Equal(0, revision.Revision);
    }

    private static async Task<Dictionary<string, DateTimeOffset>> StoredAsync(
        ConsumptionPlanTestHost host)
    {
        await using PlannerDbContext dbContext = await host
            .Get<IDbContextFactory<PlannerDbContext>>()
            .CreateDbContextAsync();
        return await dbContext.FulfillmentMovementTypes
            .AsNoTracking()
            .ToDictionaryAsync(type => type.MovementType, type => type.AddedAtUtc);
    }
}
