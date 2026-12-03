namespace StockReportGenerator;

public sealed record StockReportGeneratorOptions
{
    public int RowCount { get; init; }

    public int? Seed { get; init; }

    public StockReportHeaderLanguage HeaderLanguage { get; init; } =
        StockReportHeaderLanguage.Ukrainian;

    public string SheetName { get; init; } = "Stock";

    public void EnsureValid()
    {
        WorkbookSheetRules.EnsureValid(RowCount, SheetName);
    }
}
