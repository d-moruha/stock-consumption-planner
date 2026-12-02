using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.GetFulfillmentConfiguration;

public sealed class GetFulfillmentConfigurationHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory)
{
    public async Task<FulfillmentConfigurationDto> GetAsync(
        CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.LoadFulfillmentConfigurationAsync(cancellationToken);
    }
}
