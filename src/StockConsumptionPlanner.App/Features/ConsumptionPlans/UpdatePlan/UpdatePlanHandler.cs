using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.UpdatePlan;

public sealed class UpdatePlanHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    PlanEditPolicy editPolicy,
    ConsumptionPlanReadModel readModel)
{
    public async Task<ConsumptionPlanResult<ConsumptionPlanDto>> HandleAsync(
        int id,
        UpdateConsumptionPlanRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (ConsumptionPlan.ValidatePlannedQuantity(request.PlannedQuantity) is { } quantityError)
        {
            return ConsumptionPlanError.Validation(quantityError);
        }

        if (request.TargetYear.HasValue != request.TargetMonth.HasValue)
        {
            return ConsumptionPlanError.Validation("Target year and month must be given together.");
        }

        PlanTargetMonth? requestedTarget =
            request.TargetYear is int year && request.TargetMonth is int month
                ? new PlanTargetMonth(year, month)
                : null;
        if (requestedTarget is { IsValid: false })
        {
            return ConsumptionPlanError.InvalidTarget();
        }

        await using PlannerDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        ConsumptionPlan? plan = await dbContext.ConsumptionPlans.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (plan is null)
        {
            return ConsumptionPlanError.NotFound(id);
        }

        if (plan.Version != request.Version)
        {
            return ConsumptionPlanError.StaleVersion();
        }

        if (plan.IsOrphaned)
        {
            return new ConsumptionPlanError(
                ConsumptionPlanErrorCode.PlanOrphaned,
                $"Stock {plan.Key} is no longer in the current stock report, so the plan is read-only.");
        }

        if (!editPolicy.IsWithinEditPeriod(plan.CreatedAtUtc, plan.Target))
        {
            return new ConsumptionPlanError(
                ConsumptionPlanErrorCode.EditPeriodClosed,
                $"The edit period for this plan ended at {editPolicy.GetEditableUntilUtc(plan.CreatedAtUtc, plan.Target):u}.");
        }

        ConsumptionPlanResult<StockEntity> stock =
            await dbContext.FindStockEntityAsync(plan.Key, cancellationToken);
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

        PlanTargetMonth target = requestedTarget ?? plan.Target;
        if (target != plan.Target)
        {
            if (!editPolicy.CanCreate(target))
            {
                return ConsumptionPlanError.TargetMonthInPast(target);
            }

            if (await dbContext.PlanExistsAsync(plan.Key, target, cancellationToken))
            {
                return ConsumptionPlanError.DuplicatePlan(plan.Key, target);
            }

            plan.MoveTo(target);
        }

        plan.UpdateQuantity(
            request.PlannedQuantity,
            stock.Value!.Key.MaterialNumber,
            stock.Value.MaterialDescription,
            editPolicy.UtcNow);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ConsumptionPlanError.StaleVersion();
        }
        catch (DbUpdateException)
        {
            dbContext.ChangeTracker.Clear();
            if (await dbContext.PlanExistsAsync(plan.Key, target, cancellationToken))
            {
                return ConsumptionPlanError.DuplicatePlan(plan.Key, target);
            }

            throw;
        }

        IReadOnlyDictionary<int, PlanFulfillmentDto> fulfillment =
            await dbContext.EvaluateFulfillmentAsync([plan], editPolicy.Today, cancellationToken);
        return ConsumptionPlanResult<ConsumptionPlanDto>.Success(
            readModel.ToDto(plan, stock.Value.TotalQuantity, fulfillment));
    }
}
