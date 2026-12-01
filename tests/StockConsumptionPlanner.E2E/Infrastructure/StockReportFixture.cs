using StockReportGenerator;

namespace StockConsumptionPlanner.E2E.Infrastructure;

internal sealed class StockReportFixture : IDisposable
{
    private StockReportFixture(string path)
    {
        Path = path;
    }

    public string Path { get; }

    public static StockReportFixture Create(int rowCount)
    {
        string path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"scp-e2e-{Guid.NewGuid():N}.xlsx");
        StockReportWorkbookGenerator.WriteFile(
            path,
            new StockReportGeneratorOptions
            {
                RowCount = rowCount,
                Seed = 42,
                HeaderLanguage = StockReportHeaderLanguage.Ukrainian,
                SheetName = "Stock"
            });
        return new StockReportFixture(path);
    }

    public void Dispose()
    {
        try
        {
            if (File.Exists(Path))
            {
                File.Delete(Path);
            }
        }
        catch (IOException)
        {
        }
    }
}
