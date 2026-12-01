using System.Globalization;
using StockConsumptionPlanner.App.Features.MaterialDocuments.ImportMaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.App.Features.Shared.ExcelImport;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.InspectMaterialDocuments;

public sealed record Mb51PreviewIssue(
    int RowNumber,
    DetectedExcelColumnDto Column,
    Mb51Field Field,
    string Value);

public static class Mb51PreviewValidator
{
    public static IReadOnlyList<Mb51PreviewIssue> Validate(
        Mb51InspectionDto inspection,
        IReadOnlyDictionary<Mb51Field, int> mapping)
    {
        ArgumentNullException.ThrowIfNull(inspection);
        ArgumentNullException.ThrowIfNull(mapping);

        List<Mb51PreviewIssue> issues = new();
        foreach (ExcelPreviewRowDto row in inspection.PreviewRows)
        {
            int cellCount = Math.Min(inspection.Columns.Count, row.Cells.Count);
            for (int index = 0; index < cellCount; index++)
            {
                DetectedExcelColumnDto column = inspection.Columns[index];
                foreach (KeyValuePair<Mb51Field, int> pair in mapping)
                {
                    if (pair.Value == column.ColumnIndex && !IsValid(pair.Key, row.Cells[index]))
                    {
                        issues.Add(new Mb51PreviewIssue(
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

    public static bool IsValid(Mb51Field field, string? value)
    {
        string trimmed = Mb51RowReader.NormalizeText(value);
        if (trimmed.Length == 0)
        {
            return true;
        }

        Mb51FieldMetadata metadata = Mb51FieldCatalog.GetMetadata(field);
        return metadata.DataType switch
        {
            Mb51FieldType.Date => ExcelCellParsers.IsSapInitialDate(trimmed)
                || ExcelCellParsers.TryParseDateText(trimmed, out _)
                || IsNumber(trimmed, out _),
            Mb51FieldType.Time => ExcelCellParsers.TryParseTimeText(trimmed, out _)
                || IsNumber(trimmed, out _),
            Mb51FieldType.Year => trimmed.Length == 4 && trimmed.All(char.IsAsciiDigit),
            Mb51FieldType.Decimal => IsDecimal(trimmed, metadata.Scale ?? 0),
            _ => metadata.MaxLength is not int maxLength || trimmed.Length <= maxLength
        };
    }

    private static bool IsDecimal(string value, int scale)
    {
        if (!ExcelCellParsers.TryParseSapDecimal(value, out decimal number))
        {
            if (!IsNumber(value, out double parsed))
            {
                return false;
            }

            number = Convert.ToDecimal(parsed, CultureInfo.InvariantCulture);
        }

        return Mb51RowReader.HasAtMostDecimals(number, scale);
    }

    private static bool IsNumber(string value, out double number)
    {
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
            && Math.Abs(number) < 1e15;
    }
}
