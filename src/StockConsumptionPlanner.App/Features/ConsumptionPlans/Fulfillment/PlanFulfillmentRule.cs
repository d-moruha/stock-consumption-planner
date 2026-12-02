using System.Text.Json;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;

public sealed record PlanFulfillmentWbsNode(int Id, string Name);

public sealed record PlanFulfillmentRule(
    IReadOnlyList<string> MovementTypes,
    string MaterialNumber,
    string? Batch,
    FulfillmentWbsMatching WbsMatching,
    string? WbsElement,
    int? WbsHierarchyLevel,
    IReadOnlyList<PlanFulfillmentWbsNode>? WbsPath,
    int? ClosingDay = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool MatchesByHierarchy =>
        WbsMatching == FulfillmentWbsMatching.HierarchyLevel && WbsPath is { Count: > 0 };

    public int EffectiveClosingDay => ClosingDay ?? FulfillmentClosing.DefaultDay;

    public DateOnly ClosesOn(PlanTargetMonth target)
    {
        PlanTargetMonth next = target.Next();
        return new DateOnly(next.Year, next.Month, EffectiveClosingDay);
    }

    public string Serialize() => JsonSerializer.Serialize(this, JsonOptions);

    public static PlanFulfillmentRule? Deserialize(string? json)
    {
        return string.IsNullOrWhiteSpace(json)
            ? null
            : JsonSerializer.Deserialize<PlanFulfillmentRule>(json, JsonOptions);
    }

    public static string? NormalizeText(string? value)
    {
        string? trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
