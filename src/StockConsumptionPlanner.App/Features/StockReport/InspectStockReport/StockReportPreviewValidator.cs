using System.Globalization;
using System.Text.RegularExpressions;
using StockConsumptionPlanner.App.Features.Shared.ExcelImport;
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
            StockReportField.WbsElement =>
                trimmed.Length <= WbsElementMaxLength && WbsElementPattern().IsMatch(trimmed),
            StockReportField.MaterialDocumentYear => YearPattern().IsMatch(trimmed),
            StockReportField.BatchNumber => BatchPattern().IsMatch(trimmed),
            StockReportField.LocalCurrency => trimmed == Currency,
            StockReportField.TotalStockQuantity => HasAtMostDecimals(trimmed, 3),
            StockReportField.TotalStockValue => HasAtMostDecimals(trimmed, 2),
            _ => true
        };
    }

    private static bool HasAtMostDecimals(string value, int maxDecimals)
    {
        string normalized = value.Replace(',', '.');
        if (!NumberPattern().IsMatch(normalized)
            || !double.TryParse(
                normalized,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double number)
            || Math.Abs(number) >= MaxCheckedMagnitude)
        {
            return false;
        }

        decimal rounded = (decimal)number;
        return decimal.Round(rounded, maxDecimals) == rounded;
    }

    private const int WbsElementMaxLength = 24;

    [GeneratedRegex(@"^[A-Z]{3}-[A-Z0-9]+-[0-9]{2}-[A-Z0-9]+(\.[0-9]{2}){1,2}$")]
    private static partial Regex WbsElementPattern();

    [GeneratedRegex("^[0-9]{4}$")]
    private static partial Regex YearPattern();

    [GeneratedRegex("^[0-9]{2}(0[1-9]|1[0-2])(0[1-9]|[12][0-9]|3[01])/[0-9]{3}$")]
    private static partial Regex BatchPattern();

    [GeneratedRegex(@"^-?[0-9]+(\.[0-9]+)?([eE][-+]?[0-9]+)?$")]
    private static partial Regex NumberPattern();

    private const string Currency = "UAH";

    private const double MaxCheckedMagnitude = 1e15;
}
