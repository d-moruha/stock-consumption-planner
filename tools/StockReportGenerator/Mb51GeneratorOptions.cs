namespace StockReportGenerator;

public enum GeneratorFormat
{
    Stock,
    Mb51
}

public enum Mb51DateStyle
{
    Text,
    Serial
}

public sealed record Mb51GeneratorOptions
{
    public const string DefaultSheetName = "MB51";

    public int RowCount { get; init; }

    public int? Seed { get; init; }

    public StockReportHeaderLanguage HeaderLanguage { get; init; } =
        StockReportHeaderLanguage.Ukrainian;

    public string SheetName { get; init; } = DefaultSheetName;

    public Mb51DateStyle DateStyle { get; init; } = Mb51DateStyle.Text;

    public bool IncludeErrorRows { get; init; }

    public DateOnly FirstPostingDate { get; init; } = new(2026, 11, 1);

    public void EnsureValid()
    {
        new StockReportGeneratorOptions
        {
            RowCount = RowCount,
            SheetName = SheetName
        }.EnsureValid();
    }
}
