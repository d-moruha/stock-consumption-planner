using StockConsumptionPlanner.App.Features.Shared.ExcelImport;
using StockConsumptionPlanner.App.Features.StockReport.InspectStockReport;
using StockConsumptionPlanner.App.Features.StockReport.Shared;

namespace StockConsumptionPlanner.Tests.Features.StockReport;

public sealed class StockReportPreviewValidatorTests
{
    [Theory]
    [InlineData("PSO-UA10-22-EN001.03")]
    [InlineData("ITI-UA10-00-D0100.01")]
    [InlineData("PRI-UA10-26-D03K1.02.00")]
    [InlineData("PMO-PL01-25-D0200.00")]
    [InlineData("OFA-UA3K-20-PUMP1.03.02")]
    [InlineData("XYZ-F9-99-1.00.00")]
    [InlineData("PMO-UA10-25-D0100.02")]
    [InlineData("PMO-UA10-25-D0100.02.01")]
    [InlineData("  PSO-UA10-22-EN001.03  ")]
    [InlineData("")]
    [InlineData("   ")]
    public void WbsElement_MatchingTemplateOrEmpty_IsValid(string value)
    {
        Assert.True(StockReportPreviewValidator.IsValid(StockReportField.WbsElement, value));
    }

    [Theory]
    [InlineData("PS-UA10-22-EN001.03")]
    [InlineData("PSOX-UA10-22-EN001.03")]
    [InlineData("pso-UA10-22-EN001.03")]
    [InlineData("PSO-UA10-2022-EN001.03")]
    [InlineData("PSO-UA10-2-EN001.03")]
    [InlineData("PSO--22-EN001.03")]
    [InlineData("PSO-UA10-22-.03")]
    [InlineData("PSO-UA10-22-EN001")]
    [InlineData("PSO-UA10-22-EN001.3")]
    [InlineData("PMO-UA10-25-D0100.02.01.03")]
    [InlineData("PMO-UA10-25-D0100.01.02.03.04.05.06.07.08.09.10")]
    [InlineData("ABC-ABCDEFGH-00-ABCDEF.01")]
    [InlineData("PMO-UA10-25-D0100.02.")]
    [InlineData("PMO-UA10-25-D0100.02.1")]
    [InlineData("PMO-UA10-25-D0100..02")]
    [InlineData("PSO-UA-10-22-EN001.03")]
    [InlineData("PSO UA10 22 EN001.03")]
    public void WbsElement_NotMatchingTemplate_IsInvalid(string value)
    {
        Assert.False(StockReportPreviewValidator.IsValid(StockReportField.WbsElement, value));
    }

    [Theory]
    [InlineData("2026", true)]
    [InlineData(" 2025 ", true)]
    [InlineData("", true)]
    [InlineData("26", false)]
    [InlineData("20260", false)]
    [InlineData("2026.0", false)]
    [InlineData("year", false)]
    public void MaterialDocumentYear_MustBeFourDigits(string value, bool expected)
    {
        Assert.Equal(
            expected,
            StockReportPreviewValidator.IsValid(StockReportField.MaterialDocumentYear, value));
    }

    [Theory]
    [InlineData("261129/001", true)]
    [InlineData("250101/999", true)]
    [InlineData("001231/000", true)]
    [InlineData(" 261129/001 ", true)]
    [InlineData("", true)]
    [InlineData("261329/001", false)]
    [InlineData("260029/001", false)]
    [InlineData("261100/001", false)]
    [InlineData("261132/001", false)]
    [InlineData("261129/01", false)]
    [InlineData("261129/0001", false)]
    [InlineData("2611290/001", false)]
    [InlineData("261129-001", false)]
    [InlineData("261129001", false)]
    [InlineData("26112A/001", false)]
    public void BatchNumber_MustBeDateSlashThreeDigits(string value, bool expected)
    {
        Assert.Equal(
            expected,
            StockReportPreviewValidator.IsValid(StockReportField.BatchNumber, value));
    }

    [Theory]
    [InlineData("UAH", true)]
    [InlineData(" UAH ", true)]
    [InlineData("", true)]
    [InlineData("uah", false)]
    [InlineData("USD", false)]
    [InlineData("UAH.", false)]
    [InlineData("грн", false)]
    public void LocalCurrency_MustBeUah(string value, bool expected)
    {
        Assert.Equal(
            expected,
            StockReportPreviewValidator.IsValid(StockReportField.LocalCurrency, value));
    }

