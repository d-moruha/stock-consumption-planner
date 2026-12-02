using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.WbsHierarchy.GetHierarchy;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.ManageNodes;

public sealed class ManageNodesHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    GetHierarchyHandler hierarchyHandler,
    TimeProvider timeProvider)
{
    public async Task<WbsHierarchyResult<WbsNodeDto>> CreateAsync(
        CreateWbsNodeRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        WbsHierarchyError? error = data.EnsureRevision(request.Revision)
            ?? data.Tree.ValidateCreate(request.ParentId, request.Name);
        if (error is not null)
        {
            return error;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string name = request.Name!.Trim();
        WbsNode node = new()
        {
            ParentId = request.ParentId,
            Name = name,
            NormalizedName = WbsTree.NormalizeName(name),
            SortOrder = NextSortOrder(data.Tree, request.ParentId),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Version = 1
        };
        dbContext.WbsNodes.Add(node);

        error = await dbContext.SaveRevisionAsync(
            data,
            () => WbsHierarchyError.DuplicateName(name),
            cancellationToken);
        return error ?? await NodeResultAsync(node.Id, cancellationToken);
    }

    public async Task<WbsHierarchyResult<WbsNodeDto>> RenameAsync(
        int id,
        RenameWbsNodeRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        WbsHierarchyError? error = data.Tree.ValidateRename(id, request.Name);
        if (error is not null)
        {
            return error;
        }

        WbsNode node = data.Nodes[id];
        if (node.Version != request.Version)
        {
            return WbsHierarchyError.StaleVersion();
        }

        string name = request.Name!.Trim();
        node.Name = name;
        node.NormalizedName = WbsTree.NormalizeName(name);
        node.UpdatedAtUtc = timeProvider.GetUtcNow();
        node.Version++;

        error = await dbContext.TrySaveAsync(
            () => WbsHierarchyError.DuplicateName(name),
            cancellationToken);
        return error ?? await NodeResultAsync(id, cancellationToken);
    }

    public async Task<WbsHierarchyResult<WbsHierarchyDto>> MoveAsync(
        int id,
        MoveWbsNodeRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        WbsHierarchyError? error = data.EnsureRevision(request.Revision)
            ?? data.Tree.ValidateMove(id, request.NewParentId);
        if (error is not null)
        {
            return error;
        }

        WbsNode node = data.Nodes[id];
        if (node.ParentId != request.NewParentId)
        {
            error = WbsRuleInheritance.AdaptMovedSubtree(
                data.Tree,
                data.Rules,
                id,
                request.NewParentId);
            if (error is not null)
            {
                return error;
            }

            node.ParentId = request.NewParentId;
            node.SortOrder = NextSortOrder(data.Tree, request.NewParentId);
            node.UpdatedAtUtc = timeProvider.GetUtcNow();
        }

        error = await dbContext.SaveRevisionAsync(
            data,
            () => WbsHierarchyError.DuplicateName(node.Name),
            cancellationToken);
        return error ?? await HierarchyResultAsync(cancellationToken);
    }

    public async Task<WbsHierarchyResult<WbsHierarchyDto>> ReorderAsync(
        int? parentId,
        ReorderWbsNodesRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        WbsHierarchyError? error = data.EnsureRevision(request.Revision)
            ?? data.Tree.ValidateReorder(parentId, request.ChildIds);
        if (error is not null)
        {
            return error;
        }

        for (int index = 0; index < request.ChildIds!.Count; index++)
        {
            data.Nodes[request.ChildIds[index]].SortOrder = index + 1;
        }

        error = await dbContext.SaveRevisionAsync(
            data,
            WbsHierarchyError.StaleVersion,
            cancellationToken);
        return error ?? await HierarchyResultAsync(cancellationToken);
    }

    public async Task<WbsHierarchyResult<bool>> DeleteAsync(
        int id,
        int revision,
        CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        if (data.EnsureRevision(revision) is WbsHierarchyError stale)
        {
            return stale;
        }

        if (!data.Tree.Contains(id))
        {
            return WbsHierarchyError.NodeNotFound(id);
        }

        bool isEmpty = data.Tree.ChildrenOf(id).Count == 0
            && data.Mappings.All(m => m.NodeId != id)
            && data.Rules.All(r => r.NodeId != id);
        if (!isEmpty)
        {
            return WbsHierarchyError.NodeNotEmpty();
        }

        dbContext.WbsNodes.Remove(data.Nodes[id]);
        WbsHierarchyError? error = await dbContext.SaveRevisionAsync(
            data,
            WbsHierarchyError.NodeNotEmpty,
            cancellationToken);
        return error ?? WbsHierarchyResult<bool>.Success(true);
    }

    private static int NextSortOrder(WbsTree tree, int? parentId)
    {
        IReadOnlyList<WbsNodeSnapshot> siblings = tree.ChildrenOf(parentId);
        return siblings.Count == 0 ? 1 : siblings.Max(sibling => sibling.SortOrder) + 1;
    }

    private async Task<WbsHierarchyResult<WbsNodeDto>> NodeResultAsync(
        int id,
        CancellationToken cancellationToken)
    {
        WbsNodeDto? node = await hierarchyHandler.GetNodeAsync(id, cancellationToken);
        return node is null
            ? WbsHierarchyError.NodeNotFound(id)
            : WbsHierarchyResult<WbsNodeDto>.Success(node);
    }

    private async Task<WbsHierarchyResult<WbsHierarchyDto>> HierarchyResultAsync(
        CancellationToken cancellationToken)
    {
        return WbsHierarchyResult<WbsHierarchyDto>.Success(
            await hierarchyHandler.GetAsync(cancellationToken));
    }
}
