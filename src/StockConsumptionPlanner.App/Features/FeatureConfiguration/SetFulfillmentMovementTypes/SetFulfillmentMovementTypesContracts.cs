namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentMovementTypes;

public sealed record SetFulfillmentMovementTypesRequest(
    IReadOnlyList<string>? MovementTypes,
    int Revision);
