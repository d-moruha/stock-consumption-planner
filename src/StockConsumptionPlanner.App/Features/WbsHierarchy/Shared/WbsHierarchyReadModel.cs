namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

public sealed class WbsHierarchyReadModel(WbsHierarchyOptions options)
{
    public WbsHierarchyDto ToHierarchy(WbsHierarchyData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        Dictionary<int, int> mappedCounts = CountBy(data.Mappings.Select(m => m.NodeId));
        Dictionary<int, int> ruleCounts = CountBy(data.Rules.Select(r => r.NodeId));
        List<WbsNodeDto> nodes = data.Tree.DepthFirst()
            .Select(node => new WbsNodeDto(
                node.Id,
                node.ParentId,
                node.Name,
                data.Tree.LevelOf(node.Id),
                node.SortOrder,
                data.Nodes[node.Id].Version,
                mappedCounts.GetValueOrDefault(node.Id),
                ruleCounts.GetValueOrDefault(node.Id),
                data.Tree.ChildrenOf(node.Id).Count,
                data.Tree.PathOf(node.Id)))
            .ToList();
        return new WbsHierarchyDto(data.Revision.Revision, nodes);
    }

    /// <summary>
    /// Every WBS element of the Active stock, plus exactly mapped values that are not in it,
    /// largest stock value first.
    /// </summary>
    public IReadOnlyList<WbsElementDto> ToElements(
        WbsHierarchyData data,
        IReadOnlyList<WbsStockSummary> stock)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(stock);

        HashSet<string> inStock = stock.Select(s => s.WbsElement).ToHashSet(StringComparer.Ordinal);
        IEnumerable<WbsStockSummary> mappedOnly = data.Mappings
            .Where(m => !inStock.Contains(m.WbsElement))
            .Select(m => new WbsStockSummary(m.WbsElement, 0, 0m));

        return stock.Concat(mappedOnly)
            .Select(summary => ToElement(data, summary, inStock.Contains(summary.WbsElement)))
            .OrderByDescending(element => element.TotalStockValue)
            .ThenBy(element => element.WbsElement, StringComparer.Ordinal)
            .ToList();
    }

    public static WbsPathDto? ToPath(WbsElementDto element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.NodeId is not int nodeId || !element.InTemplate)
        {
            return null;
        }

        return new WbsPathDto(
            element.WbsElement,
            element.TypeCode!,
            element.Factory!,
            element.IsNoYear ? string.Empty : element.Year!,
            element.WorkObject!,
            element.Clarification!,
            element.SubClarification,
            element.Detail!,
            element.ResolvedBy,
            nodeId,
            Level(element.Path, 0),
            Level(element.Path, 1),
            Level(element.Path, 2),
            Level(element.Path, 3),
            Level(element.Path, 4));
    }

    public WbsRulesDto ToRules(WbsHierarchyData data, IReadOnlyList<WbsStockSummary> stock)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(stock);

        Dictionary<int, int> wins = CountBy(stock
            .Select(s => data.Resolver.Resolve(s.WbsElement))
            .Where(r => r.Source == WbsResolutionSource.Rule)
            .Select(r => r.RuleId!.Value));

        List<WbsRuleDto> rules = data.Rules
            .Select(rule => ToRule(data, rule, wins.GetValueOrDefault(rule.Id)))
            .ToList();
        return new WbsRulesDto(data.Revision.Revision, rules);
    }

    public WbsRulePreviewDto ToPreview(
        WbsHierarchyData data,
        IReadOnlyList<WbsStockSummary> stock,
        WbsRulePattern pattern,
        int? nodeId)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(stock);
        ArgumentNullException.ThrowIfNull(pattern);

        List<WbsStockSummary> matches = stock
            .Where(s => WbsElementCode.TryParse(s.WbsElement, out WbsElementCode? code)
                && pattern.Matches(code))
            .OrderByDescending(s => s.TotalStockValue)
            .ThenBy(s => s.WbsElement, StringComparer.Ordinal)
            .ToList();
        int elsewhere = matches.Count(s =>
            data.Resolver.Resolve(s.WbsElement).NodeId is int resolved && resolved != nodeId);

        return new WbsRulePreviewDto(
            pattern.ToString(),
            matches.Count,
            elsewhere,
            matches.Take(WbsHierarchyRules.PreviewSampleSize).Select(s => s.WbsElement).ToList());
    }

    private WbsElementDto ToElement(WbsHierarchyData data, WbsStockSummary summary, bool inStock)
    {
        WbsResolution resolution = data.Resolver.Resolve(summary.WbsElement);
        WbsElementCode? code = resolution.Code;
        IReadOnlyList<string> path = resolution.NodeId is int nodeId
            ? data.Tree.PathOf(nodeId)
            : [];

        return new WbsElementDto(
            summary.WbsElement,
            code is not null,
            code?.TypeCode,
            code?.Factory,
            code?.Year,
            code?.IsNoYear(options.NoYearValue) ?? false,
            code?.WorkObject,
            code?.Clarification,
            code?.SubClarification,
            code?.Detail,
            resolution.NodeId,
            path,
            resolution.Source,
            resolution.RuleId,
            summary.ActiveRowCount,
            summary.TotalStockValue,
            inStock);
    }

    private static WbsRuleDto ToRule(WbsHierarchyData data, WbsMappingRule rule, int matchCount)
    {
        WbsRulePattern pattern = rule.Pattern;
        return new WbsRuleDto(
            rule.Id,
            rule.NodeId,
            data.Tree.PathOf(rule.NodeId),
            rule.Position,
            pattern.TypeCode,
            pattern.Factory,
            pattern.Year,
            pattern.WorkObject,
            pattern.Clarification,
            pattern.SubClarification,
            pattern.ToString(),
            pattern.Specificity,
            matchCount);
    }

    private static string? Level(IReadOnlyList<string> path, int index)
    {
        return index < path.Count ? path[index] : null;
    }

    private static Dictionary<int, int> CountBy(IEnumerable<int> ids)
    {
        return ids.GroupBy(id => id).ToDictionary(group => group.Key, group => group.Count());
    }
}
