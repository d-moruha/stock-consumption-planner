using Microsoft.EntityFrameworkCore;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.App.Persistence;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;

public sealed record StockEntityMember(
    int SourceRowNumber,
    int MaterialDocumentYear,
    string MaterialDocumentNumber,
    string MaterialDocumentItem,
    string? StorageLocation,
    decimal? Quantity,
    decimal? Value,
    DateOnly? GoodsReceiptDate,
    DateOnly? StockCreationDate);

public sealed record StockEntity(
    StockEntityKey Key,
    string MaterialDescription,
    decimal? TotalQuantity,
    decimal? TotalValue,
    IReadOnlyList<StockEntityMember> Members)
{
    public DateOnly? OldestStockCreationDate => Members
        .Select(member => member.StockCreationDate)
        .Where(date => date is not null)
        .Min();

    public DateOnly? EarliestGoodsReceiptDate => Members
        .Select(member => member.GoodsReceiptDate)
        .Where(date => date is not null)
        .Min();
}

public static class StockEntityQueries
{
    public static async Task<IReadOnlyList<StockEntity>> LoadStockEntitiesAsync(
        this PlannerDbContext dbContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        List<StockReportItemEntity> rows = await dbContext.ActiveStockRows()
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return Group(rows);
    }

    public static async Task<ConsumptionPlanResult<StockEntity>> FindStockEntityAsync(
        this PlannerDbContext dbContext,
        StockEntityKey key,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        if (!key.IsComplete)
        {
            return ConsumptionPlanError.Validation("A material number is required.");
        }

        List<StockReportItemEntity> rows = await dbContext.ActiveStockRows()
            .AsNoTracking()
            .Where(item => item.MaterialNumber == key.MaterialNumber)
            .ToListAsync(cancellationToken);
        StockEntity? entity = Group(rows).SingleOrDefault(stock => stock.Key == key);
        return entity is null
            ? new ConsumptionPlanError(
                ConsumptionPlanErrorCode.StockNotActive,
                $"Stock {key} is not in the current stock report.")
            : ConsumptionPlanResult<StockEntity>.Success(entity);
    }

    public static IReadOnlyList<StockEntity> Group(IEnumerable<StockReportItemEntity> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        return rows
            .GroupBy(item => StockEntityKey.From(
                item.MaterialNumber,
                item.BatchNumber,
                item.WbsElement))
            .Select(group =>
            {
                List<StockEntityMember> members = group
                    .OrderBy(item => item.SourceRowNumber)
                    .ThenBy(item => item.Id)
                    .Select(item => new StockEntityMember(
                        item.SourceRowNumber,
                        item.MaterialDocumentYear,
                        item.MaterialDocumentNumber,
                        item.MaterialDocumentItem,
                        item.StorageLocation,
                        item.TotalStockQuantity,
                        item.TotalStockValue,
                        item.GoodsReceiptDate,
                        item.StockCreationDate))
                    .ToList();
                decimal? quantity = Sum(members.Select(member => member.Quantity));
                decimal? value = Sum(members.Select(member => member.Value));
                string description = group
                    .OrderByDescending(item => item.TotalStockQuantity ?? 0m)
                    .ThenBy(item => item.SourceRowNumber)
                    .Select(item => item.MaterialDescription)
                    .FirstOrDefault() ?? string.Empty;
                return new StockEntity(group.Key, description, quantity, value, members);
            })
            .ToList();
    }

    private static decimal? Sum(IEnumerable<decimal?> values)
    {
        List<decimal> present = values.OfType<decimal>().ToList();
        return present.Count == 0 ? null : present.Sum();
    }
}
