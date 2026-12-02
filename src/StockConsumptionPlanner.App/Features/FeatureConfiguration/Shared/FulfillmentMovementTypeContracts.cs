using System.Text.Json.Serialization;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

public sealed record FulfillmentMovementTypeDto(
    string MovementType,
    string? MovementTypeText,
    int DocumentItemCount,
    bool IsSelected);

public sealed record FulfillmentMovementTypesDto(
    int Revision,
    IReadOnlyList<FulfillmentMovementTypeDto> MovementTypes)
{
    [JsonIgnore]
    public IEnumerable<string> Selected =>
        MovementTypes.Where(type => type.IsSelected).Select(type => type.MovementType);
}
