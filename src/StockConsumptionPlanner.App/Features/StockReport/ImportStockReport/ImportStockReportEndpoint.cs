using StockConsumptionPlanner.App.Features.Shared.ExcelImport;
using StockConsumptionPlanner.App.Features.StockReport.Shared;

namespace StockConsumptionPlanner.App.Features.StockReport.ImportStockReport;

public static class ImportStockReportEndpoint
{
    public static IEndpointRouteBuilder MapImportStockReportEndpoint(this IEndpointRouteBuilder group)
    {
        group.MapPost("/import", HandleAsync);
        return group;
    }

    public static bool TryDeserializeMapping(
        string? rawJson,
        out StockReportColumnMappingDto? mapping,
        out string? error)
    {
        mapping = null;
        if (!ColumnMappingJson.TryParse<StockReportField>(
                rawJson,
                StockReportFieldCatalog.TryParseFieldKey,
                "stock report",
                out ParsedColumnMapping<StockReportField>? parsed,
                out error) ||
            parsed is null)
        {
            return false;
        }

        mapping = new StockReportColumnMappingDto
        {
            SheetName = parsed.SheetName,
            HeaderRowNumber = parsed.HeaderRowNumber,
            DataStartRowNumber = parsed.DataStartRowNumber,
            FieldColumnMap = parsed.FieldColumnMap
        };
        return true;
    }

    private static async Task<IResult> HandleAsync(
        HttpRequest request,
        IStockReportExcelParser parser,
        IStockReportRepository repository,
        CancellationToken cancellationToken)
    {
        (ExcelUploadForm? upload, IResult? uploadError) =
            await ExcelImportForm.ReadAsync(request, cancellationToken);
        if (upload is null)
        {
            return uploadError!;
        }

        string? mappingJson = upload.Form.TryGetValue("mapping", out var mappingValues)
            ? mappingValues.FirstOrDefault()
            : null;

        if (!TryDeserializeMapping(
                mappingJson,
                out StockReportColumnMappingDto? mapping,
                out string? mappingError) ||
            mapping is null)
        {
            return Results.BadRequest(new { error = mappingError ?? "Invalid column mapping." });
        }

        try
        {
            using MemoryStream memoryStream =
                await ExcelImportForm.CopyToMemoryAsync(upload.File, cancellationToken);

            StockReportImportResultDto result =
                parser.Parse(memoryStream, upload.File.FileName, mapping);

            StockReportBatch batch = result.ToBatch();

            await repository.SaveCurrentAsync(batch, cancellationToken);

            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new { error = $"Failed to import Excel file: {ex.Message}" });
        }
    }
}
