namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

public static class WbsRuleInheritance
{
    public static IReadOnlyList<WbsRulePattern> AncestorRules(
        WbsTree tree,
        IReadOnlyList<WbsMappingRule> rules,
        int nodeId,
        Func<int, int?>? parentOf = null,
        Func<WbsMappingRule, WbsRulePattern>? patternOf = null)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(rules);

        int? parentId = Parent(tree, nodeId, parentOf);
        while (parentId is int parent)
        {
            List<WbsRulePattern> found = rules
                .Where(rule => rule.NodeId == parent)
                .Select(rule => patternOf is null ? rule.Pattern : patternOf(rule))
                .ToList();
            if (found.Count > 0)
            {
                return found;
            }

            parentId = Parent(tree, parent, parentOf);
        }

        return [];
    }

    public static bool TryApply(
        WbsRulePattern pattern,
        IReadOnlyList<WbsRulePattern> ancestors,
        out WbsRulePattern applied,
        out WbsHierarchyError? error)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(ancestors);

        applied = pattern;
        error = null;
        if (ancestors.Count == 0)
        {
            return true;
        }

        List<WbsRulePattern> candidates = ancestors
            .Where(ancestor => !pattern.ConflictsWith(ancestor))
            .ToList();
        if (candidates.Count == 0)
        {
            error = WbsHierarchyError.OverridesInheritedRule();
            return false;
        }

        if (!TryChoose(pattern, candidates, out WbsRulePattern chosen, out error))
        {
            return false;
        }

        applied = pattern.MergeUnder(chosen);
        if (!applied.IsStricterThan(chosen))
        {
            error = WbsHierarchyError.RuleNotExtended();
            return false;
        }

        return true;
    }

    public static WbsHierarchyError? AdaptDescendants(
        WbsTree tree,
        IReadOnlyList<WbsMappingRule> rules,
        int nodeId,
        WbsRulePattern? oldPattern,
        WbsRulePattern newPattern)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(newPattern);

        IReadOnlySet<int> subtree = tree.SubtreeOf(nodeId);
        foreach (WbsMappingRule child in rules)
        {
            if (child.NodeId == nodeId || !subtree.Contains(child.NodeId))
            {
                continue;
            }

            if (oldPattern is not null && !child.Pattern.Refines(oldPattern))
            {
                continue;
            }

            if (oldPattern is null && child.Pattern.ConflictsWith(newPattern))
            {
                bool followsSibling = rules.Any(rule =>
                    rule.NodeId == nodeId
                    && child.Pattern.Refines(rule.Pattern)
                    && rule.Pattern != newPattern);
                if (!followsSibling)
                {
                    return WbsHierarchyError.OverridesInheritedRule();
                }

                continue;
            }

            WbsRulePattern own = oldPattern is null
                ? child.Pattern
                : child.Pattern.Without(oldPattern);
            if (own.ConflictsWith(newPattern))
            {
                return WbsHierarchyError.OverridesInheritedRule();
            }

            WbsRulePattern merged = own.MergeUnder(newPattern);
            if (!merged.IsStricterThan(newPattern))
            {
                return WbsHierarchyError.RuleNotExtended();
            }

            child.Apply(merged);
        }

        return null;
    }

    /// <summary>
    /// Re-inherits every rule of a moved subtree, top down: segments that came from the old
    /// parent rule are replaced by the new parent rule, and the rule's own segments are kept.
    /// </summary>
    public static WbsHierarchyError? AdaptMovedSubtree(
        WbsTree tree,
        IReadOnlyList<WbsMappingRule> rules,
        int movedId,
        int? newParentId)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(rules);

        Dictionary<int, WbsRulePattern> before =
            rules.ToDictionary(rule => rule.Id, rule => rule.Pattern);
        IReadOnlySet<int> subtree = tree.SubtreeOf(movedId);
        List<WbsMappingRule> moved = rules
            .Where(rule => subtree.Contains(rule.NodeId))
            .OrderBy(rule => tree.LevelOf(rule.NodeId))
            .ThenBy(rule => rule.Position)
            .ToList();

        foreach (WbsMappingRule rule in moved)
        {
            WbsRulePattern old = before[rule.Id];
            IReadOnlyList<WbsRulePattern> oldAncestors = AncestorRules(
                tree,
                rules,
                rule.NodeId,
                patternOf: ancestor => before[ancestor.Id]);
            WbsRulePattern own = OldBase(old, oldAncestors) is WbsRulePattern oldBase
                ? old.Without(oldBase)
                : old;

            IReadOnlyList<WbsRulePattern> newAncestors = AncestorRules(
                tree,
                rules,
                rule.NodeId,
                id => id == movedId ? newParentId : tree.Get(id).ParentId);
            if (!TryApply(
                    own,
                    newAncestors,
                    out WbsRulePattern applied,
                    out WbsHierarchyError? error))
            {
                return error;
            }

            if (applied.Specificity == 0)
            {
                return WbsHierarchyError.RuleNotExtended();
            }

            rule.Apply(applied);
        }

        WbsRulePattern? duplicate = rules
            .GroupBy(rule => rule.Pattern)
            .FirstOrDefault(group => group.Count() > 1)?.Key;
        return duplicate is null ? null : WbsHierarchyError.DuplicateRule(duplicate);
    }

    private static WbsRulePattern? OldBase(
        WbsRulePattern pattern,
        IReadOnlyList<WbsRulePattern> ancestors)
    {
        List<WbsRulePattern> candidates = ancestors
            .Where(ancestor => !pattern.ConflictsWith(ancestor))
            .ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        List<WbsRulePattern> refined = candidates.Where(pattern.Refines).ToList();
        List<WbsRulePattern> pool = refined.Count > 0 ? refined : candidates;
        return pool.OrderByDescending(ancestor => ancestor.Specificity).First();
    }

    private static bool TryChoose(
        WbsRulePattern pattern,
        List<WbsRulePattern> candidates,
        out WbsRulePattern chosen,
        out WbsHierarchyError? error)
    {
        chosen = candidates[0];
        error = null;
        if (candidates.Count == 1)
        {
            return true;
        }

        List<WbsRulePattern> refined = candidates.Where(pattern.Refines).ToList();
        List<WbsRulePattern> pool = refined.Count > 0 ? refined : candidates;
        int max = pool.Max(ancestor => ancestor.Specificity);
        List<WbsRulePattern> top = pool.Where(ancestor => ancestor.Specificity == max).ToList();
        if (top.Count != 1)
        {
            error = WbsHierarchyError.AmbiguousInheritedRule();
            return false;
        }

        chosen = top[0];
        return true;
    }

    private static int? Parent(WbsTree tree, int nodeId, Func<int, int?>? parentOf)
    {
        return parentOf is null ? tree.Get(nodeId).ParentId : parentOf(nodeId);
    }
}
