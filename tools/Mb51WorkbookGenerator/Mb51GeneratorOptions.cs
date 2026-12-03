namespace StockReportGenerator;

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

    public static Mb51GeneratorOptions Create(
        int rowCount,
        int? seed,
        StockReportHeaderLanguage headerLanguage,
        string? sheetName,
        Mb51DateStyle dateStyle,
        bool includeErrorRows)
    {
        Mb51GeneratorOptions options = new()
        {
            RowCount = rowCount,
            Seed = seed,
            HeaderLanguage = headerLanguage,
            SheetName = sheetName ?? DefaultSheetName,
            DateStyle = dateStyle,
            IncludeErrorRows = includeErrorRows
        };
        options.EnsureValid();
        return options;
    }

    public void EnsureValid()
    {
        WorkbookSheetRules.EnsureValid(RowCount, SheetName);
    }
}
