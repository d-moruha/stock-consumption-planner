using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.ImportMaterialDocuments;

public interface IMaterialDocumentImporter
{
    Task<Mb51ImportResultDto> ImportAsync(
        Stream excelStream,
        string fileName,
        Mb51ColumnMappingDto mapping,
        CancellationToken cancellationToken = default);
}

public sealed class ImportMaterialDocumentsHandler(
    IMb51ExcelParser parser,
    IMaterialDocumentRepository repository,
    TimeProvider timeProvider) : IMaterialDocumentImporter
{
    public async Task<Mb51ImportResultDto> ImportAsync(
        Stream excelStream,
        string fileName,
        Mb51ColumnMappingDto mapping,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(excelStream);
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(mapping);

        Mb51ParseResult parsed = parser.Parse(excelStream, mapping);
        Mb51UpsertResult saved = await repository.UpsertAsync(
            parsed.Records,
            fileName,
            cancellationToken);

        return new Mb51ImportResultDto(
            fileName,
            parsed.SheetName,
            timeProvider.GetUtcNow(),
            parsed.TotalRowsProcessed,
            saved.Inserted,
            saved.Updated,
            saved.Skipped,
            parsed.ErrorRowCount,
            parsed.IgnoredColumnIndices,
            parsed.Errors);
    }
}
