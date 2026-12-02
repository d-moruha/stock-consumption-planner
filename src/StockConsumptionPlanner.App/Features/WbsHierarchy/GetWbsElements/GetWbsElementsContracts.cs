using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.GetWbsElements;

public enum WbsAssignmentFilter
{
    All,
    Assigned,
    Unassigned
}

public sealed record GetWbsElementsQuery(
    WbsAssignmentFilter Status = WbsAssignmentFilter.All,
    WbsResolutionSource? ResolvedBy = null,
    int? NodeId = null,
    bool IncludeDescendants = false,
    string? TypeCode = null,
    string? Factory = null,
    string? Year = null,
    string? WorkObject = null,
    string? Search = null,
    int? Page = null,
    int? PageSize = null);
