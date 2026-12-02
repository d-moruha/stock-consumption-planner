using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;

public static class ConsumptionPlanQueries
{
    public static Task<bool> PlanExistsAsync(
        this PlannerDbContext dbContext,
        StockEntityKey key,
        PlanTargetMonth target,
        CancellationToken cancellationToken)
    {
        return dbContext.ConsumptionPlans.AsNoTracking().AnyAsync(
            p => p.MaterialNumber == key.MaterialNumber &&
                 p.BatchNumber == key.BatchNumber &&
                 p.WbsElement == key.WbsElement &&
                 p.TargetYear == target.Year &&
                 p.TargetMonth == target.Month,
            cancellationToken);
    }
}
