using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.GetHierarchy;

public sealed class GetHierarchyHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    WbsHierarchyReadModel readModel)
{
    public async Task<WbsHierarchyDto> GetAsync(CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        return readModel.ToHierarchy(data);
    }

    public async Task<WbsNodeDto?> GetNodeAsync(int id, CancellationToken cancellationToken =
        default)
    {
        WbsHierarchyDto hierarchy = await GetAsync(cancellationToken);
        return hierarchy.Nodes.SingleOrDefault(node => node.Id == id);
    }
}
