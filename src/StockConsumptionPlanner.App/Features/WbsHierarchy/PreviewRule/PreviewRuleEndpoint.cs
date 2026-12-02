using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.PreviewRule;

public static class PreviewRuleEndpoint
{
    public static IEndpointRouteBuilder MapPreviewRuleEndpoint(this IEndpointRouteBuilder group)
    {
        group.MapGet("/rules/preview", HandleAsync);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        PreviewRuleHandler handler,
        int? nodeId,
        string? typeCode,
        string? factory,
        string? year,
        string? workObject,
        string? clarification,
        string? subClarification,
        string? furtherDetails,
        CancellationToken cancellationToken)
    {
        WbsRulePattern pattern = new(
            typeCode,
            factory,
            year,
            workObject,
            clarification,
            subClarification,
            furtherDetails);
        WbsHierarchyResult<WbsRulePreviewDto> result =
            await handler.PreviewAsync(pattern, nodeId, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : result.Error!.ToHttpResult();
    }
}
