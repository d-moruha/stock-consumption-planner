namespace StockReportGenerator;

internal sealed record ParsedGeneratorArguments(
    string OutputPath,
    int RowCount,
    int? Seed,
    StockReportHeaderLanguage HeaderLanguage,
    string? SheetName,
    GeneratorFormat Format,
    bool FormatSpecified,
    Mb51DateStyle DateStyle,
    bool IncludeErrorRows);
