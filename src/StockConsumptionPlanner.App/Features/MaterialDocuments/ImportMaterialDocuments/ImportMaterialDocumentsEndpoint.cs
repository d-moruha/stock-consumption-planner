using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.App.Features.Shared.ExcelImport;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.ImportMaterialDocuments;

public static class ImportMaterialDocumentsEndpoint
{
    public static IEndpointRouteBuilder MapImportMaterialDocumentsEndpoint(
        this IEndpointRouteBuilder group)
    {
        group.MapPost("/import", HandleAsync);
        return group;
    }

    public static bool TryDeserializeMapping(
        string? rawJson,
        out Mb51ColumnMappingDto? mapping,
        out string? error)
    {
        mapping = null;
        if (!ColumnMappingJson.TryParse<Mb51Field>(
                rawJson,
                Mb51FieldCatalog.TryParseFieldKey,
                "MB51",
                out ParsedColumnMapping<Mb51Field>? parsed,
                out error) ||
            parsed is null)
        {
            return false;
        }

        mapping = new Mb51ColumnMappingDto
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
        IMaterialDocumentImporter importer,
        CancellationToken cancellationToken)
    {
        (ExcelUploadForm? upload, IResult? uploadError) =
            await ExcelImportForm.ReadAsync(request, cancellationToken);
        if (upload is null)
        {
            return uploadError!;
        }

        string? mappingJson = ExcelImportForm.ReadValue(request, upload.Form, "mapping");
        if (!TryDeserializeMapping(
                mappingJson,
                out Mb51ColumnMappingDto? mapping,
                out string? error) ||
            mapping is null)
        {
            return Results.BadRequest(new { error = error ?? "Invalid column mapping." });
        }

        try
        {
            using MemoryStream memoryStream =
                await ExcelImportForm.CopyToMemoryAsync(upload.File, cancellationToken);
            Mb51ImportResultDto result = await importer.ImportAsync(
                memoryStream,
                upload.File.FileName,
                mapping,
                cancellationToken);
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
