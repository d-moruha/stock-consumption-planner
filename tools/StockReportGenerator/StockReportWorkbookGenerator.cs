using System.Globalization;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using StockConsumptionPlanner.App.Features.StockReport.Shared;

namespace StockReportGenerator;

public static class StockReportWorkbookGenerator
{
    private static readonly string[] MaterialDescriptions =
    [
        "Труба сталева ДУ-50",
        "Фланець плоский ПН16",
        "Болт М16х60",
        "Гайка М16",
        "Підшипник 6205",
        "Steel pipe DN50",
        "Flat flange PN16",
        "Hex bolt M16x60",
        "Cable 3x2.5",
        "Paint enamel white"
    ];

    private static readonly string[] StorageLocations = ["1000", "1010", "2000", "3100"];

    private static readonly string[] MovementTypes = ["101", "301", "311", "561"];

    private static readonly string[] BaseUnits = ["ШТ", "М", "КГ", "Л"];

    private static readonly string[] SpecialStockIndicators = ["", "", "E", "K", "Q"];

    private static readonly (string Code, string Description)[] StockTypes =
    [
        ("F", "Вільний для використання"),
        ("X", "Контроль якості"),
        ("S", "Блокований запас"),
        ("T", "Запас у дорозі")
    ];

    private static readonly string[] VendorNames =
    [
        "ТОВ «Металопрокат»",
        "ПрАТ «Кабельний завод»",
        "ТОВ «Промкомплект»",
        "Steel Supply GmbH"
    ];

    private static readonly DateTimeOffset PackageTimestamp =
        new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private const int MaterialNumberLength = 7;

    private const int MaxBatchesPerDate = 999;

    public static void Generate(Stream destination, StockReportGeneratorOptions options)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(options);
        options.EnsureValid();

