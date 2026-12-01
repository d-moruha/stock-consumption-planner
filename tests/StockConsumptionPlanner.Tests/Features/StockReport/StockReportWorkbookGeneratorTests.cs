using System.Globalization;
using StockConsumptionPlanner.App.Features.Shared.ExcelImport;
using StockConsumptionPlanner.App.Features.StockReport.ImportStockReport;
using StockConsumptionPlanner.App.Features.StockReport.InspectStockReport;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockReportGenerator;

namespace StockConsumptionPlanner.Tests.Features.StockReport;

public sealed class StockReportWorkbookGeneratorTests
{
    private readonly ImportStockReportHandler _parser = new();
    private readonly InspectStockReportHandler _inspector = new();

    [Fact]
    public void Generate_FixedSeed_ImportsAllRowsAndRepeatsByteForByte()
    {
        StockReportGeneratorOptions options = new()
        {
            RowCount = 25,
            Seed = 42,
            HeaderLanguage = StockReportHeaderLanguage.English,
            SheetName = "Stock"
        };

        using MemoryStream first = new();
        StockReportWorkbookGenerator.Generate(first, options);
        byte[] firstBytes = first.ToArray();

        using MemoryStream second = new();
        StockReportWorkbookGenerator.Generate(second, options);
        Assert.Equal(firstBytes, second.ToArray());

        using MemoryStream parseStream = new(firstBytes, writable: false);
        StockReportImportResultDto result = _parser.Parse(parseStream, "generated.xlsx", IdentityMapping());

        Assert.Equal("Stock", result.SheetName);
        Assert.Equal(25, result.TotalRowsProcessed);
        Assert.Equal(25, result.ValidRowCount);
        Assert.Equal(0, result.ErrorRowCount);
        Assert.Empty(result.Errors);
        Assert.Equal(25, result.Items.Count);

        using MemoryStream readStream = new(firstBytes, writable: false);
        OpenXmlWorksheetData worksheet = ExcelWorksheetHelper.ReadWorksheet(readStream, "Stock");

        foreach (StockReportItemDto item in result.Items)
        {
            Assert.InRange(item.SourceRowNumber, 2, 26);
            Assert.Equal(CellText(worksheet, item, StockReportField.MaterialDocumentNumber), item.MaterialDocumentNumber);
            Assert.Matches("^[0-9]{10}$", item.MaterialDocumentNumber);
            Assert.Equal(CellText(worksheet, item, StockReportField.MaterialDocumentItem), item.MaterialDocumentItem);
            Assert.Matches("^[0-9]{4}$", item.MaterialDocumentItem);
            Assert.InRange(item.MaterialDocumentYear, 2020, 2026);
            Assert.Equal(CellText(worksheet, item, StockReportField.MaterialNumber), item.MaterialNumber);
            Assert.Matches("^[0-9]{7}$", item.MaterialNumber);
            Assert.Equal(CellText(worksheet, item, StockReportField.BatchNumber), item.BatchNumber);
            Assert.Matches("^[0-9]{6}/[0-9]{3}$", item.BatchNumber!);
            Assert.StartsWith(
                item.GoodsReceiptDate!.Value.ToString("yyMMdd", CultureInfo.InvariantCulture) + "/",
                item.BatchNumber,
                StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(item.MaterialDescription));
            Assert.True(item.TotalStockQuantity > 0m);
            Assert.True(item.TotalStockValue > 0m);
            Assert.Equal("UAH", item.LocalCurrency);
            Assert.Matches("^45[0-9]{8}$", item.PurchaseOrder!);
            Assert.Matches("^[0-9]{5}$", item.PurchaseOrderItem!);
            Assert.Matches("^(37|48)[0-9]{8}$", item.PurchaseRequisition!);
            Assert.Matches("^[0-9]{10}$", item.Vendor!);
            Assert.Equal(item.MaterialDocumentYear, item.GoodsReceiptDate!.Value.Year);
            Assert.Equal(item.SpecialStockIndicator == "Q", item.WbsElement is not null);
            if (item.WbsElement is not null)
            {
                Assert.Matches(WbsElementGeneratorTests.TemplatePattern, item.WbsElement);
            }

            Assert.Contains(item.StockType, new[] { "F", "X", "S", "T" });
        }
    }

    [Fact]
    public void Generate_ManyRows_NumbersBatchesSequentiallyPerReceiptDate()
    {
        StockReportGeneratorOptions options = new()
        {
            RowCount = 5000,
            Seed = 3,
            HeaderLanguage = StockReportHeaderLanguage.English,
            SheetName = "Stock"
        };

        using MemoryStream stream = new();
        StockReportWorkbookGenerator.Generate(stream, options);
        StockReportImportResultDto result = _parser.Parse(stream, "generated.xlsx", IdentityMapping());

        List<IGrouping<string, StockReportItemDto>> batchesPerDate = result.Items
            .OrderBy(item => item.SourceRowNumber)
            .GroupBy(item => item.BatchNumber![..6])
            .ToList();
        Assert.Contains(batchesPerDate, group => group.Count() > 1);
        foreach (IGrouping<string, StockReportItemDto> group in batchesPerDate)
        {
            string[] expected = Enumerable.Range(1, group.Count())
                .Select(batch => $"{group.Key}/{batch:D3}")
                .ToArray();
            Assert.Equal(expected, group.Select(item => item.BatchNumber).ToArray());
        }
    }

