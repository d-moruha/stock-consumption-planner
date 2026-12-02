using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.GetPlanningSheet;

/// <summary>
/// Active stock grouped by material, batch, and WBS, each group with its plans.
/// </summary>
public sealed class GetPlanningSheetHandler(
    IDbContextFactory<PlannerDbContext> dbContextFactory,
    PlanEditPolicy editPolicy,
    ConsumptionPlanReadModel readModel)
{
    public async Task<ConsumptionPlanResult<PlanningSheetDto>> HandleAsync(
        PlanningSheetQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        PlanTargetMonth target = new(query.TargetYear, query.TargetMonth);
        if (!target.IsValid)
        {
            return ConsumptionPlanError.Validation(
                $"Target month must be a month 1–12 of a year {PlanTargetMonth.MinYear}–{PlanTargetMonth.MaxYear}.");
        }

        if (!Enum.IsDefined(query.Sort))
        {
            return ConsumptionPlanError.Validation($"Unknown sort '{query.Sort}'.");
        }

        (int page, int pageSize) = PagedResult<PlanningSheetRowDto>.Normalize(query.Page, query.PageSize);
        await using PlannerDbContext dbContext =
            await dbContextFactory.CreateDbContextAsync(cancellationToken);

        List<StockEntity> entities = Filter(
                await dbContext.LoadStockEntitiesAsync(cancellationToken),
                query.Search)
            .ToList();
        int totalCount = entities.Count;
        List<StockEntity> pageEntities = Order(entities, query.Sort)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        List<string> materials = pageEntities.Select(entity => entity.Key.MaterialNumber).ToList();
        List<ConsumptionPlan> plans = await dbContext.ConsumptionPlans
            .AsNoTracking()
            .Where(plan => materials.Contains(plan.MaterialNumber))
            .ToListAsync(cancellationToken);
        DateOnly today = editPolicy.Today;
        IReadOnlyDictionary<int, PlanFulfillmentDto> fulfillment =
            await dbContext.EvaluateFulfillmentAsync(plans, today, cancellationToken);
        ILookup<StockEntityKey, ConsumptionPlan> plansByKey =
            plans.ToLookup(plan => plan.Key);

        List<PlanningSheetRowDto> items = pageEntities
            .Select(entity => ToRow(entity, plansByKey[entity.Key], target, today, fulfillment))
            .ToList();
        return ConsumptionPlanResult<PlanningSheetDto>.Success(new PlanningSheetDto(
            target.Year,
            target.Month,
            editPolicy.CanCreate(target),
            editPolicy.GetMonthStartUtc(target),
            editPolicy.GetLockBeforeMonthUtc(target),
            new PagedResult<PlanningSheetRowDto>(items, totalCount, page, pageSize)));
    }

    private static IEnumerable<StockEntity> Filter(IEnumerable<StockEntity> entities, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return entities;
        }

        string term = search.Trim();
        return entities.Where(entity =>
            entity.Key.MaterialNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            entity.MaterialDescription.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            entity.Key.BatchNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            entity.Key.WbsElement.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            entity.Members.Any(member =>
                member.MaterialDocumentNumber.Contains(term, StringComparison.OrdinalIgnoreCase)));
    }

    private static IEnumerable<StockEntity> Order(
        IEnumerable<StockEntity> entities,
        PlanningSheetSort sort)
    {
        return sort switch
        {
            PlanningSheetSort.StockAgeAscending => entities
                .OrderBy(entity => entity.OldestStockCreationDate is null)
                .ThenByDescending(entity => entity.OldestStockCreationDate)
                .ThenBy(entity => entity.Members[0].SourceRowNumber),
            PlanningSheetSort.StockAgeDescending => entities
                .OrderBy(entity => entity.OldestStockCreationDate is null)
                .ThenBy(entity => entity.OldestStockCreationDate)
                .ThenBy(entity => entity.Members[0].SourceRowNumber),
            PlanningSheetSort.StockValueAscending => entities
                .OrderBy(entity => entity.TotalValue is null)
                .ThenBy(entity => entity.TotalValue)
                .ThenBy(entity => entity.Members[0].SourceRowNumber),
            PlanningSheetSort.StockValueDescending => entities
                .OrderBy(entity => entity.TotalValue is null)
                .ThenByDescending(entity => entity.TotalValue)
                .ThenBy(entity => entity.Members[0].SourceRowNumber),
            _ => entities
                .OrderBy(entity => entity.Members.Min(member => member.SourceRowNumber))
        };
    }

    private PlanningSheetRowDto ToRow(
        StockEntity entity,
        IEnumerable<ConsumptionPlan> plans,
        PlanTargetMonth target,
        DateOnly today,
        IReadOnlyDictionary<int, PlanFulfillmentDto> fulfillment)
    {
        List<ConsumptionPlanDto> chronological = plans
            .OrderBy(plan => plan.TargetYear)
            .ThenBy(plan => plan.TargetMonth)
            .Select(plan => readModel.ToDto(plan, entity.TotalQuantity, fulfillment))
            .ToList();
        decimal plannedQuantity = chronological.Sum(plan => plan.PlannedQuantity);
        return new PlanningSheetRowDto(
            entity.Key.MaterialNumber,
            entity.MaterialDescription,
            entity.Key.BatchNumber,
            entity.Key.WbsElement,
            entity.TotalQuantity,
            entity.TotalQuantity - plannedQuantity,
            entity.TotalValue,
            chronological.FirstOrDefault(plan =>
                plan.TargetYear == target.Year && plan.TargetMonth == target.Month),
            chronological,
            entity.Members,
            entity.EarliestGoodsReceiptDate,
            entity.OldestStockCreationDate,
            entity.OldestStockCreationDate is { } created
                ? today.DayNumber - created.DayNumber
                : null);
    }
}
