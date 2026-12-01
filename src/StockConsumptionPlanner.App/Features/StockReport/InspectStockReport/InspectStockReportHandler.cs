using StockConsumptionPlanner.App.Features.Shared.ExcelImport;
using StockConsumptionPlanner.App.Features.StockReport.Shared;

namespace StockConsumptionPlanner.App.Features.StockReport.InspectStockReport;

public interface IStockReportExcelInspector
{
    StockReportInspectionDto Inspect(
        Stream excelStream,
        string fileName,
        string? sheetName = null,
        int headerRowNumber = 1,
        int? dataStartRowNumber = null);
}

public sealed class InspectStockReportHandler : IStockReportExcelInspector
{
    public const int PreviewRowCount = WorksheetInspector.PreviewRowCount;

    public StockReportInspectionDto Inspect(
        Stream excelStream,
        string fileName,
        string? sheetName = null,
        int headerRowNumber = 1,
        int? dataStartRowNumber = null)
    {
        ArgumentNullException.ThrowIfNull(excelStream);

        WorksheetInspection inspection = WorksheetInspector.Inspect(
            excelStream,
            sheetName,
            headerRowNumber,
            dataStartRowNumber);

        return new StockReportInspectionDto(
            fileName,
            inspection.SheetNames,
            inspection.ActiveSheetName,
            inspection.HeaderRowNumber,
            inspection.DataStartRowNumber,
            inspection.TotalPopulatedRows,
            inspection.Columns,
            SuggestMapping(inspection.Columns),
            inspection.PreviewRows
                .Select(row => new StockReportPreviewRowDto(row.RowNumber, row.Cells))
                .ToList(),
            inspection.DataRowCount);
    }

    public static Dictionary<StockReportField, int> SuggestMapping(
        IReadOnlyList<DetectedExcelColumnDto> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);

        return StockReportHeaderMatcher.SuggestMapping(
            columns.Select(col => (col.ColumnIndex, col.HeaderText)).ToList());
    }
}
