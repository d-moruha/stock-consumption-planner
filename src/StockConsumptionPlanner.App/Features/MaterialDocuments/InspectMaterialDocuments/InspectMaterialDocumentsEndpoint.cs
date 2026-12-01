using StockConsumptionPlanner.App.Features.Shared.ExcelImport;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.InspectMaterialDocuments;

public static class InspectMaterialDocumentsEndpoint
{
    public static IEndpointRouteBuilder MapInspectMaterialDocumentsEndpoint(
        this IEndpointRouteBuilder group)
    {
        group.MapPost("/inspect", HandleAsync);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        HttpRequest request,
        IMb51ExcelInspector inspector,
        CancellationToken cancellationToken)
    {
        (ExcelUploadForm? upload, IResult? error) =
            await ExcelImportForm.ReadAsync(request, cancellationToken);
        if (upload is null)
        {
            return error!;
        }

        ExcelInspectOptions options = ExcelImportForm.ReadInspectOptions(request, upload.Form);

        try
        {
            using MemoryStream memoryStream =
                await ExcelImportForm.CopyToMemoryAsync(upload.File, cancellationToken);
            Mb51InspectionDto inspection = inspector.Inspect(
                memoryStream,
                upload.File.FileName,
                options.SheetName,
                options.HeaderRowNumber,
                options.DataStartRowNumber);
            return Results.Ok(inspection);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(
                new { error = $"Failed to inspect Excel file: {ex.Message}" });
        }
    }
}
