using StockConsumptionPlanner.App.Features.MaterialDocuments.ImportMaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.App.Features.Shared.ExcelImport;
using static StockConsumptionPlanner.Tests.Features.MaterialDocuments.Mb51TestWorkbook;

namespace StockConsumptionPlanner.Tests.Features.MaterialDocuments;

public sealed class Mb51WorkbookParserTests
{
    private readonly Mb51WorkbookParser _parser = new();

    [Fact]
    public void Parse_TextDatesTimesAndSapNumbers_AreNormalized()
    {
        Mb51ParseResult result = Parse(Row());

        Assert.Empty(result.Errors);
        Mb51Record record = Assert.Single(result.Records);
        Assert.Equal(new DateOnly(2026, 11, 3), record.EntryDate);
        Assert.Equal(new TimeOnly(8, 15, 30), record.EntryTime);
        Assert.Equal(new DateOnly(2026, 11, 2), record.DocumentDate);
        Assert.Equal("0001", record.MaterialDocumentItem);
        Assert.Equal(2026, record.MaterialDocumentYear);
        Assert.Equal(-5m, record.Quantity);
        Assert.Equal(-1234.56m, record.AmountInLocalCurrency);
        Assert.Equal("UA-0001-02", record.WbsElement);
        Assert.Null(record.CostCenter);
        Assert.Equal(2, record.SourceRowNumber);
    }

    [Fact]
    public void Parse_SerialDatesAndTimes_MatchTextValues()
    {
        Dictionary<Mb51Field, object?> row = Row();
        row[Mb51Field.EntryDate] = new DateTime(2026, 11, 3).ToOADate();
        row[Mb51Field.PostingDate] = new DateTime(2026, 11, 3).ToOADate();
        row[Mb51Field.DocumentDate] = new DateTime(2026, 11, 2).ToOADate();
        row[Mb51Field.EntryTime] = new TimeSpan(8, 15, 30).TotalSeconds / 86_400d;
        row[Mb51Field.MaterialDocumentItem] = 1;
        row[Mb51Field.Quantity] = -5;

        Mb51ParseResult result = Parse(row);

        Assert.Empty(result.Errors);
        Mb51Record serial = Assert.Single(result.Records);
        Mb51Record text = Assert.Single(Parse(Row()).Records);
        Assert.Equal(text, serial);
        Assert.Equal(Mb51RowHash.Compute(text), Mb51RowHash.Compute(serial));
    }

    [Theory]
    [InlineData("1", "0001")]
    [InlineData("12", "0012")]
    [InlineData("0003", "0003")]
    [InlineData("12345", "12345")]
    [InlineData("A1", "A1")]
    public void Parse_ItemNumber_IsPaddedToFourDigits(string raw, string expected)
    {
        Mb51Record record = Assert.Single(Parse(Row(item: raw)).Records);

        Assert.Equal(expected, record.MaterialDocumentItem);
    }

    [Theory]
    [InlineData("12,500-", -12.5)]
    [InlineData("1 234,567", 1234.567)]
    [InlineData("1.234,5-", -1234.5)]
    [InlineData("-3", -3)]
    [InlineData("7+", 7)]
    public void Parse_SapQuantityText_IsParsed(string raw, double expected)
    {
        Mb51Record record = Assert.Single(Parse(Row(quantity: raw)).Records);

        Assert.Equal((decimal)expected, record.Quantity);
    }

    [Fact]
    public void Parse_TooManyDecimals_IsRowError()
    {
        Dictionary<Mb51Field, object?> row = Row(quantity: "1,2345");
        row[Mb51Field.AmountInLocalCurrency] = 10.123;

        Mb51ParseResult result = Parse(row);

        Assert.Empty(result.Records);
        Assert.Equal(
            [
                (nameof(Mb51Field.Quantity), Mb51RowErrorCode.TooManyDecimals),
                (nameof(Mb51Field.AmountInLocalCurrency), Mb51RowErrorCode.TooManyDecimals)
            ],
            result.Errors.Select(error => (error.Field, error.Code)));
        Assert.Equal(1, result.ErrorRowCount);
    }

    [Fact]
    public void Parse_MissingRequiredAndInvalidValues_AreReportedPerField()
    {
        Dictionary<Mb51Field, object?> row = Row(material: "");
        row[Mb51Field.PostingDate] = "31.02.2026";
        row[Mb51Field.EntryTime] = "25:00";
        row[Mb51Field.MaterialDocumentYear] = "26";
        row[Mb51Field.Quantity] = "abc";
        row[Mb51Field.Currency] = new string('X', Mb51FieldCatalog.CodeMaxLength + 1);

        Mb51ParseResult result = Parse(row, Row(document: "4900000002"));

        Assert.Single(result.Records);
        Assert.Equal(2, result.TotalRowsProcessed);
        Assert.Equal(
            [
                (nameof(Mb51Field.EntryTime), Mb51RowErrorCode.InvalidValue),
                (nameof(Mb51Field.PostingDate), Mb51RowErrorCode.InvalidValue),
                (nameof(Mb51Field.MaterialDocumentYear), Mb51RowErrorCode.InvalidValue),
                (nameof(Mb51Field.Material), Mb51RowErrorCode.Required),
                (nameof(Mb51Field.Quantity), Mb51RowErrorCode.InvalidValue),
                (nameof(Mb51Field.Currency), Mb51RowErrorCode.TooLong)
            ],
            result.Errors.Select(error => (error.Field, error.Code)));
        Assert.All(result.Errors, error => Assert.Equal(2, error.RowNumber));
    }

