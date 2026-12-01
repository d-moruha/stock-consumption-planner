using System.Text.Json;

namespace StockConsumptionPlanner.E2E.Infrastructure;

internal sealed record ImportedStockRow(
    int SourceRowNumber,
    string MaterialDocumentNumber,
    decimal TotalStockQuantity);

internal sealed record CurrentStockSnapshot(
    int TotalRows,
    IReadOnlyList<ImportedStockRow> Items);

internal static class CurrentStockReader
{
    public static async Task<CurrentStockSnapshot> ReadAsync(string baseUrl)
    {
        using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(30) };
        using HttpResponseMessage response = await client.GetAsync(
            baseUrl + "/api/stock-reports/current");
        response.EnsureSuccessStatusCode();
        await using Stream stream = await response.Content.ReadAsStreamAsync();
        using JsonDocument document = await JsonDocument.ParseAsync(stream);
        JsonElement root = document.RootElement;
        int totalRows = root.GetProperty("totalRows").GetInt32();
        List<ImportedStockRow> items = [];
        foreach (JsonElement item in root.GetProperty("items").EnumerateArray())
        {
            items.Add(new ImportedStockRow(
                item.GetProperty("sourceRowNumber").GetInt32(),
                item.GetProperty("materialDocumentNumber").GetString() ?? string.Empty,
                item.GetProperty("totalStockQuantity").GetDecimal()));
        }

        return new CurrentStockSnapshot(totalRows, items);
    }
}