    [Theory]
    [InlineData("125", true)]
    [InlineData("125.5", true)]
    [InlineData("0.001", true)]
    [InlineData("9971.396", true)]
    [InlineData("9971,396", true)]
    [InlineData("-12.5", true)]
    [InlineData("1E-3", true)]
    [InlineData("1.500", true)]
    [InlineData("9971.3960000000006", true)]
    [InlineData("", true)]
    [InlineData("0.0001", false)]
    [InlineData("1,2345", false)]
    [InlineData("1.5000001", false)]
    [InlineData("1,234.5", false)]
    [InlineData("1 234,5", false)]
    [InlineData("12.", false)]
    [InlineData(".5", false)]
    [InlineData("abc", false)]
    [InlineData("1E-4", false)]
    public void TotalStockQuantity_AllowsAtMostThreeDecimals(string value, bool expected)
    {
        Assert.Equal(
            expected,
            StockReportPreviewValidator.IsValid(StockReportField.TotalStockQuantity, value));
    }

    [Theory]
    [InlineData("48210.75", true)]
    [InlineData("48210,75", true)]
    [InlineData("0.01", true)]
    [InlineData("1000000", true)]
    [InlineData("82097.860000000001", true)]
    [InlineData("", true)]
    [InlineData("10.005", false)]
    [InlineData("10,005", false)]
    [InlineData("10.5.1", false)]
    [InlineData("UAH 10", false)]
    public void TotalStockValue_AllowsAtMostTwoDecimals(string value, bool expected)
    {
        Assert.Equal(
            expected,
            StockReportPreviewValidator.IsValid(StockReportField.TotalStockValue, value));
    }

    [Fact]
    public void Validate_ReportsRowAndColumnOfMappedCellsOnly()
    {
        StockReportInspectionDto inspection = CreateInspection(
            (5, ["PSO-UA10-22-EN001.03", "2026", "BAD"]),
            (6, ["BAD-WBS", "26", "BAD"]),
            (7, [string.Empty, string.Empty, "BAD"]));
        Dictionary<StockReportField, int> mapping = new()
        {
            [StockReportField.WbsElement] = 1,
            [StockReportField.MaterialDocumentYear] = 2
        };

        IReadOnlyList<StockReportPreviewIssue> issues =
            StockReportPreviewValidator.Validate(inspection, mapping);

        Assert.Collection(
            issues,
            issue =>
            {
                Assert.Equal(6, issue.RowNumber);
                Assert.Equal("A", issue.Column.ColumnLetter);
                Assert.Equal(StockReportField.WbsElement, issue.Field);
                Assert.Equal("BAD-WBS", issue.Value);
            },
            issue =>
            {
                Assert.Equal(6, issue.RowNumber);
                Assert.Equal("B", issue.Column.ColumnLetter);
                Assert.Equal(StockReportField.MaterialDocumentYear, issue.Field);
                Assert.Equal("26", issue.Value);
            });
    }

    [Fact]
    public void Validate_IgnoredColumns_AreNotChecked()
    {
        StockReportInspectionDto inspection = CreateInspection((5, ["BAD-WBS", "26", "x"]));

        Assert.Empty(StockReportPreviewValidator.Validate(
            inspection,
            new Dictionary<StockReportField, int>()));
        Assert.Empty(StockReportPreviewValidator.Validate(
            inspection,
            new Dictionary<StockReportField, int> { [StockReportField.VendorName] = 1 }));
    }

    private static StockReportInspectionDto CreateInspection(
        params (int RowNumber, string[] Cells)[] rows)
    {
        return new StockReportInspectionDto(
            "report.xlsx",
            ["Stock"],
            "Stock",
            1,
            2,
            10,
            [
                new DetectedExcelColumnDto(1, "A", "WBS Element", []),
                new DetectedExcelColumnDto(2, "B", "Material Document Year", []),
                new DetectedExcelColumnDto(3, "C", "Comment", [])
            ],
            new Dictionary<StockReportField, int>(),
            rows.Select(row => new StockReportPreviewRowDto(row.RowNumber, row.Cells)).ToList(),
            rows.Length);
    }
}
