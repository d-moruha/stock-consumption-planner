using System.Text.Json.Serialization;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PlanFulfillmentStatus
{
    InProgress,
    Fulfilled,
    NotFulfilled
}

public sealed record PlanFulfillmentDto(
    PlanFulfillmentStatus Status,
    int MatchedDocumentItemCount,
    decimal MatchedQuantity,
    decimal FulfillmentPercent,
    DateOnly ClosesOn);

public sealed record FulfillmentCandidate(
    string Material,
    string? Batch,
    string MovementType,
    DateOnly DocumentDate,
    string? WbsElement,
    decimal Quantity);
