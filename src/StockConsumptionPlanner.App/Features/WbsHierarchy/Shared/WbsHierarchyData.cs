using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

/// <summary>The whole hierarchy loaded in one context: nodes, mappings, rules, revision.</summary>
public sealed class WbsHierarchyData
{
    public WbsHierarchyData(
        WbsHierarchyRevision revision,
        IReadOnlyList<WbsNode> nodes,
        IReadOnlyList<WbsElementMapping> mappings,
        IReadOnlyList<WbsMappingRule> rules)
    {
        Revision = revision;
        Nodes = nodes.ToDictionary(node => node.Id);
        Mappings = mappings;
        Rules = rules.OrderBy(rule => rule.Position).ThenBy(rule => rule.Id).ToList();
        Tree = new WbsTree(nodes.Select(node => node.ToSnapshot()));
        Resolver = new WbsResolver(
            mappings.ToDictionary(m => m.WbsElement, m => m.NodeId, StringComparer.Ordinal),
            Rules.Select(rule => rule.ToSnapshot()));
    }

    public WbsHierarchyRevision Revision { get; }

    public IReadOnlyDictionary<int, WbsNode> Nodes { get; }

    public IReadOnlyList<WbsElementMapping> Mappings { get; }

    public IReadOnlyList<WbsMappingRule> Rules { get; }

    public WbsTree Tree { get; }

    public WbsResolver Resolver { get; }
}

public static class WbsHierarchyQueries
{
    public static async Task<WbsHierarchyData> LoadHierarchyAsync(
        this PlannerDbContext dbContext,
        CancellationToken cancellationToken)
    {
        WbsHierarchyRevision revision = await dbContext.WbsHierarchyRevisions
            .SingleAsync(r => r.Id == WbsHierarchyRevision.SingletonId, cancellationToken);
        List<WbsNode> nodes = await dbContext.WbsNodes.ToListAsync(cancellationToken);
        List<WbsElementMapping> mappings =
            await dbContext.WbsElementMappings.ToListAsync(cancellationToken);
        List<WbsMappingRule> rules = await dbContext.WbsMappingRules.ToListAsync(cancellationToken);
        return new WbsHierarchyData(revision, nodes, mappings, rules);
    }

    /// <summary>Distinct WBS elements of the Active stock with row count and value.</summary>
    public static async Task<IReadOnlyList<WbsStockSummary>> LoadActiveWbsStockAsync(
        this PlannerDbContext dbContext,
        CancellationToken cancellationToken)
    {
        // SQLite cannot sum decimals in SQL, so the per-row values are aggregated here.
        var rows = await dbContext.StockReportItems
            .AsNoTracking()
            .Where(i => i.LifecycleStatus == StockLifecycleStatus.Active && i.WbsElement != null)
            .Select(i => new { WbsElement = i.WbsElement!, i.TotalStockValue })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(row => row.WbsElement, StringComparer.Ordinal)
            .Select(group => new WbsStockSummary(
                group.Key,
                group.Count(),
                group.Sum(row => row.TotalStockValue ?? 0m)))
            .ToList();
    }
}
