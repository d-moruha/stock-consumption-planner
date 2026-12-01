using StockConsumptionPlanner.App.Features.MaterialDocuments.ImportMaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.InspectMaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockReportGenerator;
using static StockConsumptionPlanner.Tests.Features.MaterialDocuments.Mb51TestWorkbook;

namespace StockConsumptionPlanner.Tests.Features.MaterialDocuments;

public sealed class Mb51WorkbookGeneratorTests
{
    private readonly Mb51WorkbookParser _parser = new();
    private readonly InspectMaterialDocumentsHandler _inspector = new();

    [Fact]
    public void Generate_FixedSeed_ParsesWithoutErrorsAndRepeatsByteForByte()
    {
        Mb51GeneratorOptions options = new() { RowCount = 40, Seed = 42 };

        byte[] first = Generate(options);
        byte[] second = Generate(options);

        Assert.Equal(first, second);
        Mb51ParseResult result = _parser.Parse(new MemoryStream(first), FullMapping());
        Assert.Empty(result.Errors);
        Assert.Equal(40, result.Records.Count);
        Assert.Equal(40, result.Records.Select(record => record.Key).Distinct().Count());
        Assert.All(result.Records, record =>
        {
            Assert.Matches("^49[0-9]{8}$", record.MaterialDocument);
            Assert.Matches("^000[1-3]$", record.MaterialDocumentItem);
            Assert.Equal(2026, record.MaterialDocumentYear);
            Assert.Equal(11, record.PostingDate.Month);
            Assert.Equal(record.DebitCreditIndicator == "H", record.Quantity < 0);
        });
        Assert.Contains(result.Records, record => record.Quantity < 0);
        Assert.Contains(result.Records, record => record.WbsElement is not null);
    }

    [Theory]
    [InlineData(StockReportHeaderLanguage.Ukrainian)]
    [InlineData(StockReportHeaderLanguage.English)]
    public void Generate_Headers_AreAllRecognizedByTheInspector(StockReportHeaderLanguage language)
    {
        byte[] workbook = Generate(new Mb51GeneratorOptions
        {
            RowCount = 3,
            Seed = 1,
            HeaderLanguage = language
        });

        Mb51InspectionDto inspection = _inspector.Inspect(new MemoryStream(workbook), "mb51.xlsx");

        Assert.Equal("MB51", inspection.ActiveSheetName);
        Assert.Equal(37, inspection.SuggestedMapping.Count);
        Assert.All(
            Mb51FieldCatalog.All,
            metadata => Assert.Equal(
                (int)metadata.Field + 1,
                inspection.SuggestedMapping[metadata.Field]));
        if (language == StockReportHeaderLanguage.Ukrainian)
        {
            Assert.Equal(
                UkrainianHeaders,
                inspection.Columns.Select(column => column.HeaderText));
        }
    }

    [Fact]
    public void Generate_SerialAndTextDates_ProduceTheSameRows()
    {
        Mb51GeneratorOptions text = new() { RowCount = 15, Seed = 5 };
        Mb51GeneratorOptions serial = text with { DateStyle = Mb51DateStyle.Serial };

        Mb51ParseResult textResult = _parser.Parse(new MemoryStream(Generate(text)), FullMapping());
        Mb51ParseResult serialResult = _parser.Parse(
            new MemoryStream(Generate(serial)),
            FullMapping());

        Assert.Empty(serialResult.Errors);
        Assert.Equal(
            textResult.Records.Select(Mb51RowHash.Compute),
            serialResult.Records.Select(Mb51RowHash.Compute));
    }

    [Fact]
    public void Generate_WithErrorRows_AddsDuplicateInvalidAndMissingRows()
    {
        byte[] workbook = Generate(new Mb51GeneratorOptions
        {
            RowCount = 10,
            Seed = 3,
            IncludeErrorRows = true
        });

        Mb51ParseResult result = _parser.Parse(new MemoryStream(workbook), FullMapping());

        Assert.Equal(13, result.TotalRowsProcessed);
        Assert.Equal(9, result.Records.Count);
        Assert.Equal(
            [
                (2, Mb51RowErrorCode.DuplicateKey),
                (12, Mb51RowErrorCode.DuplicateKey),
                (13, Mb51RowErrorCode.InvalidValue),
                (14, Mb51RowErrorCode.Required)
            ],
            result.Errors.Select(error => (error.RowNumber, error.Code)));
    }

    [Theory]
    [InlineData(-12.5, 3, "12,500-")]
    [InlineData(1234.56, 2, "1 234,56")]
    [InlineData(-1234567.891, 3, "1 234 567,891-")]
    public void FormatSapNumber_UsesTrailingMinusAndCommaDecimals(
        double value,
        int decimals,
        string expected)
    {
        Assert.Equal(expected, Mb51WorkbookGenerator.FormatSapNumber((decimal)value, decimals));
    }

    [Fact]
    public void Parse_FormatMb51_DefaultsSheetAndReadsMb51Flags()
    {
        ParsedStockReportGeneratorArguments parsed = StockReportGeneratorArguments.Parse(
            ["--format", "mb51", "--rows", "7", "--output", "mb51.xlsx", "--dates", "serial",
                "--with-errors", "--seed", "9"]);

        Assert.Equal(GeneratorFormat.Mb51, parsed.Format);
        Mb51GeneratorOptions options = Assert.IsType<Mb51GeneratorOptions>(parsed.Mb51Options);
        Assert.Equal(7, options.RowCount);
        Assert.Equal(9, options.Seed);
        Assert.Equal("MB51", options.SheetName);
        Assert.Equal(Mb51DateStyle.Serial, options.DateStyle);
        Assert.True(options.IncludeErrorRows);
        Assert.Equal(StockReportHeaderLanguage.Ukrainian, options.HeaderLanguage);
    }

    [Fact]
    public void Parse_DefaultFormat_StaysStock()
    {
        ParsedStockReportGeneratorArguments parsed = StockReportGeneratorArguments.Parse(
            ["--rows", "3", "--output", "stock.xlsx"]);

        Assert.Equal(GeneratorFormat.Stock, parsed.Format);
        Assert.Null(parsed.Mb51Options);
        Assert.Equal("Stock", parsed.Options.SheetName);
    }

    [Theory]
    [InlineData("--format", "csv")]
    [InlineData("--dates", "iso")]
    public void Parse_UnknownFormatOrDateStyle_Throws(string flag, string value)
    {
        Assert.Throws<ArgumentException>(() => StockReportGeneratorArguments.Parse(
            ["--format", "mb51", "--rows", "3", "--output", "mb51.xlsx", flag, value]));
    }

    private static byte[] Generate(Mb51GeneratorOptions options)
    {
        using MemoryStream stream = new();
        Mb51WorkbookGenerator.Generate(stream, options);
        return stream.ToArray();
    }
}
