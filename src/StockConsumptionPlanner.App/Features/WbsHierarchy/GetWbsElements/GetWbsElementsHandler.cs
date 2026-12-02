using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.GetWbsElements;

public sealed class GetWbsElementsHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    WbsHierarchyReadModel readModel)
{
    public async Task<WbsHierarchyResult<PagedResult<WbsElementDto>>> ListAsync(
        GetWbsElementsQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        if (query.NodeId is int nodeId && !data.Tree.Contains(nodeId))
        {
            return WbsHierarchyError.NodeNotFound(nodeId);
        }

        IReadOnlyList<WbsStockSummary> stock =
            await dbContext.LoadActiveWbsStockAsync(cancellationToken);
        List<WbsElementDto> matches = Filter(readModel.ToElements(data, stock), data.Tree, query)
            .ToList();

        (int page, int pageSize) = PagedResult<WbsElementDto>.Normalize(query.Page, query.PageSize);
        List<WbsElementDto> items = matches.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return WbsHierarchyResult<PagedResult<WbsElementDto>>.Success(
            new PagedResult<WbsElementDto>(items, matches.Count, page, pageSize));
    }

    private static IEnumerable<WbsElementDto> Filter(
        IEnumerable<WbsElementDto> elements,
        WbsTree tree,
        GetWbsElementsQuery query)
    {
        IEnumerable<WbsElementDto> result = query.Status switch
        {
            WbsAssignmentFilter.Assigned => elements.Where(e => e.NodeId is not null),
            WbsAssignmentFilter.Unassigned => elements.Where(e => e.NodeId is null),
            _ => elements
        };

        if (query.ResolvedBy is WbsResolutionSource source)
        {
            result = result.Where(e => e.ResolvedBy == source);
        }

        if (query.NodeId is int nodeId)
        {
            IReadOnlySet<int> nodes = query.IncludeDescendants
                ? tree.SubtreeOf(nodeId)
                : new HashSet<int> { nodeId };
            result = result.Where(e => e.NodeId is int id && nodes.Contains(id));
        }

        result = WhereSegment(result, query.TypeCode, e => e.TypeCode);
        result = WhereSegment(result, query.Factory, e => e.Factory);
        result = WhereSegment(result, query.Year, e => e.Year);
        result = WhereSegment(result, query.WorkObject, e => e.WorkObject);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            string search = query.Search.Trim();
            result = result.Where(e =>
                e.WbsElement.Contains(search, StringComparison.OrdinalIgnoreCase)
                || e.Path.Any(name => name.Contains(search, StringComparison.OrdinalIgnoreCase)));
        }

        return result;
    }

    private static IEnumerable<WbsElementDto> WhereSegment(
        IEnumerable<WbsElementDto> elements,
        string? value,
        Func<WbsElementDto, string?> segment)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return elements;
        }

        string expected = value.Trim().ToUpperInvariant();
        return elements.Where(e => string.Equals(segment(e), expected, StringComparison.Ordinal));
    }
}
