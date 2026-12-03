using System.Text.Json;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;

public sealed record PlanFulfillmentRule(
    IReadOnlyList<string> MovementTypes,
    string MaterialNumber,
    string? Batch,
    string? WbsElement,
    int? ClosingDay = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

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
        string trimmed = StockEntityKey.Normalize(value);
        return trimmed.Length == 0 ? null : trimmed;
    }
}
