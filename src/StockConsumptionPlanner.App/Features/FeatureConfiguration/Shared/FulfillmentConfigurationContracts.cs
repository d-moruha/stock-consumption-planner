using System.Text.Json.Serialization;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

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
    IReadOnlyList<FulfillmentMovementTypeDto> MovementTypes,
    int FulfillmentClosingDay = FulfillmentClosing.DefaultDay)
{
    [JsonIgnore]
    public IEnumerable<string> Selected =>
        MovementTypes.Where(type => type.IsSelected).Select(type => type.MovementType);
}

public sealed record FulfillmentRuleSettings(
    IReadOnlyList<string> MovementTypes,
    int FulfillmentClosingDay = FulfillmentClosing.DefaultDay);
