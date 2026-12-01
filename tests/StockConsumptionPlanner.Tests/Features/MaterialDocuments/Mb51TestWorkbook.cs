using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using StockConsumptionPlanner.App.Features.MaterialDocuments.ImportMaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.App.Features.Shared.ExcelImport;

namespace StockConsumptionPlanner.Tests.Features.MaterialDocuments;

internal static class Mb51TestWorkbook
{
    public const string SheetName = "MB51";

    public static IReadOnlyList<string> UkrainianHeaders { get; } =
        Mb51FieldCatalog.All.Select(metadata => metadata.UkrainianHeader).ToList();

    public static Dictionary<Mb51Field, object?> Row(
        string document = "4900000001",
        object? item = null,
        object? quantity = null,
        string material = "1000123")
    {
        return new Dictionary<Mb51Field, object?>
        {
            [Mb51Field.EntryDate] = "03.11.2026",
            [Mb51Field.EntryTime] = "08:15:30",
            [Mb51Field.PostingDate] = "03.11.2026",
            [Mb51Field.DocumentDate] = "02.11.2026",
            [Mb51Field.MaterialDocument] = document,
            [Mb51Field.MaterialDocumentItem] = item ?? "1",
            [Mb51Field.MaterialDocumentYear] = 2026,
            [Mb51Field.WbsElement] = "UA-0001-02",
            [Mb51Field.Material] = material,
            [Mb51Field.MaterialDescription] = "Труба сталева ДУ-50",
            [Mb51Field.StorageLocation] = "1000",
            [Mb51Field.MovementType] = "261",
            [Mb51Field.MovementTypeText] = "Витрата на замовлення",
            [Mb51Field.Quantity] = quantity ?? "5,000-",
            [Mb51Field.BaseUnitOfMeasure] = "ШТ",
            [Mb51Field.AmountInLocalCurrency] = "1 234,56-",
            [Mb51Field.Currency] = "UAH"
        };
    }

    public static MemoryStream Create(params Dictionary<Mb51Field, object?>[] rows)
    {
        return Create(
            UkrainianHeaders,
            rows.Select(row => Mb51FieldCatalog.All
                .Select(metadata => row.GetValueOrDefault(metadata.Field))
                .ToList()));
    }

    public static MemoryStream Create(
        IReadOnlyList<string> headers,
        IEnumerable<IReadOnlyList<object?>> rows,
        string sheetName = SheetName)
    {
        MemoryStream stream = new();
        using (SpreadsheetDocument document = SpreadsheetDocument.Create(
            stream,
            SpreadsheetDocumentType.Workbook))
        {
            WorkbookPart workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();
            Sheets sheets = workbookPart.Workbook.AppendChild(new Sheets());
            WorksheetPart worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            SheetData sheetData = new();
            worksheetPart.Worksheet = new Worksheet(sheetData);
            sheets.Append(new Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1U,
                Name = sheetName
            });

            sheetData.Append(CreateRow(1, headers.Cast<object?>().ToList()));
            int rowNumber = 2;
            foreach (IReadOnlyList<object?> values in rows)
            {
                sheetData.Append(CreateRow(rowNumber, values));
                rowNumber++;
            }

            workbookPart.Workbook.Save();
        }

        stream.Position = 0;
        return stream;
    }

    public static Mb51ColumnMappingDto FullMapping(string sheetName = SheetName)
    {
        return new Mb51ColumnMappingDto
        {
            SheetName = sheetName,
            FieldColumnMap = Mb51FieldCatalog.All.ToDictionary(
                metadata => metadata.Field,
                metadata => (int)metadata.Field + 1)
        };
    }

    public static Mb51ColumnMappingDto RequiredMapping(string sheetName = SheetName)
    {
        return new Mb51ColumnMappingDto
        {
            SheetName = sheetName,
            FieldColumnMap = Mb51FieldCatalog.Required.ToDictionary(
                metadata => metadata.Field,
                metadata => (int)metadata.Field + 1)
        };
    }

    private static Row CreateRow(int rowNumber, IReadOnlyList<object?> values)
    {
        Row row = new() { RowIndex = (uint)rowNumber };
        for (int index = 0; index < values.Count; index++)
        {
            object? value = values[index];
            if (value is null)
            {
                continue;
            }

            string reference = ExcelWorksheetHelper.GetColumnLetterFromNumber(index + 1)
                + rowNumber.ToString(CultureInfo.InvariantCulture);
            if (value is string text)
            {
                row.Append(new Cell
                {
                    CellReference = reference,
                    DataType = CellValues.InlineString,
                    InlineString = new InlineString(new Text(text))
                });
            }
            else
            {
                row.Append(new Cell
                {
                    CellReference = reference,
                    DataType = CellValues.Number,
                    CellValue = new CellValue(
                        Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty)
                });
            }
        }

        return row;
    }
}
