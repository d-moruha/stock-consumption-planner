namespace StockReportGenerator;

public static class StockReportGeneratorArguments
{
    public static ParsedStockReportGeneratorArguments Parse(IReadOnlyList<string> args)
    {
        ParsedGeneratorArguments parsed = GeneratorArguments.Parse(args);
        if (parsed.Format == GeneratorFormat.Mb51)
        {
            Mb51GeneratorOptions mb51Options = Mb51GeneratorOptions.Create(
                parsed.RowCount,
                parsed.Seed,
                parsed.HeaderLanguage,
                parsed.SheetName,
                parsed.DateStyle,
                parsed.IncludeErrorRows);

            return new ParsedStockReportGeneratorArguments(
                parsed.OutputPath,
                new StockReportGeneratorOptions
                {
                    RowCount = mb51Options.RowCount,
                    Seed = parsed.Seed,
                    HeaderLanguage = parsed.HeaderLanguage,
                    SheetName = mb51Options.SheetName
                })
            {
                Format = parsed.Format,
                Mb51Options = mb51Options
            };
        }

        StockReportGeneratorOptions options = new()
        {
            RowCount = parsed.RowCount,
            Seed = parsed.Seed,
            HeaderLanguage = parsed.HeaderLanguage,
            SheetName = parsed.SheetName ?? "Stock"
        };
        options.EnsureValid();

        return new ParsedStockReportGeneratorArguments(parsed.OutputPath, options);
    }
}
