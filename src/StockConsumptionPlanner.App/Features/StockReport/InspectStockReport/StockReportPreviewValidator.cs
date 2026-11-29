using System.Text.RegularExpressions;
using StockConsumptionPlanner.App.Features.StockReport.Shared;

namespace StockConsumptionPlanner.App.Features.StockReport.InspectStockReport;

public sealed record StockReportPreviewIssue(
    int RowNumber,
    DetectedExcelColumnDto Column,
    StockReportField Field,
    string Value);

public static partial class StockReportPreviewValidator
{
    public static IReadOnlyList<StockReportPreviewIssue> Validate(
        StockReportInspectionDto inspection,
        IReadOnlyDictionary<StockReportField, int> mapping)
    {
        ArgumentNullException.ThrowIfNull(inspection);
        ArgumentNullException.ThrowIfNull(mapping);

        List<StockReportPreviewIssue> issues = new();
        foreach (StockReportPreviewRowDto row in inspection.PreviewRows)
        {
            int cellCount = Math.Min(inspection.Columns.Count, row.Cells.Count);
            for (int index = 0; index < cellCount; index++)
            {
                DetectedExcelColumnDto column = inspection.Columns[index];
                foreach (KeyValuePair<StockReportField, int> pair in mapping)
                {
                    if (pair.Value == column.ColumnIndex && !IsValid(pair.Key, row.Cells[index]))
                    {
                        issues.Add(new StockReportPreviewIssue(
                            row.RowNumber,
                            column,
                            pair.Key,
                            row.Cells[index].Trim()));
                    }
                }
            }
        }

        return issues;
    }

    public static bool IsValid(StockReportField field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        string trimmed = value.Trim();
        return field switch
        {
            StockReportField.WbsElement => WbsElementPattern().IsMatch(trimmed),
            StockReportField.MaterialDocumentYear => YearPattern().IsMatch(trimmed),
            _ => true
        };
    }

    [GeneratedRegex(@"^[A-Z]{3}-[A-Z0-9]+-[0-9]{2}-[A-Z0-9]+\.[0-9]{2}(\.[0-9]{2})?$")]
    private static partial Regex WbsElementPattern();

    [GeneratedRegex("^[0-9]{4}$")]
    private static partial Regex YearPattern();
}
