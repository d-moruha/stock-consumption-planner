using System.Globalization;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

namespace StockReportGenerator;

public static class Mb51WorkbookGenerator
{
    public const int ErrorRowCount = 3;

    private const int ItemsPerDocument = 3;

    private const long FirstDocumentNumber = 4_900_000_000L;

    private static readonly (string Code, string Description)[] Materials =
    [
        ("1000123", "Труба сталева ДУ-50"),
        ("1000456", "Фланець плоский ПН16"),
        ("1000789", "Болт М16х60"),
        ("1001011", "Кабель ВВГ 3х2,5"),
        ("1001213", "Фарба емаль біла"),
        ("1001415", "Підшипник 6205")
    ];

    private static readonly (string Type, string Text, bool IsIssue)[] Movements =
    [
        ("101", "Надходження товару", false),
        ("201", "Витрата на МВВ", true),
        ("261", "Витрата на замовлення", true),
        ("311", "Переміщення між складами", true)
    ];

    private static readonly string[] StorageLocations = ["1000", "1010", "2000", "3100"];

    private static readonly string[] BaseUnits = ["ШТ", "М", "КГ", "Л"];

    private static readonly string[] VendorNames =
    [
        "ТОВ «Металопрокат»",
        "ПрАТ «Кабельний завод»",
        "ТОВ «Промкомплект»"
    ];

    public static void Generate(Stream destination, Mb51GeneratorOptions options)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(options);
        options.EnsureValid();

