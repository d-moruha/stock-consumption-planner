using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.GetPlans;

public sealed class GetPlansHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    PlanEditPolicy editPolicy,
    ConsumptionPlanReadModel readModel)
{
    public async Task<PagedResult<ConsumptionPlanDto>> ListAsync(
        GetPlansQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        (int page, int pageSize) = PagedResult<ConsumptionPlanDto>.Normalize(query.Page, query.PageSize);

        await using PlannerDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        IQueryable<ConsumptionPlan> plans = dbContext.ConsumptionPlans.AsNoTracking();

        if (query.TargetYear is int year)
        {
            plans = plans.Where(p => p.TargetYear == year);
        }

        if (query.TargetMonth is int month)
        {
            plans = plans.Where(p => p.TargetMonth == month);
        }

        plans = query.Status switch
        {
            PlanLinkFilter.Linked => plans.Where(p => p.OrphanedAtUtc == null),
            PlanLinkFilter.Orphaned => plans.Where(p => p.OrphanedAtUtc != null),
            _ => plans
        };

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            string search = query.Search.Trim();
            plans = plans.Where(p =>
                p.MaterialNumber.Contains(search) ||
                p.MaterialDescription.Contains(search) ||
                p.BatchNumber.Contains(search) ||
                p.WbsElement.Contains(search));
        }

        int totalCount = await plans.CountAsync(cancellationToken);

        List<ConsumptionPlan> rows = await plans
            .OrderBy(p => p.TargetYear)
            .ThenBy(p => p.TargetMonth)
            .ThenBy(p => p.MaterialNumber)
            .ThenBy(p => p.BatchNumber)
            .ThenBy(p => p.WbsElement)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        Dictionary<StockEntityKey, decimal?> quantities =
            await StockQuantitiesAsync(dbContext, cancellationToken);
        IReadOnlyDictionary<int, PlanFulfillmentDto> fulfillment = await dbContext
            .EvaluateFulfillmentAsync(rows, editPolicy.Today, cancellationToken);
        return new PagedResult<ConsumptionPlanDto>(
            rows.Select(plan => readModel.ToDto(
                plan,
                quantities.GetValueOrDefault(plan.Key),
                fulfillment)).ToList(),
            totalCount,
            page,
            pageSize);
    }

    public async Task<ConsumptionPlanDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        await using PlannerDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        ConsumptionPlan? plan = await dbContext.ConsumptionPlans
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (plan is null)
        {
            return null;
        }

        Dictionary<StockEntityKey, decimal?> quantities =
            await StockQuantitiesAsync(dbContext, cancellationToken);
        IReadOnlyDictionary<int, PlanFulfillmentDto> fulfillment =
            await dbContext.EvaluateFulfillmentAsync([plan], editPolicy.Today, cancellationToken);
        return readModel.ToDto(plan, quantities.GetValueOrDefault(plan.Key), fulfillment);
    }

    private static async Task<Dictionary<StockEntityKey, decimal?>> StockQuantitiesAsync(
        PlannerDbContext dbContext,
        CancellationToken cancellationToken)
    {
        return (await dbContext.LoadStockEntitiesAsync(cancellationToken))
            .ToDictionary(entity => entity.Key, entity => entity.TotalQuantity);
    }
}