        using MemoryStream raw = new();
        WriteWorkbook(raw, options);
        byte[] normalized = WorkbookPackage.NormalizePackage(raw.ToArray());
        destination.Write(normalized, 0, normalized.Length);
        if (destination.CanSeek)
        {
            destination.Position = 0;
        }
    }

    public static void WriteFile(string outputPath, StockReportGeneratorOptions options)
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

    private static void WriteWorkbook(Stream stream, StockReportGeneratorOptions options)
    {
        Random random = options.Seed is int seed ? new Random(seed) : new Random();
        Dictionary<DateOnly, int> batchesPerDate = [];

        using SpreadsheetDocument document = SpreadsheetDocument.Create(
            stream,
            SpreadsheetDocumentType.Workbook,
            true);
        document.PackageProperties.Creator = "StockReportGenerator";
        document.PackageProperties.LastModifiedBy = "StockReportGenerator";
        document.PackageProperties.Created = PackageTimestamp.UtcDateTime;
        document.PackageProperties.Modified = PackageTimestamp.UtcDateTime;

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
        for (int rowOffset = 0; rowOffset < options.RowCount; rowOffset++)
        {
            sheetData.Append(CreateDataRow(rowOffset + 2, random, batchesPerDate));
        }

        worksheetPart.Worksheet.Save();
        workbookPart.Workbook.Save();
    }

    private static Row CreateHeaderRow(StockReportGeneratorOptions options)
    {
        Row row = new() { RowIndex = 1U };
        int columnIndex = 1;
        foreach (StockReportFieldMetadata metadata in StockReportFieldCatalog.All)
        {
            string header = options.HeaderLanguage == StockReportHeaderLanguage.Ukrainian
                ? metadata.UkrainianName
                : metadata.EnglishName;
            WorkbookPackage.AppendTextCell(row, columnIndex, 1, header);
            columnIndex++;
        }

        return row;
    }

    private static Row CreateDataRow(
        int rowNumber,
        Random random,
        Dictionary<DateOnly, int> batchesPerDate)
    {
        Row row = new() { RowIndex = (uint)rowNumber };
        Dictionary<StockReportField, (string Value, bool IsNumber)> values =
            NextRowValues(random, batchesPerDate);

        int columnIndex = 1;
        foreach (StockReportFieldMetadata metadata in StockReportFieldCatalog.All)
        {
            (string value, bool isNumber) = values[metadata.Field];
            if (isNumber)
            {
                WorkbookPackage.AppendNumberCell(row, columnIndex, rowNumber, value);
            }
            else if (value.Length > 0)
            {
                WorkbookPackage.AppendTextCell(row, columnIndex, rowNumber, value);
            }

            columnIndex++;
        }

        return row;
    }

    private static Dictionary<StockReportField, (string Value, bool IsNumber)> NextRowValues(
        Random random,
        Dictionary<DateOnly, int> batchesPerDate)
    {
        string documentYear = NextDocumentYear(random);
        string specialStock = Pick(random, SpecialStockIndicators);
        (string stockType, string stockTypeDescription) = Pick(random, StockTypes);
        DateOnly receiptDate = NextDate(
            random,
            int.Parse(documentYear, CultureInfo.InvariantCulture));

        return new Dictionary<StockReportField, (string Value, bool IsNumber)>
        {
            [StockReportField.MaterialDocumentNumber] = (NextDocumentNumber(random), false),
            [StockReportField.MaterialDocumentItem] = (NextDocumentItem(random), false),
            [StockReportField.MaterialDocumentYear] = (documentYear, true),
            [StockReportField.WbsElement] =
                (specialStock == "Q" ? WbsElementGenerator.Next(random) : string.Empty, false),
            [StockReportField.BatchNumber] = (NextBatchNumber(receiptDate, batchesPerDate), false),
            [StockReportField.MaterialNumber] = (NextMaterialNumber(random), false),
            [StockReportField.MaterialDescription] = (Pick(random, MaterialDescriptions), false),
            [StockReportField.StorageLocation] = (Pick(random, StorageLocations), false),
            [StockReportField.MovementType] = (Pick(random, MovementTypes), false),
            [StockReportField.TotalStockQuantity] = (NextQuantity(random), true),
            [StockReportField.BaseUnitOfMeasure] = (Pick(random, BaseUnits), false),
            [StockReportField.TotalStockValue] = (NextValue(random), true),
            [StockReportField.LocalCurrency] = ("UAH", false),
            [StockReportField.SpecialStockIndicator] = (specialStock, false),
            [StockReportField.CrossPlantMaterialStatus] =
                (random.Next(10) == 0 ? "Z1" : string.Empty, false),
            [StockReportField.PlantSpecificMaterialStatus] =
                (random.Next(10) == 0 ? "01" : string.Empty, false),
            [StockReportField.ClientLevelDeletionFlag] =
                (random.Next(20) == 0 ? "X" : string.Empty, false),
            [StockReportField.PlantLevelDeletionFlag] =
                (random.Next(20) == 0 ? "X" : string.Empty, false),
            [StockReportField.StockCreationDate] = (FormatDate(receiptDate), false),
            [StockReportField.StockType] = (stockType, false),
            [StockReportField.StockTypeDescription] = (stockTypeDescription, false),
            [StockReportField.PurchaseOrder] = ("45" + NextDigits(random, 8), false),
            [StockReportField.PurchaseOrderItem] = (NextPurchasingItem(random), false),
            [StockReportField.PurchaseRequisition] =
                ((random.Next(2) == 0 ? "37" : "48") + NextDigits(random, 8), false),
            [StockReportField.PurchaseRequisitionItem] = (NextPurchasingItem(random), false),
            [StockReportField.GoodsReceiptDate] = (FormatDate(receiptDate), false),
            [StockReportField.Vendor] = (NextDigits(random, 10), false),
            [StockReportField.VendorName] = (Pick(random, VendorNames), false)
        };
    }

    private static T Pick<T>(Random random, IReadOnlyList<T> values)
    {
        return values[random.Next(values.Count)];
    }

    private static string NextDigits(Random random, int length)
    {
        StringBuilder builder = new(length);
        for (int index = 0; index < length; index++)
        {
            builder.Append((char)('0' + random.Next(10)));
        }

        return builder.ToString();
    }

    private static string NextPurchasingItem(Random random)
    {
        return (random.Next(1, 100) * 10).ToString("D5", CultureInfo.InvariantCulture);
    }

    private static DateOnly NextDate(Random random, int year)
    {
        return new DateOnly(year, 1, 1).AddDays(random.Next(365));
    }

    private static string FormatDate(DateOnly date)
    {
        return date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
    }

    private static string NextDocumentNumber(Random random)
    {
        return random.NextInt64(0, 10_000_000_000L).ToString("D10", CultureInfo.InvariantCulture);
    }

    private static string NextDocumentItem(Random random)
    {
        return random.Next(1, 10_000).ToString("D4", CultureInfo.InvariantCulture);
    }

    private static string NextDocumentYear(Random random)
    {
        return random.Next(2020, 2027).ToString(CultureInfo.InvariantCulture);
    }

    private static string NextMaterialNumber(Random random)
    {
        return NextDigits(random, MaterialNumberLength);
    }

    private static string NextBatchNumber(
        DateOnly batchDate,
        Dictionary<DateOnly, int> batchesPerDate)
    {
        int batch = batchesPerDate.GetValueOrDefault(batchDate) % MaxBatchesPerDate + 1;
        batchesPerDate[batchDate] = batch;
        return string.Concat(
            batchDate.ToString("yyMMdd", CultureInfo.InvariantCulture),
            "/",
            batch.ToString("D3", CultureInfo.InvariantCulture));
    }

    private static string NextQuantity(Random random)
    {
        int millis = random.Next(1, 10_000_001);
        decimal quantity = millis / 1000m;
        return quantity.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static string NextValue(Random random)
    {
        int cents = random.Next(1, 100_000_001);
        decimal value = cents / 100m;
        return value.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
