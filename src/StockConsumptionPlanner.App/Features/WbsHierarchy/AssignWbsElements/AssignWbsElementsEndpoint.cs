using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.AssignWbsElements;

public static class AssignWbsElementsEndpoint
{
    public static IEndpointRouteBuilder MapAssignWbsElementsEndpoint(
        this IEndpointRouteBuilder group)
    {
        group.MapPut("/mappings", HandleAsync);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        AssignWbsElementsRequest request,
        AssignWbsElementsHandler handler,
        CancellationToken cancellationToken)
    {
        WbsHierarchyResult<AssignWbsElementsResultDto> result =
            await handler.HandleAsync(request, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.Error!.ToHttpResult();
    }
}
