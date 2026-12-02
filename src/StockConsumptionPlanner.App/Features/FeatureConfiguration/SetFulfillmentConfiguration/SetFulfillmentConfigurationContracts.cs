using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentConfiguration;

public sealed record SetFulfillmentConfigurationRequest(
    IReadOnlyList<string>? MovementTypes,
    int Revision,
    int FulfillmentClosingDay = FulfillmentClosing.DefaultDay);
