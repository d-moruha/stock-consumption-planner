using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentConfiguration;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Persistence;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;

namespace StockConsumptionPlanner.Tests.Features.FeatureConfiguration;

public sealed class FulfillmentConfigurationHandlerTests
{
    [Fact]
    public async Task Get_OnAnEmptyDatabase_ReturnsRevisionZeroAndNoTypes()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();

        FulfillmentConfigurationDto result = await host.GetMovementTypesAsync();

        Assert.Equal(0, result.Revision);
        Assert.Equal(FulfillmentWbsMatching.Strict, result.WbsMatching);
        Assert.Null(result.WbsHierarchyLevel);
        Assert.Equal(15, result.FulfillmentClosingDay);
        Assert.Empty(result.MovementTypes);
    }

    [Fact]
    public async Task Set_HierarchyLevel_StoresTheModeAndLevel()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();

        FeatureConfigurationResult<FulfillmentConfigurationDto> result = await host
            .SetFulfillmentAsync(0, FulfillmentWbsMatching.HierarchyLevel, 2, "261");

        Assert.True(result.IsSuccess, result.Error?.Message);
        FulfillmentConfigurationDto reloaded = await host.GetMovementTypesAsync();
        Assert.Equal(FulfillmentWbsMatching.HierarchyLevel, reloaded.WbsMatching);
        Assert.Equal(2, reloaded.WbsHierarchyLevel);
        Assert.Equal(["261"], reloaded.Selected);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(28)]
    public async Task Set_ClosingDay_IsStored(int day)
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();

        FeatureConfigurationResult<FulfillmentConfigurationDto> result = await host
            .Get<SetFulfillmentConfigurationHandler>()
            .HandleAsync(new SetFulfillmentConfigurationRequest(
                ["261"],
                0,
                FulfillmentClosingDay: day));

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(day, (await host.GetMovementTypesAsync()).FulfillmentClosingDay);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(29)]
    public async Task Set_ClosingDayOutOfRange_ReturnsValidation(int day)
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();

        FeatureConfigurationResult<FulfillmentConfigurationDto> result = await host
            .Get<SetFulfillmentConfigurationHandler>()
            .HandleAsync(new SetFulfillmentConfigurationRequest(
                ["261"],
                0,
                FulfillmentClosingDay: day));

        Assert.Equal(FeatureConfigurationErrorCode.Validation, result.Error?.Code);
        Assert.Equal(15, (await host.GetMovementTypesAsync()).FulfillmentClosingDay);
    }

    [Fact]
    public async Task Set_Strict_DropsTheLevel()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await host.SetFulfillmentAsync(0, FulfillmentWbsMatching.HierarchyLevel, 2);

        FeatureConfigurationResult<FulfillmentConfigurationDto> result = await host
            .SetFulfillmentAsync(1, FulfillmentWbsMatching.Strict, 3);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(FulfillmentWbsMatching.Strict, result.Value!.WbsMatching);
        Assert.Null(result.Value.WbsHierarchyLevel);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(6)]
    public async Task Set_HierarchyLevelOutOfRange_ReturnsValidation(int? level)
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();

        FeatureConfigurationResult<FulfillmentConfigurationDto> result = await host
            .SetFulfillmentAsync(0, FulfillmentWbsMatching.HierarchyLevel, level, "261");

        Assert.Equal(FeatureConfigurationErrorCode.Validation, result.Error?.Code);
        Assert.Equal(0, (await host.GetMovementTypesAsync()).Revision);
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

        FulfillmentConfigurationDto result = await host.GetMovementTypesAsync();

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

        FeatureConfigurationResult<FulfillmentConfigurationDto> result =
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
        FulfillmentConfigurationDto reloaded = await host.GetMovementTypesAsync();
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

        FeatureConfigurationResult<FulfillmentConfigurationDto> result =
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

        FeatureConfigurationResult<FulfillmentConfigurationDto> result =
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

        FeatureConfigurationResult<FulfillmentConfigurationDto> result =
            await host.SetMovementTypesAsync(0, "201");

        Assert.Equal(FeatureConfigurationErrorCode.StaleVersion, result.Error?.Code);
        FulfillmentConfigurationDto current = await host.GetMovementTypesAsync();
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

        FeatureConfigurationResult<FulfillmentConfigurationDto> result =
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

        FeatureConfigurationResult<FulfillmentConfigurationDto> result =
            await host.Get<SetFulfillmentConfigurationHandler>()
                .HandleAsync(new SetFulfillmentConfigurationRequest(null, 0));

        Assert.Equal(FeatureConfigurationErrorCode.Validation, result.Error?.Code);
    }

    [Fact]
    public async Task Set_MoreThanTheLimit_ReturnsValidation()
    {
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        string[] codes = Enumerable
            .Range(0, SetFulfillmentConfigurationHandler.MaxMovementTypes + 1)
            .Select(number => number.ToString("D3"))
            .ToArray();

        FeatureConfigurationResult<FulfillmentConfigurationDto> result =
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
            "FeatureConfigurationSettings",
            dbContext.Model.FindEntityType(typeof(FeatureConfigurationSettings))!.GetTableName());
        FeatureConfigurationSettings revision =
            await dbContext.FeatureConfigurationSettings.SingleAsync();
        Assert.Equal(FeatureConfigurationSettings.SingletonId, revision.Id);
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
