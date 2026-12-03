using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.CreatePlan;

public sealed class CreatePlanHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    PlanEditPolicy editPolicy,
    ConsumptionPlanReadModel readModel)
{
    public async Task<ConsumptionPlanResult<ConsumptionPlanDto>> HandleAsync(
        CreateConsumptionPlanRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        StockEntityKey key = StockEntityKey.From(
            request.MaterialNumber,
            request.BatchNumber,
            request.WbsElement);
        if (!key.IsComplete)
        {
            return ConsumptionPlanError.Validation(
                "A material number is required to identify the stock.");
        }

        PlanTargetMonth target = new(request.TargetYear, request.TargetMonth);
        if (!target.IsValid)
        {
            return ConsumptionPlanError.InvalidTarget();
        }

        if (ConsumptionPlan.ValidatePlannedQuantity(request.PlannedQuantity) is { } quantityError)
        {
            return ConsumptionPlanError.Validation(quantityError);
        }

        if (!editPolicy.CanCreate(target))
        {
            return ConsumptionPlanError.TargetMonthInPast(target);
        }

        await using PlannerDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        ConsumptionPlanResult<StockEntity> stock =
            await dbContext.FindStockEntityAsync(key, cancellationToken);
        if (stock.Error is not null)
        {
            return stock.Error;
        }

        if (ActiveStockQueries.EnsureWithinStock(
                request.PlannedQuantity,
                stock.Value!.TotalQuantity) is { } stockError)
        {
            return stockError;
        }

        if (await dbContext.PlanExistsAsync(key, target, cancellationToken))
        {
            return ConsumptionPlanError.DuplicatePlan(key, target);
        }

        PlanFulfillmentRule fulfillmentRule = await dbContext.CreateFulfillmentRuleAsync(
            key,
            stock.Value!.MaterialDescription,
            cancellationToken);
        ConsumptionPlan plan = ConsumptionPlan.Create(
            key,
            target,
            request.PlannedQuantity,
            stock.Value.MaterialDescription,
            editPolicy.UtcNow,
            fulfillmentRule);

        dbContext.ConsumptionPlans.Add(plan);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            dbContext.ChangeTracker.Clear();
            if (await dbContext.PlanExistsAsync(key, target, cancellationToken))
            {
                return ConsumptionPlanError.DuplicatePlan(key, target);
            }

            throw;
        }

        IReadOnlyDictionary<int, PlanFulfillmentDto> fulfillment =
            await dbContext.EvaluateFulfillmentAsync([plan], editPolicy.Today, cancellationToken);
        return ConsumptionPlanResult<ConsumptionPlanDto>.Success(
            readModel.ToDto(plan, stock.Value.TotalQuantity, fulfillment));
    }
}
