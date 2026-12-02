using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.ManageRules;

public static class ManageRulesEndpoints
{
    public static IEndpointRouteBuilder MapManageRulesEndpoints(this IEndpointRouteBuilder group)
    {
        group.MapPost("/rules", CreateAsync);
        group.MapPut("/rules/{id:int}", UpdateAsync);
        group.MapDelete("/rules/{id:int}", DeleteAsync);
        group.MapPost("/rules/reorder", ReorderAsync);
        return group;
    }

    private static async Task<IResult> CreateAsync(
        WbsRuleRequest request,
        ManageRulesHandler handler,
        CancellationToken cancellationToken)
    {
        WbsHierarchyResult<WbsRuleDto> result =
            await handler.CreateAsync(request, cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/wbs-hierarchy/rules/{result.Value!.Id}", result.Value)
            : result.Error!.ToHttpResult();
    }

    private static async Task<IResult> UpdateAsync(
        int id,
        WbsRuleRequest request,
        ManageRulesHandler handler,
        CancellationToken cancellationToken)
    {
        WbsHierarchyResult<WbsRuleDto> result =
            await handler.UpdateAsync(id, request, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.Error!.ToHttpResult();
    }

    private static async Task<IResult> DeleteAsync(
        int id,
        int revision,
        ManageRulesHandler handler,
        CancellationToken cancellationToken)
    {
        WbsHierarchyResult<bool> result =
            await handler.DeleteAsync(id, revision, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : result.Error!.ToHttpResult();
    }

    private static async Task<IResult> ReorderAsync(
        ReorderWbsRulesRequest request,
        ManageRulesHandler handler,
        CancellationToken cancellationToken)
    {
        WbsHierarchyResult<WbsRulesDto> result =
            await handler.ReorderAsync(request, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.Error!.ToHttpResult();
    }
}