        using MemoryStream raw = new();
        WriteWorkbook(raw, options);
        byte[] normalized = StockReportWorkbookGenerator.NormalizePackage(raw.ToArray());
        destination.Write(normalized, 0, normalized.Length);
        if (destination.CanSeek)
        {
            destination.Position = 0;
        }
    }

    public static void WriteFile(string outputPath, Mb51GeneratorOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        ArgumentNullException.ThrowIfNull(options);

        string fullPath = Path.GetFullPath(outputPath);
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using FileStream stream = File.Create(fullPath);
        Generate(stream, options);
    }

    public static string FormatSapNumber(decimal value, int decimals)
    {
        NumberFormatInfo format = new()
        {
            NumberDecimalSeparator = ",",
            NumberGroupSeparator = " ",
            NumberGroupSizes = [3]
        };
        string text = Math.Abs(value).ToString("N" + decimals, format);
        return value < 0 ? text + "-" : text;
    }

    private static void WriteWorkbook(Stream stream, Mb51GeneratorOptions options)
    {
        Random random = options.Seed is int seed ? new Random(seed) : new Random();

        using SpreadsheetDocument document = SpreadsheetDocument.Create(
            stream,
            SpreadsheetDocumentType.Workbook,
            true);
        DateTime timestamp = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        document.PackageProperties.Creator = "StockReportGenerator";
        document.PackageProperties.LastModifiedBy = "StockReportGenerator";
        document.PackageProperties.Created = timestamp;
        document.PackageProperties.Modified = timestamp;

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
            Name = options.SheetName
        });

        sheetData.Append(CreateHeaderRow(options));
        List<Dictionary<Mb51Field, CellText>> rows = new();
        for (int index = 0; index < options.RowCount; index++)
        {
            rows.Add(NextRowValues(index, random, options));
        }

        if (options.IncludeErrorRows)
        {
            rows.AddRange(CreateErrorRows(rows[0]));
        }

        for (int index = 0; index < rows.Count; index++)
        {
            sheetData.Append(CreateDataRow(index + 2, rows[index]));
        }

        worksheetPart.Worksheet.Save();
        workbookPart.Workbook.Save();
    }

    private static Row CreateHeaderRow(Mb51GeneratorOptions options)
    {
        Row row = new() { RowIndex = 1U };
        foreach (Mb51FieldMetadata metadata in Mb51FieldCatalog.All)
        {
            string header = options.HeaderLanguage == StockReportHeaderLanguage.Ukrainian
                ? metadata.UkrainianHeader
                : metadata.EnglishName;
            StockReportWorkbookGenerator.AppendTextCell(row, (int)metadata.Field + 1, 1, header);
        }

        return row;
    }

    private static Row CreateDataRow(int rowNumber, Dictionary<Mb51Field, CellText> values)
    {
        Row row = new() { RowIndex = (uint)rowNumber };
        foreach (Mb51FieldMetadata metadata in Mb51FieldCatalog.All)
        {
            if (!values.TryGetValue(metadata.Field, out CellText cell) || cell.Value.Length == 0)
            {
                continue;
            }

            int columnIndex = (int)metadata.Field + 1;
            if (cell.IsNumber)
            {
                StockReportWorkbookGenerator.AppendNumberCell(
                    row,
                    columnIndex,
                    rowNumber,
                    cell.Value);
            }
            else
            {
                StockReportWorkbookGenerator.AppendTextCell(
                    row,
                    columnIndex,
                    rowNumber,
                    cell.Value);
            }
        }

        return row;
    }

    private static Dictionary<Mb51Field, CellText> NextRowValues(
        int index,
        Random random,
        Mb51GeneratorOptions options)
    {
        (string material, string description) = Materials[random.Next(Materials.Length)];
        (string movementType, string movementText, bool isIssue) =
            Movements[random.Next(Movements.Length)];
        DateOnly postingDate = options.FirstPostingDate.AddDays(random.Next(28));
        DateOnly documentDate = postingDate.AddDays(-random.Next(3));
        TimeOnly entryTime = new TimeOnly(7, 0).Add(TimeSpan.FromSeconds(random.Next(11 * 3600)));
        decimal quantity = random.Next(1, 500_000) / 1000m;
        decimal amount = decimal.Round(quantity * random.Next(50, 5_000), 2);
        if (isIssue)
        {
            quantity = -quantity;
            amount = -amount;
        }

        bool projectStock = random.Next(3) == 0;
        string documentNumber = (FirstDocumentNumber + (index / ItemsPerDocument))
            .ToString(CultureInfo.InvariantCulture);
        string item = ((index % ItemsPerDocument) + 1).ToString("D4", CultureInfo.InvariantCulture);

        return new Dictionary<Mb51Field, CellText>
        {
            [Mb51Field.EntryDate] = DateCell(postingDate, options.DateStyle),
            [Mb51Field.EntryTime] = TimeCell(entryTime, options.DateStyle),
            [Mb51Field.PostingDate] = DateCell(postingDate, options.DateStyle),
            [Mb51Field.DocumentDate] = DateCell(documentDate, options.DateStyle),
            [Mb51Field.MaterialDocument] = Text(documentNumber),
            [Mb51Field.MaterialDocumentItem] = Text(item),
            [Mb51Field.MaterialDocumentYear] =
                Number(postingDate.Year.ToString(CultureInfo.InvariantCulture)),
            [Mb51Field.WbsElement] =
                Text(projectStock ? WbsElementGenerator.Next(random) : string.Empty),
            [Mb51Field.Batch] = Text(random.Next(2) == 0
                ? postingDate.ToString("yyMMdd", CultureInfo.InvariantCulture) + "/001"
                : string.Empty),
            [Mb51Field.Material] = Text(material),
            [Mb51Field.MaterialDescription] = Text(description),
            [Mb51Field.StorageLocation] =
                Text(StorageLocations[random.Next(StorageLocations.Length)]),
            [Mb51Field.MovementType] = Text(movementType),
            [Mb51Field.MovementTypeText] = Text(movementText),
            [Mb51Field.Quantity] = Amount(quantity, 3),
            [Mb51Field.BaseUnitOfMeasure] = Text(BaseUnits[random.Next(BaseUnits.Length)]),
            [Mb51Field.AmountInLocalCurrency] = Amount(amount, 2),
            [Mb51Field.Currency] = Text("UAH"),
            [Mb51Field.Vendor] = Text(isIssue ? string.Empty : "0000" + Digits(random, 6)),
            [Mb51Field.VendorName] = Text(isIssue
                ? string.Empty
                : VendorNames[random.Next(VendorNames.Length)]),
            [Mb51Field.DebitCreditIndicator] = Text(isIssue ? "H" : "S"),
            [Mb51Field.ReceiptIndicator] = Text(string.Empty),
            [Mb51Field.MovementIndicator] = Text(movementType switch
            {
                "101" => "B",
                "261" => "F",
                _ => string.Empty
            }),
            [Mb51Field.SpecialStock] = Text(projectStock ? "Q" : string.Empty),
            [Mb51Field.MaterialGroup] = Text("M" + Digits(random, 3)),
            [Mb51Field.ProductHierarchy] = Text(string.Empty),
            [Mb51Field.Reservation] = Text(isIssue ? "00" + Digits(random, 8) : string.Empty),
            [Mb51Field.ReservationItem] = Text(isIssue ? "0001" : string.Empty),
            [Mb51Field.OrderNumber] =
                Text(movementType == "261" ? "00000" + Digits(random, 7) : string.Empty),
            [Mb51Field.PurchaseOrder] = Text(isIssue ? string.Empty : "45" + Digits(random, 8)),
            [Mb51Field.PurchaseOrderItem] = Text(isIssue ? string.Empty : "00010"),
            [Mb51Field.Contract] =
                Text(!isIssue && random.Next(2) == 0 ? "46" + Digits(random, 8) : string.Empty),
            [Mb51Field.ContractItem] = Text(string.Empty),
            [Mb51Field.PurchaseRequisition] =
                Text(isIssue ? string.Empty : "37" + Digits(random, 8)),
            [Mb51Field.PurchaseRequisitionItem] = Text(isIssue ? string.Empty : "00010"),
            [Mb51Field.Network] = Text(movementType == "261" && projectStock
                ? "40" + Digits(random, 6)
                : string.Empty),
            [Mb51Field.CostCenter] =
                Text(movementType == "201" ? "UA" + Digits(random, 6) : string.Empty)
        };
    }

    private static IEnumerable<Dictionary<Mb51Field, CellText>> CreateErrorRows(
        Dictionary<Mb51Field, CellText> first)
    {
        Dictionary<Mb51Field, CellText> duplicate = new(first)
        {
            [Mb51Field.Quantity] = Amount(999m, 3)
        };
        Dictionary<Mb51Field, CellText> invalidQuantity = new(first)
        {
            [Mb51Field.MaterialDocument] = Text("4999999998"),
            [Mb51Field.Quantity] = Text("12,5x")
        };
        Dictionary<Mb51Field, CellText> missingMaterial = new(first)
        {
            [Mb51Field.MaterialDocument] = Text("4999999999"),
            [Mb51Field.Material] = Text(string.Empty)
        };
        return [duplicate, invalidQuantity, missingMaterial];
    }

    private static CellText DateCell(DateOnly date, Mb51DateStyle style)
    {
        return style == Mb51DateStyle.Serial
            ? Number(date.ToDateTime(TimeOnly.MinValue)
                .ToOADate()
                .ToString(CultureInfo.InvariantCulture))
            : Text(date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
    }

    private static CellText TimeCell(TimeOnly time, Mb51DateStyle style)
    {
        return style == Mb51DateStyle.Serial
            ? Number((time.ToTimeSpan().TotalSeconds / 86_400d)
                .ToString("R", CultureInfo.InvariantCulture))
            : Text(time.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
    }

    private static CellText Amount(decimal value, int decimals)
    {
        return value < 0
            ? Text(FormatSapNumber(value, decimals))
            : Number(value.ToString(CultureInfo.InvariantCulture));
    }

    private static string Digits(Random random, int length)
    {
        StringBuilder builder = new(length);
        for (int index = 0; index < length; index++)
        {
            builder.Append((char)('0' + random.Next(10)));
        }

        return builder.ToString();
    }

    private static CellText Text(string value) => new(value, false);

    private static CellText Number(string value) => new(value, true);

    private readonly record struct CellText(string Value, bool IsNumber);
}
