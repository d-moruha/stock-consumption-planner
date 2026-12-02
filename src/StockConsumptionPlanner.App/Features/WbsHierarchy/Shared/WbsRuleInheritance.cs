namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

public static class WbsRuleInheritance
{
    public static IReadOnlyList<WbsRulePattern> AncestorRules(
        WbsTree tree,
        IReadOnlyList<WbsMappingRule> rules,
        int nodeId,
        Func<int, int?>? parentOf = null)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(rules);

        int? parentId = Parent(tree, nodeId, parentOf);
        while (parentId is int parent)
        {
            List<WbsRulePattern> found = rules
                .Where(rule => rule.NodeId == parent)
                .Select(rule => rule.Pattern)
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
        if (applied.Specificity <= chosen.Specificity)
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
            if (merged.Specificity <= newPattern.Specificity)
            {
                return WbsHierarchyError.RuleNotExtended();
            }

            child.Apply(merged);
        }

        return null;
    }

    public static WbsHierarchyError? AdaptMovedSubtree(
        WbsTree tree,
        IReadOnlyList<WbsMappingRule> rules,
        int movedId,
        int? newParentId)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(rules);

        foreach (WbsMappingRule rule in rules)
        {
            if (!tree.SubtreeOf(movedId).Contains(rule.NodeId))
            {
                continue;
            }

            IReadOnlyList<WbsRulePattern> ancestors = AncestorRules(
                tree,
                rules,
                rule.NodeId,
                id => id == movedId ? newParentId : tree.Get(id).ParentId);
            if (!TryApply(
                    rule.Pattern,
                    ancestors,
                    out WbsRulePattern applied,
                    out WbsHierarchyError? error))
            {
                return error;
            }

            if (applied != rule.Pattern)
            {
                rule.Apply(applied);
            }
        }

        return null;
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
