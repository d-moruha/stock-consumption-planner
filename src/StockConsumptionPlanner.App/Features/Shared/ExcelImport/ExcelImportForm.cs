namespace StockConsumptionPlanner.App.Features.Shared.ExcelImport;

public sealed record ExcelUploadForm(IFormCollection Form, IFormFile File);

public sealed record ExcelInspectOptions(
    string? SheetName,
    int HeaderRowNumber,
    int? DataStartRowNumber);

public static class ExcelImportForm
{
    public static async Task<(ExcelUploadForm? Upload, IResult? Error)> ReadAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!request.HasFormContentType)
        {
            return (
                null,
                Results.BadRequest(new { error = "Expected multipart/form-data request." }));
        }

        IFormCollection form = await request.ReadFormAsync(cancellationToken);
        IFormFile? file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
        if (file is null || file.Length == 0)
        {
            return (null, Results.BadRequest(new { error = "An .xlsx file is required." }));
        }

        return (new ExcelUploadForm(form, file), null);
    }

    public static async Task<MemoryStream> CopyToMemoryAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);

        await using Stream stream = file.OpenReadStream();
        MemoryStream memoryStream = new();
        await stream.CopyToAsync(memoryStream, cancellationToken);
        memoryStream.Position = 0;
        return memoryStream;
    }

    public static string? ReadValue(HttpRequest request, IFormCollection form, string name)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(form);

        return form.TryGetValue(name, out var values)
            ? values.FirstOrDefault()
            : request.Query[name].FirstOrDefault();
    }

    public static ExcelInspectOptions ReadInspectOptions(HttpRequest request, IFormCollection form)
    {
        string? sheetName = ReadValue(request, form, "sheetName");

        int headerRowNumber = 1;
        string? rawHeaderRow = ReadValue(request, form, "headerRowNumber");
        if (!string.IsNullOrWhiteSpace(rawHeaderRow) &&
            int.TryParse(rawHeaderRow, out int parsedHeaderRow))
        {
            headerRowNumber = Math.Max(1, parsedHeaderRow);
        }

        int? dataStartRowNumber = null;
        string? rawDataStartRow = ReadValue(request, form, "dataStartRowNumber");
        if (!string.IsNullOrWhiteSpace(rawDataStartRow) &&
            int.TryParse(rawDataStartRow, out int parsedDataStart))
        {
            dataStartRowNumber = Math.Max(headerRowNumber + 1, parsedDataStart);
        }

        return new ExcelInspectOptions(sheetName, headerRowNumber, dataStartRowNumber);
    }
}
