using System.Text.Json.Serialization;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FulfillmentWbsMatching
{
    Strict,
    HierarchyLevel
}

public static class FulfillmentClosing
{
    public const int DefaultDay = 15;

    public const int MinDay = 1;

    public const int MaxDay = 28;
}

public sealed record FulfillmentMovementTypeDto(
    string MovementType,
    string? MovementTypeText,
    int DocumentItemCount,
    bool IsSelected);

public sealed record FulfillmentConfigurationDto(
    int Revision,
    FulfillmentWbsMatching WbsMatching,
    int? WbsHierarchyLevel,
    IReadOnlyList<FulfillmentMovementTypeDto> MovementTypes,
    int FulfillmentClosingDay = FulfillmentClosing.DefaultDay)
{
    [JsonIgnore]
    public IEnumerable<string> Selected =>
        MovementTypes.Where(type => type.IsSelected).Select(type => type.MovementType);
}

public sealed record FulfillmentRuleSettings(
    IReadOnlyList<string> MovementTypes,
    FulfillmentWbsMatching WbsMatching,
    int? WbsHierarchyLevel,
    int FulfillmentClosingDay = FulfillmentClosing.DefaultDay);
