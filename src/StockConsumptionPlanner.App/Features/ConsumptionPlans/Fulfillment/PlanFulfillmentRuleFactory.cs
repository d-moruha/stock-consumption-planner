using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;

public static class PlanFulfillmentRuleFactory
{
    public static async Task<PlanFulfillmentRule> CreateFulfillmentRuleAsync(
        this PlannerDbContext dbContext,
        ActiveStockRow stock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(stock);

        FulfillmentRuleSettings settings =
            await dbContext.LoadFulfillmentRuleSettingsAsync(cancellationToken);
        string? wbsElement = PlanFulfillmentRule.NormalizeText(stock.WbsElement);
        IReadOnlyList<PlanFulfillmentWbsNode>? path = null;
        if (settings.WbsMatching == FulfillmentWbsMatching.HierarchyLevel
            && settings.WbsHierarchyLevel is int level
            && wbsElement is not null)
        {
            WbsHierarchyData hierarchy = await dbContext.LoadHierarchyAsync(cancellationToken);
            path = PathOf(hierarchy, wbsElement, level)
                ?.Select(node => new PlanFulfillmentWbsNode(node.Id, node.Name))
                .ToList();
        }

        return new PlanFulfillmentRule(
            settings.MovementTypes,
            stock.MaterialNumber.Trim(),
            PlanFulfillmentRule.NormalizeText(stock.BatchNumber),
            settings.WbsMatching,
            wbsElement,
            settings.WbsHierarchyLevel,
            path,
            settings.FulfillmentClosingDay);
    }

    public static IReadOnlyList<WbsNodeSnapshot>? PathOf(
        WbsHierarchyData hierarchy,
        string wbsElement,
        int level)
    {
        ArgumentNullException.ThrowIfNull(hierarchy);

        return hierarchy.Resolver.Resolve(wbsElement).NodeId is int nodeId
            ? hierarchy.Tree.AncestryOf(nodeId).Take(level).ToList()
            : null;
    }
}
