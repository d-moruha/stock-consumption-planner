namespace StockReportGenerator;

public sealed record ParsedStockReportGeneratorArguments(
    string OutputPath,
    StockReportGeneratorOptions Options)
{
    public GeneratorFormat Format { get; init; } = GeneratorFormat.Stock;

    public Mb51GeneratorOptions? Mb51Options { get; init; }
}
