using System.Text.Json.Serialization;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.ImportMaterialDocuments;

public sealed class Mb51ColumnMappingDto
{
    public string? SheetName { get; set; }

    public int HeaderRowNumber { get; set; } = 1;

    public int DataStartRowNumber { get; set; } = 2;

    public Dictionary<Mb51Field, int> FieldColumnMap { get; set; } = new();
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Mb51RowErrorCode
{
    Required = 0,
    TooLong = 1,
    InvalidValue = 2,
    TooManyDecimals = 3,
    DuplicateKey = 4
}

public sealed record Mb51RowErrorDto(
    int RowNumber,
    string Field,
    string? RawValue,
    Mb51RowErrorCode Code,
    string Message)
{
    public IReadOnlyList<int> RelatedRowNumbers { get; init; } = [];
}

public sealed record Mb51ParseResult(
    string SheetName,
    int TotalRowsProcessed,
    IReadOnlyList<int> IgnoredColumnIndices,
    IReadOnlyList<Mb51Record> Records,
    IReadOnlyList<Mb51RowErrorDto> Errors)
{
    public int ErrorRowCount => Errors.Select(error => error.RowNumber).Distinct().Count();
}

public sealed record Mb51ImportResultDto(
    string SourceFileName,
    string SheetName,
    DateTimeOffset ImportedAtUtc,
    int TotalRowsProcessed,
    int Inserted,
    int Updated,
    int Skipped,
    int Errors,
    IReadOnlyList<int> IgnoredColumnIndices,
    IReadOnlyList<Mb51RowErrorDto> RowErrors);
