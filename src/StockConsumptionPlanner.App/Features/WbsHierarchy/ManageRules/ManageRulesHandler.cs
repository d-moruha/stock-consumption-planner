using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.WbsHierarchy.GetRules;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.ManageRules;

public sealed class ManageRulesHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    GetRulesHandler rulesHandler,
    TimeProvider timeProvider)
{
    public async Task<WbsHierarchyResult<WbsRuleDto>> CreateAsync(
        WbsRuleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        WbsRulePattern pattern = request.ToPattern();
        WbsHierarchyError? error = data.EnsureRevision(request.Revision)
            ?? PrepareRule(data, request.NodeId, ref pattern, exceptRuleId: null)
            ?? WbsRuleInheritance.AdaptDescendants(
                data.Tree,
                data.Rules,
                request.NodeId,
                oldPattern: null,
                pattern);
        if (error is not null)
        {
            return error;
        }

        WbsMappingRule rule = new()
        {
            NodeId = request.NodeId,
            CreatedAtUtc = timeProvider.GetUtcNow()
        };
        rule.Apply(pattern);

        List<WbsMappingRule> ordered = data.Rules.ToList();
        int index = WbsResolver.InsertionIndex(
            ordered.Select(r => r.ToSnapshot()).ToList(),
            pattern);
        ordered.Insert(index, rule);
        Renumber(ordered);
        dbContext.WbsMappingRules.Add(rule);

        error = await dbContext.SaveRevisionAsync(
            data,
            WbsHierarchyError.StaleVersion,
            cancellationToken);
        return error ?? await RuleResultAsync(rule.Id, cancellationToken);
    }

    public async Task<WbsHierarchyResult<WbsRuleDto>> UpdateAsync(
        int id,
        WbsRuleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        if (data.EnsureRevision(request.Revision) is WbsHierarchyError stale)
        {
            return stale;
        }

        WbsMappingRule? rule = data.Rules.SingleOrDefault(r => r.Id == id);
        if (rule is null)
        {
            return WbsHierarchyError.RuleNotFound(id);
        }

        WbsRulePattern pattern = request.ToPattern();
        WbsRulePattern oldPattern = rule.Pattern;
        WbsHierarchyError? invalid = PrepareRule(
            data,
            request.NodeId,
            ref pattern,
            exceptRuleId: id)
            ?? WbsRuleInheritance.AdaptDescendants(
                data.Tree,
                data.Rules,
                rule.NodeId,
                oldPattern,
                pattern);
        if (invalid is not null)
        {
            return invalid;
        }

        rule.NodeId = request.NodeId;
        rule.Apply(pattern);

        WbsHierarchyError? error = await dbContext.SaveRevisionAsync(
            data,
            WbsHierarchyError.StaleVersion,
            cancellationToken);
        return error ?? await RuleResultAsync(id, cancellationToken);
    }

    public async Task<WbsHierarchyResult<bool>> DeleteAsync(
        int id,
        int revision,
        CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        if (data.EnsureRevision(revision) is WbsHierarchyError stale)
        {
            return stale;
        }

        WbsMappingRule? rule = data.Rules.SingleOrDefault(r => r.Id == id);
        if (rule is null)
        {
            return WbsHierarchyError.RuleNotFound(id);
        }

        dbContext.WbsMappingRules.Remove(rule);
        Renumber(data.Rules.Where(r => r.Id != id).ToList());

        WbsHierarchyError? error = await dbContext.SaveRevisionAsync(
            data,
            WbsHierarchyError.StaleVersion,
            cancellationToken);
        return error ?? WbsHierarchyResult<bool>.Success(true);
    }

    public async Task<WbsHierarchyResult<WbsRulesDto>> ReorderAsync(
        ReorderWbsRulesRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        if (data.EnsureRevision(request.Revision) is WbsHierarchyError stale)
        {
            return stale;
        }

        IReadOnlyList<int>? ids = request.RuleIds;
        bool sameSet = ids is not null
            && ids.Count == data.Rules.Count
            && ids.Distinct().Count() == ids.Count
            && data.Rules.All(rule => ids.Contains(rule.Id));
        if (!sameSet)
        {
            return WbsHierarchyError.Validation("Rule ids must list every rule exactly once.");
        }

        Dictionary<int, WbsMappingRule> rules = data.Rules.ToDictionary(rule => rule.Id);
        Renumber(ids!.Select(ruleId => rules[ruleId]).ToList());

        WbsHierarchyError? error = await dbContext.SaveRevisionAsync(
            data,
            WbsHierarchyError.StaleVersion,
            cancellationToken);
        return error
            ?? WbsHierarchyResult<WbsRulesDto>.Success(
                await rulesHandler.GetAsync(cancellationToken));
    }

    private static WbsHierarchyError? PrepareRule(
        WbsHierarchyData data,
        int nodeId,
        ref WbsRulePattern pattern,
        int? exceptRuleId)
    {
        if (!data.Tree.Contains(nodeId))
        {
            return WbsHierarchyError.NodeNotFound(nodeId);
        }

        if (pattern.Validate() is string message)
        {
            return WbsHierarchyError.Validation(message);
        }

        IReadOnlyList<WbsRulePattern> ancestors = WbsRuleInheritance.AncestorRules(
            data.Tree,
            data.Rules,
            nodeId);
        if (!WbsRuleInheritance.TryApply(
                pattern,
                ancestors,
                out WbsRulePattern applied,
                out WbsHierarchyError? error))
        {
            return error;
        }

        pattern = applied;
        WbsRulePattern stored = applied;
        bool duplicate = data.Rules.Any(rule => rule.Id != exceptRuleId && rule.Pattern == stored);
        return duplicate ? WbsHierarchyError.DuplicateRule(stored) : null;
    }

    private static void Renumber(IReadOnlyList<WbsMappingRule> ordered)
    {
        for (int index = 0; index < ordered.Count; index++)
        {
            ordered[index].Position = index + 1;
        }
    }

    private async Task<WbsHierarchyResult<WbsRuleDto>> RuleResultAsync(
        int id,
        CancellationToken cancellationToken)
    {
        WbsRulesDto rules = await rulesHandler.GetAsync(cancellationToken);
        WbsRuleDto? rule = rules.Rules.SingleOrDefault(r => r.Id == id);
        return rule is null
            ? WbsHierarchyError.RuleNotFound(id)
            : WbsHierarchyResult<WbsRuleDto>.Success(rule);
    }
}
