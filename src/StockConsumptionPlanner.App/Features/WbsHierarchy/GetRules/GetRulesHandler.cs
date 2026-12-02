using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.GetRules;

public sealed class GetRulesHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    WbsHierarchyReadModel readModel)
{
    public async Task<WbsRulesDto> GetAsync(CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        WbsHierarchyData data = await dbContext.LoadHierarchyAsync(cancellationToken);
        IReadOnlyList<WbsStockSummary> stock =
            await dbContext.LoadActiveWbsStockAsync(cancellationToken);
        return readModel.ToRules(data, stock);
    }
}