    [Fact]
    public void Parse_SapInitialDate_IsTreatedAsEmpty()
    {
        Dictionary<Mb51Field, object?> row = Row();
        row[Mb51Field.DocumentDate] = "00.00.0000";

        Mb51RowErrorDto error = Assert.Single(Parse(row).Errors);

        Assert.Equal(nameof(Mb51Field.DocumentDate), error.Field);
        Assert.Equal(Mb51RowErrorCode.Required, error.Code);
    }

    [Fact]
    public void Parse_DuplicateKeys_RejectEveryRowInTheGroup()
    {
        Mb51ParseResult result = Parse(
            Row(item: "1"),
            Row(item: "2"),
            Row(item: "0001", quantity: "7,000-"),
            Row(item: 1));

        Mb51Record kept = Assert.Single(result.Records);
        Assert.Equal("0002", kept.MaterialDocumentItem);
        Assert.Equal(3, result.ErrorRowCount);
        Assert.All(result.Errors, error =>
        {
            Assert.Equal(Mb51RowErrorCode.DuplicateKey, error.Code);
            Assert.Equal("4900000001 / 0001 / 2026", error.RawValue);
        });
        Mb51RowErrorDto first = result.Errors.Single(error => error.RowNumber == 2);
        Assert.Equal([4, 5], first.RelatedRowNumbers);
    }

    [Fact]
    public void Parse_BlankRows_AreSkipped_AndUnmappedOptionalFieldsAreNull()
    {
        using MemoryStream workbook = Create(
            UkrainianHeaders,
            [
                Mb51FieldCatalog.All.Select(m => Row().GetValueOrDefault(m.Field)).ToList(),
                Mb51FieldCatalog.All.Select(_ => (object?)"  ").ToList()
            ]);

        Mb51ParseResult result = _parser.Parse(workbook, RequiredMapping());

        Mb51Record record = Assert.Single(result.Records);
        Assert.Equal(1, result.TotalRowsProcessed);
        Assert.Null(record.WbsElement);
        Assert.Null(record.AmountInLocalCurrency);
        Assert.Equal(26, result.IgnoredColumnIndices.Count);
    }

    [Fact]
    public void Parse_MappingWithoutRequiredField_Throws()
    {
        Mb51ColumnMappingDto mapping = RequiredMapping();
        mapping.FieldColumnMap.Remove(Mb51Field.Quantity);
        using MemoryStream workbook = Create(Row());

        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => _parser.Parse(workbook, mapping));
        Assert.Contains(nameof(Mb51Field.Quantity), exception.Message);
    }

    [Fact]
    public void Parse_ColumnMappedTwice_Throws()
    {
        Mb51ColumnMappingDto mapping = RequiredMapping();
        mapping.FieldColumnMap[Mb51Field.Batch] = mapping.FieldColumnMap[Mb51Field.Material];
        using MemoryStream workbook = Create(Row());

        Assert.Throws<ArgumentException>(() => _parser.Parse(workbook, mapping));
    }

    [Theory]
    [InlineData("14:05:09", 14, 5, 9)]
    [InlineData("7:05:09", 7, 5, 9)]
    [InlineData("14:05", 14, 5, 0)]
    [InlineData("140509", 14, 5, 9)]
    public void TryParseTimeText_AcceptsSapFormats(string raw, int hour, int minute, int second)
    {
        Assert.True(ExcelCellParsers.TryParseTimeText(raw, out TimeOnly time));
        Assert.Equal(new TimeOnly(hour, minute, second), time);
    }

    [Fact]
    public void TryParseTimeSerial_RoundsToSecondsAndClampsEndOfDay()
    {
        Assert.True(ExcelCellParsers.TryParseTimeSerial(0.5 + (0.4 / 86_400d), out TimeOnly noon));
        Assert.Equal(new TimeOnly(12, 0, 0), noon);
        Assert.True(ExcelCellParsers.TryParseTimeSerial(0.9999999, out TimeOnly endOfDay));
        Assert.Equal(new TimeOnly(23, 59, 59), endOfDay);
    }

    private Mb51ParseResult Parse(params Dictionary<Mb51Field, object?>[] rows)
    {
        using MemoryStream workbook = Create(rows);
        return _parser.Parse(workbook, FullMapping());
    }
}
