using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.App.Features.Shared.ExcelImport;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.ImportMaterialDocuments;

public interface IMb51ExcelParser
{
    Mb51ParseResult Parse(Stream excelStream, Mb51ColumnMappingDto mapping);
}

public sealed class Mb51WorkbookParser : IMb51ExcelParser
{
    private static readonly Mb51Field[] KeyFields =
    [
        Mb51Field.MaterialDocument,
        Mb51Field.MaterialDocumentItem,
        Mb51Field.MaterialDocumentYear
    ];

    public Mb51ParseResult Parse(Stream excelStream, Mb51ColumnMappingDto mapping)
    {
        ArgumentNullException.ThrowIfNull(excelStream);
        ArgumentNullException.ThrowIfNull(mapping);

        ValidateMapping(mapping);

        OpenXmlWorksheetData worksheet =
            ExcelWorksheetHelper.ReadWorksheet(excelStream, mapping.SheetName);
        if (!worksheet.HasData)
        {
            return new Mb51ParseResult(worksheet.SheetName, 0, [], [], []);
        }

        int headerRow = Math.Max(1, mapping.HeaderRowNumber);
        int startRow = Math.Max(headerRow + 1, mapping.DataStartRowNumber);

        List<ParsedRow> rows = new();
        for (int rowNumber = startRow; rowNumber <= worksheet.LastRow; rowNumber++)
        {
            if (IsMappedRowBlank(worksheet, rowNumber, mapping.FieldColumnMap))
            {
                continue;
            }

            Mb51RowReader reader = new(worksheet, rowNumber, mapping.FieldColumnMap);
            Mb51Record record = reader.Read();
            bool hasKey = KeyFields.All(field => !reader.HasError(field));
            rows.Add(new ParsedRow(record, hasKey, reader.Errors.ToList()));
        }

        FlagDuplicateKeys(rows);

        return new Mb51ParseResult(
            worksheet.SheetName,
            rows.Count,
            GetIgnoredColumns(worksheet, mapping.FieldColumnMap),
            rows.Where(row => row.Errors.Count == 0).Select(row => row.Record).ToList(),
            rows.SelectMany(row => row.Errors).ToList());
    }

    private static void ValidateMapping(Mb51ColumnMappingDto mapping)
    {
        if (mapping.FieldColumnMap is null || mapping.FieldColumnMap.Count == 0)
        {
            throw new ArgumentException(
                "FieldColumnMap must specify column mappings for the target fields.");
        }

        foreach (Mb51FieldMetadata metadata in Mb51FieldCatalog.Required)
        {
            if (!mapping.FieldColumnMap.ContainsKey(metadata.Field))
            {
                throw new ArgumentException(
                    $"Missing column mapping for required field '{metadata.Key}'.");
            }
        }

        foreach (KeyValuePair<Mb51Field, int> pair in mapping.FieldColumnMap)
        {
            if (pair.Value <= 0)
            {
                throw new ArgumentException($"Invalid column mapping for field '{pair.Key}'.");
            }
        }

        IGrouping<int, KeyValuePair<Mb51Field, int>>? duplicate = mapping.FieldColumnMap
            .GroupBy(pair => pair.Value)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            string fields = string.Join(", ", duplicate.Select(pair => $"'{pair.Key}'"));
            string column = ExcelWorksheetHelper.GetColumnLetterFromNumber(duplicate.Key);
            throw new ArgumentException(
                $"Column {column} is mapped to more than one field: {fields}.");
        }
    }

    private static void FlagDuplicateKeys(List<ParsedRow> rows)
    {
        foreach (IGrouping<Mb51DocumentKey, ParsedRow> group in rows
                     .Where(row => row.HasKey)
                     .GroupBy(row => row.Record.Key)
                     .Where(group => group.Count() > 1))
        {
            List<int> rowNumbers = group.Select(row => row.Record.SourceRowNumber).ToList();
            foreach (ParsedRow row in group)
            {
                List<int> others = rowNumbers
                    .Where(number => number != row.Record.SourceRowNumber)
                    .ToList();
                row.Errors.Add(new Mb51RowErrorDto(
                    row.Record.SourceRowNumber,
                    nameof(Mb51Field.MaterialDocument),
                    group.Key.ToString(),
                    Mb51RowErrorCode.DuplicateKey,
                    $"Material document key {group.Key} repeats in rows "
                        + $"{string.Join(", ", others)}.")
                {
                    RelatedRowNumbers = others
                });
            }
        }
    }

    private static List<int> GetIgnoredColumns(
        OpenXmlWorksheetData worksheet,
        IReadOnlyDictionary<Mb51Field, int> fieldColumnMap)
    {
        HashSet<int> mappedColumns = fieldColumnMap.Values.ToHashSet();
        return Enumerable
            .Range(
                worksheet.FirstColumn,
                Math.Max(0, worksheet.LastColumn - worksheet.FirstColumn + 1))
            .Where(column => !mappedColumns.Contains(column))
            .ToList();
    }

    private static bool IsMappedRowBlank(
        OpenXmlWorksheetData worksheet,
        int rowNumber,
        IReadOnlyDictionary<Mb51Field, int> fieldColumnMap)
    {
        return fieldColumnMap.Values.All(
            column => string.IsNullOrWhiteSpace(worksheet.GetCellString(rowNumber, column)));
    }

    private sealed record ParsedRow(Mb51Record Record, bool HasKey, List<Mb51RowErrorDto> Errors);
}
