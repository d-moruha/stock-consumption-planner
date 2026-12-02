using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.ManageNodes;

public static class ManageNodesEndpoints
{
    public static IEndpointRouteBuilder MapManageNodesEndpoints(this IEndpointRouteBuilder group)
    {
        group.MapPost("/nodes", CreateAsync);
        group.MapPut("/nodes/{id:int}", RenameAsync);
        group.MapPost("/nodes/{id:int}/move", MoveAsync);
        group.MapPost("/nodes/{id:int}/reorder", ReorderChildrenAsync);
        group.MapPost("/nodes/root/reorder", ReorderRootsAsync);
        group.MapDelete("/nodes/{id:int}", DeleteAsync);
        return group;
    }

    private static async Task<IResult> CreateAsync(
        CreateWbsNodeRequest request,
        ManageNodesHandler handler,
        CancellationToken cancellationToken)
    {
        WbsHierarchyResult<WbsNodeDto> result =
            await handler.CreateAsync(request, cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/wbs-hierarchy/nodes/{result.Value!.Id}", result.Value)
            : result.Error!.ToHttpResult();
    }

    private static async Task<IResult> RenameAsync(
        int id,
        RenameWbsNodeRequest request,
        ManageNodesHandler handler,
        CancellationToken cancellationToken)
    {
        return ToResult(await handler.RenameAsync(id, request, cancellationToken));
    }

    private static async Task<IResult> MoveAsync(
        int id,
        MoveWbsNodeRequest request,
        ManageNodesHandler handler,
        CancellationToken cancellationToken)
    {
        return ToResult(await handler.MoveAsync(id, request, cancellationToken));
    }

    private static async Task<IResult> ReorderChildrenAsync(
        int id,
        ReorderWbsNodesRequest request,
        ManageNodesHandler handler,
        CancellationToken cancellationToken)
    {
        return ToResult(await handler.ReorderAsync(id, request, cancellationToken));
    }

    private static async Task<IResult> ReorderRootsAsync(
        ReorderWbsNodesRequest request,
        ManageNodesHandler handler,
        CancellationToken cancellationToken)
    {
        return ToResult(await handler.ReorderAsync(null, request, cancellationToken));
    }

    private static async Task<IResult> DeleteAsync(
        int id,
        int revision,
        ManageNodesHandler handler,
        CancellationToken cancellationToken)
    {
        WbsHierarchyResult<bool> result =
            await handler.DeleteAsync(id, revision, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.Error!.ToHttpResult();
    }

    private static IResult ToResult<T>(WbsHierarchyResult<T> result)
    {
        return result.IsSuccess ? Results.Ok(result.Value) : result.Error!.ToHttpResult();
    }
}
