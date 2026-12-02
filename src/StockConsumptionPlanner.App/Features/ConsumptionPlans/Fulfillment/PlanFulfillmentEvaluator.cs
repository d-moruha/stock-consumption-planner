using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;

public static class PlanFulfillmentEvaluator
{
    private const int MaterialChunkSize = 500;

    public static async Task<IReadOnlyDictionary<int, PlanFulfillmentDto>> EvaluateFulfillmentAsync(
        this PlannerDbContext dbContext,
        IEnumerable<ConsumptionPlan> plans,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(plans);

        List<(ConsumptionPlan Plan, PlanFulfillmentRule Rule)> ruled = plans
            .Select(plan => (Plan: plan, Rule: plan.FulfillmentRule))
            .Where(pair => pair.Rule is not null)
            .Select(pair => (pair.Plan, pair.Rule!))
            .ToList();
        if (ruled.Count == 0)
        {
            return new Dictionary<int, PlanFulfillmentDto>();
        }

        List<FulfillmentCandidate> candidates =
            await LoadCandidatesAsync(dbContext, ruled, cancellationToken);
        WbsHierarchyData? hierarchy = ruled.Any(pair => pair.Rule.MatchesByHierarchy)
            && candidates.Count > 0
            ? await dbContext.LoadHierarchyAsync(cancellationToken)
            : null;
        Dictionary<string, IReadOnlyList<int>?> paths = new(StringComparer.Ordinal);

        return ruled.ToDictionary(
            pair => pair.Plan.Id,
            pair => Evaluate(
                pair.Rule,
                pair.Plan.Target,
                pair.Plan.PlannedQuantity,
                today,
                candidates,
                CurrentPath));

        IReadOnlyList<int>? CurrentPath(string wbsElement, int level)
        {
            string key = $"{level}|{wbsElement}";
            if (!paths.TryGetValue(key, out IReadOnlyList<int>? path))
            {
                path = hierarchy is null
                    ? null
                    : PlanFulfillmentRuleFactory.PathOf(hierarchy, wbsElement, level)
                        ?.Select(node => node.Id)
                        .ToList();
                paths[key] = path;
            }

            return path;
        }
    }

    public static PlanFulfillmentDto Evaluate(
        PlanFulfillmentRule rule,
        PlanTargetMonth target,
        decimal plannedQuantity,
        DateOnly today,
        IEnumerable<FulfillmentCandidate> candidates,
        Func<string, int, IReadOnlyList<int>?> currentPath)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(currentPath);

        List<FulfillmentCandidate> matched = candidates
            .Where(candidate => Matches(rule, target, candidate)
                && WbsMatches(rule, candidate, currentPath))
            .ToList();
        decimal matchedQuantity = matched.Sum(candidate => Math.Abs(candidate.Quantity));
        DateOnly closesOn = rule.ClosesOn(target);
        PlanFulfillmentStatus status = today <= closesOn
            ? PlanFulfillmentStatus.InProgress
            : matchedQuantity >= plannedQuantity
                ? PlanFulfillmentStatus.Fulfilled
                : PlanFulfillmentStatus.NotFulfilled;
        return new PlanFulfillmentDto(
            status,
            matched.Count,
            matchedQuantity,
            Percent(matchedQuantity, plannedQuantity),
            closesOn);
    }

    private static bool Matches(
        PlanFulfillmentRule rule,
        PlanTargetMonth target,
        FulfillmentCandidate candidate)
    {
        return candidate.DocumentDate.Year == target.Year
            && candidate.DocumentDate.Month == target.Month
            && rule.MovementTypes.Contains(candidate.MovementType, StringComparer.Ordinal)
            && string.Equals(
                candidate.Material.Trim(),
                rule.MaterialNumber,
                StringComparison.Ordinal)
            && string.Equals(
                PlanFulfillmentRule.NormalizeText(candidate.Batch),
                rule.Batch,
                StringComparison.Ordinal);
    }

    private static bool WbsMatches(
        PlanFulfillmentRule rule,
        FulfillmentCandidate candidate,
        Func<string, int, IReadOnlyList<int>?> currentPath)
    {
        string? wbsElement = PlanFulfillmentRule.NormalizeText(candidate.WbsElement);
        if (!rule.MatchesByHierarchy)
        {
            return string.Equals(wbsElement, rule.WbsElement, StringComparison.Ordinal);
        }

        return wbsElement is not null
            && currentPath(wbsElement, rule.WbsHierarchyLevel!.Value) is IReadOnlyList<int> path
            && path.SequenceEqual(rule.WbsPath!.Select(node => node.Id));
    }

    private static async Task<List<FulfillmentCandidate>> LoadCandidatesAsync(
        PlannerDbContext dbContext,
        IReadOnlyList<(ConsumptionPlan Plan, PlanFulfillmentRule Rule)> ruled,
        CancellationToken cancellationToken)
    {
        string[] movementTypes = ruled
            .SelectMany(pair => pair.Rule.MovementTypes)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (movementTypes.Length == 0)
        {
            return [];
        }

        DateOnly from = ruled.Min(pair => MonthStart(pair.Plan.Target));
        DateOnly to = ruled.Max(pair => MonthStart(pair.Plan.Target)).AddMonths(1).AddDays(-1);
        List<FulfillmentCandidate> candidates = [];
        foreach (string[] materials in ruled
                     .Select(pair => pair.Rule.MaterialNumber)
                     .Distinct(StringComparer.Ordinal)
                     .Chunk(MaterialChunkSize))
        {
            candidates.AddRange(await dbContext.MaterialDocumentItems
                .AsNoTracking()
                .Where(item => materials.Contains(item.Material)
                    && movementTypes.Contains(item.MovementType)
                    && item.DocumentDate >= from
                    && item.DocumentDate <= to)
                .Select(item => new FulfillmentCandidate(
                    item.Material,
                    item.Batch,
                    item.MovementType,
                    item.DocumentDate,
                    item.WbsElement,
                    item.Quantity))
                .ToListAsync(cancellationToken));
        }

        return candidates;
    }

    private static decimal Percent(decimal matchedQuantity, decimal plannedQuantity)
    {
        return plannedQuantity <= 0m
            ? 0m
            : decimal.Round(
                matchedQuantity / plannedQuantity * 100m,
                1,
                MidpointRounding.AwayFromZero);
    }

    private static DateOnly MonthStart(PlanTargetMonth target) => new(target.Year, target.Month, 1);
}
