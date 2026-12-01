namespace StockConsumptionPlanner.App.Features.Shared.ExcelImport;

public sealed record WorksheetInspection(
    IReadOnlyList<string> SheetNames,
    string ActiveSheetName,
    int HeaderRowNumber,
    int DataStartRowNumber,
    int TotalPopulatedRows,
    IReadOnlyList<DetectedExcelColumnDto> Columns,
    IReadOnlyList<ExcelPreviewRowDto> PreviewRows,
    int DataRowCount);

public static class WorksheetInspector
{
    public const int PreviewRowCount = 20;

    private const int SampleCount = 3;

    public static WorksheetInspection Inspect(
        Stream excelStream,
        string? sheetName,
        int headerRowNumber,
        int? dataStartRowNumber)
    {
        ArgumentNullException.ThrowIfNull(excelStream);

        int headerRow = Math.Max(1, headerRowNumber);
        int dataStartRow = Math.Max(headerRow + 1, dataStartRowNumber ?? (headerRow + 1));

        OpenXmlWorksheetData worksheet = ExcelWorksheetHelper.ReadWorksheet(excelStream, sheetName);
        if (!worksheet.HasData)
        {
            return new WorksheetInspection(
                worksheet.AllSheetNames,
                worksheet.SheetName,
                headerRow,
                dataStartRow,
                0,
                [],
                [],
                0);
        }

        List<DetectedExcelColumnDto> columns = DetectColumns(worksheet, headerRow, dataStartRow);
        List<ExcelPreviewRowDto> previewRows = new();
        int dataRowCount = 0;
        for (int rowIndex = dataStartRow; rowIndex <= worksheet.LastRow; rowIndex++)
        {
            List<string> cells = columns
                .Select(column => worksheet.GetCellString(rowIndex, column.ColumnIndex))
                .ToList();
            if (cells.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            dataRowCount++;
            if (previewRows.Count < PreviewRowCount)
            {
                previewRows.Add(new ExcelPreviewRowDto(rowIndex, cells));
            }
        }

        return new WorksheetInspection(
            worksheet.AllSheetNames,
            worksheet.SheetName,
            headerRow,
            dataStartRow,
            worksheet.LastRow,
            columns,
            previewRows,
            dataRowCount);
    }

    private static List<DetectedExcelColumnDto> DetectColumns(
        OpenXmlWorksheetData worksheet,
        int headerRow,
        int dataStartRow)
    {
        List<DetectedExcelColumnDto> columns = new();
        for (int colIndex = worksheet.FirstColumn; colIndex <= worksheet.LastColumn; colIndex++)
        {
            string headerText = worksheet.GetCellString(headerRow, colIndex);
            string colLetter = ExcelWorksheetHelper.GetColumnLetterFromNumber(colIndex);

            List<string> samples = new();
            for (int rowIndex = dataStartRow;
                 rowIndex <= worksheet.LastRow && samples.Count < SampleCount;
                 rowIndex++)
            {
                string sampleValue = worksheet.GetCellString(rowIndex, colIndex);
                if (!string.IsNullOrWhiteSpace(sampleValue))
                {
                    samples.Add(sampleValue);
                }
            }

            if (!string.IsNullOrWhiteSpace(headerText) || samples.Count > 0)
            {
                columns.Add(new DetectedExcelColumnDto(
                    colIndex,
                    colLetter,
                    string.IsNullOrWhiteSpace(headerText) ? $"Column {colLetter}" : headerText,
                    samples));
            }
        }

        return columns;
    }
}
