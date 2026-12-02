namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.CreatePlan;

public sealed record CreateConsumptionPlanRequest(
    string? MaterialNumber,
    string? BatchNumber,
    string? WbsElement,
    int TargetYear,
    int TargetMonth,
    decimal PlannedQuantity);
