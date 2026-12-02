using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.SetFulfillmentConfiguration;

public sealed record SetFulfillmentConfigurationRequest(
    IReadOnlyList<string>? MovementTypes,
    int Revision,
    FulfillmentWbsMatching WbsMatching = FulfillmentWbsMatching.Strict,
    int? WbsHierarchyLevel = null,
    int FulfillmentClosingDay = FulfillmentClosing.DefaultDay);
