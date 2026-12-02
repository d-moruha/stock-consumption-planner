using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.GetWbsPaths;

/// <summary>One row per assigned WBS element: the dimension table tools join on.</summary>
public sealed class GetWbsPathsHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    WbsHierarchyReadModel readModel)
{
    public async Task<IReadOnlyList<WbsPathDto>> GetAsync(CancellationToken cancellationToken =
        default)
    {
        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        IReadOnlyList<WbsStockSummary> stock =
            await dbContext.LoadActiveWbsStockAsync(cancellationToken);

        return readModel.ToElements(data, stock)
            .Select(WbsHierarchyReadModel.ToPath)
            .OfType<WbsPathDto>()
            .OrderBy(path => path.WbsElement, StringComparer.Ordinal)
            .ToList();
    }
}
