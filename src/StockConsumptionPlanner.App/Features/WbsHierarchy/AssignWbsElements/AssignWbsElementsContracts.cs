namespace StockConsumptionPlanner.App.Features.WbsHierarchy.AssignWbsElements;

public sealed record AssignWbsElementsRequest(int? NodeId, IReadOnlyList<string>? WbsElements);

public sealed record AssignWbsElementsResultDto(int? NodeId, int Count);
