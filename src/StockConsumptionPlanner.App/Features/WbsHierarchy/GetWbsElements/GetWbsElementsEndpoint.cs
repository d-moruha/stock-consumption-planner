using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.GetWbsElements;

public static class GetWbsElementsEndpoint
{
    public static IEndpointRouteBuilder MapGetWbsElementsEndpoint(this IEndpointRouteBuilder group)
    {
        group.MapGet("/wbs-elements", HandleAsync);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        GetWbsElementsHandler handler,
        string? status,
        string? resolvedBy,
        int? nodeId,
        bool? includeDescendants,
        string? type,
        string? factory,
        string? year,
        string? @object,
        string? search,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken)
    {
        WbsAssignmentFilter filter = WbsAssignmentFilter.All;
        if (!string.IsNullOrWhiteSpace(status)
            && (!Enum.TryParse(status, ignoreCase: true, out filter) || !Enum.IsDefined(filter)))
        {
            return WbsHierarchyError.Validation("Status must be one of: all, assigned, unassigned.")
                .ToHttpResult();
        }

        WbsResolutionSource? source = null;
        if (!string.IsNullOrWhiteSpace(resolvedBy))
        {
            if (!Enum.TryParse(resolvedBy, ignoreCase: true, out WbsResolutionSource parsed)
                || parsed == WbsResolutionSource.None
                || !Enum.IsDefined(parsed))
            {
                return WbsHierarchyError.Validation("ResolvedBy must be one of: exact, rule.")
                    .ToHttpResult();
            }

            source = parsed;
        }

        GetWbsElementsQuery query = new(
            filter,
            source,
            nodeId,
            includeDescendants ?? false,
            type,
            factory,
            year,
            @object,
            search,
            page,
            pageSize);
        WbsHierarchyResult<PagedResult<WbsElementDto>> result =
            await handler.ListAsync(query, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.Error!.ToHttpResult();
    }
}
