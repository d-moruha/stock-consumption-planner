using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;

namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.GetPlanningSheet;

public enum PlanningSheetSort
{
    SourceRow,
    StockAgeAscending,
    StockAgeDescending,
    StockValueAscending,
    StockValueDescending
}

public sealed record PlanningSheetQuery(
    int TargetYear,
    int TargetMonth,
    string? Search = null,
    int? Page = null,
    int? PageSize = null,
    PlanningSheetSort Sort = PlanningSheetSort.StockValueDescending);

public sealed record PlanningSheetRowDto(
    string MaterialNumber,
    string MaterialDescription,
    string BatchNumber,
    string WbsElement,
    decimal? CurrentStockQuantity,
    decimal? UnplannedQuantity,
    decimal? TotalStockValue,
    ConsumptionPlanDto? Plan,
    IReadOnlyList<ConsumptionPlanDto> Plans,
    IReadOnlyList<StockEntityMember> Members,
    DateOnly? GoodsReceiptDate,
    DateOnly? StockCreationDate,
    int? StockAgeDays)
{
    public int SourceRowNumber => Members.Min(member => member.SourceRowNumber);

    public string MaterialDocumentNumber => Members
        .OrderBy(member => member.SourceRowNumber)
        .First()
        .MaterialDocumentNumber;

    public string MaterialDocumentItem => Members
        .OrderBy(member => member.SourceRowNumber)
        .First()
        .MaterialDocumentItem;

    public int MaterialDocumentYear => Members
        .OrderBy(member => member.SourceRowNumber)
        .First()
        .MaterialDocumentYear;
}

public sealed record PlanningSheetDto(
    int TargetYear,
    int TargetMonth,
    bool CanCreate,
    DateTimeOffset MonthStartUtc,
    DateTimeOffset LockBeforeMonthUtc,
    PagedResult<PlanningSheetRowDto> Rows);
