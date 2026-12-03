using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;

public static class PlanFulfillmentRuleFactory
{
    public static async Task<PlanFulfillmentRule> CreateFulfillmentRuleAsync(
        this PlannerDbContext dbContext,
        StockEntityKey key,
        string materialDescription,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _ = materialDescription;

        FulfillmentRuleSettings settings =
            await dbContext.LoadFulfillmentRuleSettingsAsync(cancellationToken);
        return new PlanFulfillmentRule(
            settings.MovementTypes,
            key.MaterialNumber,
            PlanFulfillmentRule.NormalizeText(key.BatchNumber),
            PlanFulfillmentRule.NormalizeText(key.WbsElement),
            settings.FulfillmentClosingDay);
    }
}
