using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.PreviewRule;

/// <summary>Counts the Active stock WBS elements a rule would match, before it is saved.</summary>
public sealed class PreviewRuleHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    WbsHierarchyReadModel readModel)
{
    public async Task<WbsHierarchyResult<WbsRulePreviewDto>> PreviewAsync(
        WbsRulePattern pattern,
        int? nodeId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        WbsRulePattern normalized = pattern.Normalize();
        if (normalized.Validate() is string message)
        {
            return WbsHierarchyError.Validation(message);
        }

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        if (nodeId is int id && !data.Tree.Contains(id))
        {
            return WbsHierarchyError.NodeNotFound(id);
        }

        if (nodeId is int ownerId)
        {
            IReadOnlyList<WbsRulePattern> ancestors = WbsRuleInheritance.AncestorRules(
                data.Tree,
                data.Rules,
                ownerId);
            if (!WbsRuleInheritance.TryApply(
                    normalized,
                    ancestors,
                    out WbsRulePattern applied,
                    out WbsHierarchyError? inherited))
            {
                return inherited!;
            }

            normalized = applied;
        }

        IReadOnlyList<WbsStockSummary> stock =
            await dbContext.LoadActiveWbsStockAsync(cancellationToken);
        return WbsHierarchyResult<WbsRulePreviewDto>.Success(
            readModel.ToPreview(data, stock, normalized, nodeId));
    }
}
