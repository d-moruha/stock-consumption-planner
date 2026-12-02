using System.Text.Json.Serialization;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PlanFulfillmentStatus
{
    NotFulfilled,
    Fulfilled
}

public sealed record PlanFulfillmentDto(
    PlanFulfillmentStatus Status,
    int MatchedDocumentItemCount,
    decimal MatchedQuantity);

public sealed record FulfillmentCandidate(
    string Material,
    string? Batch,
    string MovementType,
    DateOnly DocumentDate,
    string? WbsElement,
    decimal Quantity);
