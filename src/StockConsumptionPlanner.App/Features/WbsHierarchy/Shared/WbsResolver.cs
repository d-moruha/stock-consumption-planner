using System.Text.Json.Serialization;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WbsResolutionSource
{
    None,
    Exact,
    Rule
}

public sealed record WbsRuleSnapshot(int Id, int NodeId, int Position, WbsRulePattern Pattern);

public sealed record WbsResolution(
    WbsElementCode? Code,
    int? NodeId,
    WbsResolutionSource Source,
    int? RuleId);

/// <summary>
/// Resolves a WBS element to a node: an exact mapping first, then the first matching rule.
/// Values outside the template stay unassigned.
/// </summary>
public sealed class WbsResolver
{
    private readonly IReadOnlyDictionary<string, int> _exactMappings;
    private readonly List<WbsRuleSnapshot> _rules;

    public WbsResolver(
        IReadOnlyDictionary<string, int> exactMappings,
        IEnumerable<WbsRuleSnapshot> rules)
    {
        ArgumentNullException.ThrowIfNull(exactMappings);
        ArgumentNullException.ThrowIfNull(rules);

        _exactMappings = exactMappings;
        _rules = Ordered(rules);
    }

    public IReadOnlyList<WbsRuleSnapshot> Rules => _rules;

    public static List<WbsRuleSnapshot> Ordered(IEnumerable<WbsRuleSnapshot> rules)
    {
        return rules.OrderBy(rule => rule.Position).ThenBy(rule => rule.Id).ToList();
    }

    /// <summary>New rules go above every rule with fewer set segments.</summary>
    public static int InsertionIndex(
        IReadOnlyList<WbsRuleSnapshot> orderedRules,
        WbsRulePattern pattern)
    {
        ArgumentNullException.ThrowIfNull(orderedRules);
        ArgumentNullException.ThrowIfNull(pattern);

        for (int index = 0; index < orderedRules.Count; index++)
        {
            if (orderedRules[index].Pattern.Specificity < pattern.Specificity)
            {
                return index;
            }
        }

        return orderedRules.Count;
    }

    public WbsResolution Resolve(string wbsElement)
    {
        if (!WbsElementCode.TryParse(wbsElement, out WbsElementCode? code))
        {
            return new WbsResolution(null, null, WbsResolutionSource.None, null);
        }

        if (_exactMappings.TryGetValue(wbsElement, out int nodeId))
        {
            return new WbsResolution(code, nodeId, WbsResolutionSource.Exact, null);
        }

        WbsRuleSnapshot? best = null;
        foreach (WbsRuleSnapshot rule in _rules)
        {
            if (!rule.Pattern.Matches(code))
            {
                continue;
            }

            if (best is null || rule.Pattern.IsStricterThan(best.Pattern))
            {
                best = rule;
            }
        }

        return best is null
            ? new WbsResolution(code, null, WbsResolutionSource.None, null)
            : new WbsResolution(code, best.NodeId, WbsResolutionSource.Rule, best.Id);
    }
}