    [Theory]
    [InlineData(StockReportHeaderLanguage.English)]
    [InlineData(StockReportHeaderLanguage.Ukrainian)]
    public void Generate_HeaderLanguage_AutoMapsEveryField(StockReportHeaderLanguage headerLanguage)
    {
        StockReportGeneratorOptions options = new()
        {
            RowCount = 1,
            Seed = 7,
            HeaderLanguage = headerLanguage,
            SheetName = "Stock"
        };

        using MemoryStream stream = new();
        StockReportWorkbookGenerator.Generate(stream, options);
        byte[] bytes = stream.ToArray();

        AssertHeaderRow(bytes, headerLanguage);

        using MemoryStream inspectStream = new(bytes, writable: false);
        StockReportInspectionDto inspection = _inspector.Inspect(
            inspectStream,
            "generated.xlsx",
            "Stock");

        Assert.Equal(IdentityMapping().FieldColumnMap, inspection.SuggestedMapping);
    }

    [Fact]
    public void Generate_DefaultOptions_WritesUkrainianSapHeadersAndAutoMaps()
    {
        StockReportGeneratorOptions options = new()
        {
            RowCount = 1,
            Seed = 7
        };

        Assert.Equal(StockReportHeaderLanguage.Ukrainian, options.HeaderLanguage);

        using MemoryStream stream = new();
        StockReportWorkbookGenerator.Generate(stream, options);
        byte[] bytes = stream.ToArray();

        AssertHeaderRow(bytes, StockReportHeaderLanguage.Ukrainian);

        using MemoryStream inspectStream = new(bytes, writable: false);
        StockReportInspectionDto inspection = _inspector.Inspect(
            inspectStream,
            "generated.xlsx",
            "Stock");
        Assert.Equal(IdentityMapping().FieldColumnMap, inspection.SuggestedMapping);
    }

    [Fact]
    public void Parse_OmitsHeaders_DefaultsToUkrainian()
    {
        ParsedStockReportGeneratorArguments parsed = StockReportGeneratorArguments.Parse(
            ["--rows", "3", "--output", "stock.xlsx", "--seed", "1"]);

        Assert.Equal("stock.xlsx", parsed.OutputPath);
        Assert.Equal(3, parsed.Options.RowCount);
        Assert.Equal(1, parsed.Options.Seed);
        Assert.Equal(StockReportHeaderLanguage.Ukrainian, parsed.Options.HeaderLanguage);
    }

    [Theory]
    [InlineData("en", StockReportHeaderLanguage.English)]
    [InlineData("EN", StockReportHeaderLanguage.English)]
    [InlineData("uk", StockReportHeaderLanguage.Ukrainian)]
    [InlineData("UK", StockReportHeaderLanguage.Ukrainian)]
    public void Parse_HeadersFlag_SelectsLanguage(string value, StockReportHeaderLanguage expected)
    {
        ParsedStockReportGeneratorArguments parsed = StockReportGeneratorArguments.Parse(
            ["--rows", "1", "--output", "stock.xlsx", "--headers", value]);

        Assert.Equal(expected, parsed.Options.HeaderLanguage);
    }

    [Fact]
    public void Parse_RowsZero_Throws()
    {
        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            StockReportGeneratorArguments.Parse(["--rows", "0", "--output", "stock.xlsx"]));

        Assert.Equal("args", exception.ParamName);
    }

    private static StockReportColumnMappingDto IdentityMapping()
    {
        return new StockReportColumnMappingDto
        {
            SheetName = "Stock",
            HeaderRowNumber = 1,
            DataStartRowNumber = 2,
            FieldColumnMap = StockReportFieldCatalog.All
                .Select((metadata, index) => (metadata.Field, Column: index + 1))
                .ToDictionary(pair => pair.Field, pair => pair.Column)
        };
    }

    private static string CellText(OpenXmlWorksheetData worksheet, StockReportItemDto item, StockReportField field)
    {
        return worksheet.GetCellString(item.SourceRowNumber, IdentityMapping().FieldColumnMap[field]);
    }

    private static void AssertHeaderRow(byte[] workbook, StockReportHeaderLanguage headerLanguage)
    {
        using MemoryStream stream = new(workbook, writable: false);
        OpenXmlWorksheetData worksheet = ExcelWorksheetHelper.ReadWorksheet(stream, "Stock");
        List<string> headers = [];
        for (int index = 0; index < StockReportFieldCatalog.All.Count; index++)
        {
            StockReportFieldMetadata metadata = StockReportFieldCatalog.All[index];
            string expected = headerLanguage == StockReportHeaderLanguage.Ukrainian
                ? metadata.UkrainianName
                : metadata.EnglishName;
            string actual = worksheet.GetCellString(1, index + 1);
            Assert.Equal(expected, actual);
            headers.Add(actual);
        }

        if (headerLanguage == StockReportHeaderLanguage.Ukrainian)
        {
            Assert.Equal(StockReportHeaderMatcherTests.SapUkrainianHeaders, headers);
        }
    }
}
