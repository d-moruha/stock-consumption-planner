using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.GetFulfillmentMovementTypes;

public sealed class GetFulfillmentMovementTypesHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory)
{
    public async Task<FulfillmentMovementTypesDto> GetAsync(
        CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await FulfillmentMovementTypeQueries.LoadAsync(dbContext, cancellationToken);
    }
}
