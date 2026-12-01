using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.App.Features.Shared.ExcelImport;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.InspectMaterialDocuments;

public sealed record Mb51InspectionDto(
    string FileName,
    IReadOnlyList<string> SheetNames,
    string ActiveSheetName,
    int HeaderRowNumber,
    int DataStartRowNumber,
    int TotalPopulatedRows,
    IReadOnlyList<DetectedExcelColumnDto> Columns,
    IReadOnlyDictionary<Mb51Field, int> SuggestedMapping,
    IReadOnlyList<ExcelPreviewRowDto> PreviewRows,
    int DataRowCount);

public interface IMb51ExcelInspector
{
    Mb51InspectionDto Inspect(
        Stream excelStream,
        string fileName,
        string? sheetName = null,
        int headerRowNumber = 1,
        int? dataStartRowNumber = null);
}

public sealed class InspectMaterialDocumentsHandler : IMb51ExcelInspector
{
    public Mb51InspectionDto Inspect(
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

        return new Mb51InspectionDto(
            fileName,
            inspection.SheetNames,
            inspection.ActiveSheetName,
            inspection.HeaderRowNumber,
            inspection.DataStartRowNumber,
            inspection.TotalPopulatedRows,
            inspection.Columns,
            Mb51HeaderMatcher.SuggestMapping(
                inspection.Columns
                    .Select(column => (column.ColumnIndex, column.HeaderText))
                    .ToList()),
            inspection.PreviewRows,
            inspection.DataRowCount);
    }
}
