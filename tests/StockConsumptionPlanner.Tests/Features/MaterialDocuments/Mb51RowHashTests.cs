using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

namespace StockConsumptionPlanner.Tests.Features.MaterialDocuments;

public sealed class Mb51RowHashTests
{
    [Fact]
    public void Compute_IsLowercaseSha256Hex_AndStableForEqualRecords()
    {
        string first = Mb51RowHash.Compute(Record());
        string second = Mb51RowHash.Compute(Record() with { SourceRowNumber = 99 });

        Assert.Equal(64, first.Length);
        Assert.Matches("^[0-9a-f]{64}$", first);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Compute_ChangesWhenAnyFieldChanges()
    {
        string baseline = Mb51RowHash.Compute(Record());

        Assert.NotEqual(baseline, Mb51RowHash.Compute(Record() with { Quantity = -5.001m }));
        Assert.NotEqual(baseline, Mb51RowHash.Compute(Record() with { CostCenter = "UA0001" }));
        Assert.NotEqual(baseline, Mb51RowHash.Compute(Record() with { WbsElement = null }));
        Assert.NotEqual(
            baseline,
            Mb51RowHash.Compute(Record() with { EntryTime = new TimeOnly(8, 15, 31) }));
    }

    [Fact]
    public void Compute_IgnoresTrailingDecimalZeros()
    {
        Assert.Equal(
            Mb51RowHash.Compute(Record() with { Quantity = -5m }),
            Mb51RowHash.Compute(Record() with { Quantity = -5.000m }));
    }

    [Fact]
    public void BuildCanonicalString_UsesVersionPrefixSeparatorsAndNullToken()
    {
        string canonical = Mb51RowHash.BuildCanonicalString(Record());
        string[] parts = canonical[Mb51RowHash.FormatPrefix.Length..].Split(Mb51RowHash.Separator);

        Assert.StartsWith("mb51:v1\n", canonical);
        Assert.Equal(37, parts.Length);
        Assert.Equal("2026-11-03", parts[(int)Mb51Field.EntryDate]);
        Assert.Equal("08:15:30", parts[(int)Mb51Field.EntryTime]);
        Assert.Equal("0010", parts[(int)Mb51Field.MaterialDocumentItem]);
        Assert.Equal("2026", parts[(int)Mb51Field.MaterialDocumentYear]);
        Assert.Equal("-5", parts[(int)Mb51Field.Quantity]);
        Assert.Equal("-1234.5", parts[(int)Mb51Field.AmountInLocalCurrency]);
        Assert.Equal(Mb51RowHash.NullToken, parts[(int)Mb51Field.CostCenter]);
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData("0.000", "0")]
    [InlineData("12.500", "12.5")]
    [InlineData("-0.001", "-0.001")]
    [InlineData("1234567.89", "1234567.89")]
    public void FormatDecimal_IsInvariantWithoutTrailingZeros(string input, string expected)
    {
        decimal value = decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(expected, Mb51RowHash.FormatDecimal(value));
    }

    private static Mb51Record Record()
    {
        return new Mb51Record
        {
            SourceRowNumber = 2,
            EntryDate = new DateOnly(2026, 11, 3),
            EntryTime = new TimeOnly(8, 15, 30),
            PostingDate = new DateOnly(2026, 11, 3),
            DocumentDate = new DateOnly(2026, 11, 2),
            MaterialDocument = "4900000001",
            MaterialDocumentItem = "0010",
            MaterialDocumentYear = 2026,
            WbsElement = "UA-0001-02",
            Material = "1000123",
            MovementType = "261",
            Quantity = -5m,
            BaseUnitOfMeasure = "ШТ",
            AmountInLocalCurrency = -1234.50m
        };
    }
}
