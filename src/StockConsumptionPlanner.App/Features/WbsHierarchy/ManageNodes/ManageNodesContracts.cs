namespace StockConsumptionPlanner.App.Features.WbsHierarchy.ManageNodes;

public sealed record CreateWbsNodeRequest(int? ParentId, string? Name, int Revision);

public sealed record RenameWbsNodeRequest(string? Name, int Version);

public sealed record MoveWbsNodeRequest(int? NewParentId, int Revision);

public sealed record ReorderWbsNodesRequest(IReadOnlyList<int>? ChildIds, int Revision);
