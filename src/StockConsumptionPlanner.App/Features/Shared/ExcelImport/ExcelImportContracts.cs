namespace StockConsumptionPlanner.App.Features.Shared.ExcelImport;

public sealed record DetectedExcelColumnDto(
    int ColumnIndex,
    string ColumnLetter,
    string HeaderText,
    IReadOnlyList<string> SampleValues);

public sealed record ExcelPreviewRowDto(
    int RowNumber,
    IReadOnlyList<string> Cells);

public sealed record ImportFieldDescriptor<TField>(
    TField Field,
    string Name,
    string Description,
    string TypeName,
    bool IsRequired)
    where TField : struct, Enum
{
    public string Key => Field.ToString();
}

public sealed record ImportPreviewIssue(
    int RowNumber,
    int ColumnIndex,
    string Message);

public sealed record ImportRowErrorView(
    int RowNumber,
    string FieldName,
    string? RawValue,
    string Message);

public sealed record MappingCardView(string TargetName, string? ColumnLetter, string? SourceHeader)
{
    public bool IsMapped => ColumnLetter is not null;
}
