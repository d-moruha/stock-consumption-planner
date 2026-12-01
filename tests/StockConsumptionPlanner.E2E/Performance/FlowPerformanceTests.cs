using Xunit.Abstractions;
using StockConsumptionPlanner.E2E.Infrastructure;
using StockConsumptionPlanner.E2E.Scenarios;

namespace StockConsumptionPlanner.E2E.Performance;

[Collection(EndToEndCollection.Name)]
[Trait("Suite", "Performance")]
public sealed class FlowPerformanceTests
{
    private const int ImportRows = 50;

    private const int PlanRows = 5;

    private static readonly TimeSpan ImportBudget = TimeSpan.FromSeconds(20);

    private static readonly TimeSpan PlanBudget = TimeSpan.FromSeconds(15);

    private readonly PlaywrightFixture _playwright;

    private readonly ITestOutputHelper _output;

    public FlowPerformanceTests(PlaywrightFixture playwright, ITestOutputHelper output)
    {
        _playwright = playwright;
        _output = output;
    }

    [Fact]
    public async Task Import_UkrainianReport_FinishesWithinBudget()
    {
        await using PlannerAppHost app = await PlannerAppHost.StartAsync();
        await using BrowserSession session =
            await BrowserSession.OpenAsync(_playwright.Playwright, BrowserSupport.Chrome);
        using StockReportFixture workbook = StockReportFixture.Create(ImportRows);
        StockImportMeasurement imported = null!;
        await PlannerUi.ExecuteAsync(session.Page, async () =>
        {
            imported = await StockImportScenario.ImportAsync(
                session.Page,
                app.BaseUrl,
                workbook.Path,
                ImportRows);
        });
        Report("stock-import", ImportRows, imported.Elapsed, ImportBudget);
    }

    [Fact]
    public async Task Plans_CreateUpdateDelete_FinishesWithinBudget()
    {
        await using PlannerAppHost app = await PlannerAppHost.StartAsync();
        await using BrowserSession session =
            await BrowserSession.OpenAsync(_playwright.Playwright, BrowserSupport.Chrome);
        using StockReportFixture workbook = StockReportFixture.Create(PlanRows);
        TimeSpan elapsed = TimeSpan.Zero;
        await PlannerUi.ExecuteAsync(session.Page, async () =>
        {
            StockImportMeasurement imported = await StockImportScenario.ImportAsync(
                session.Page,
                app.BaseUrl,
                workbook.Path,
                PlanRows);
            elapsed = await ConsumptionPlanScenario.CreateUpdateDeleteAsync(
                session.Page,
                app.BaseUrl,
                imported.Stock);
        });
        Report("consumption-plan", PlanRows, elapsed, PlanBudget);
    }

    private void Report(string flow, int rows, TimeSpan elapsed, TimeSpan budget)
    {
        string message =
            $"PERFORMANCE {flow} rows={rows} elapsed_ms={elapsed.TotalMilliseconds:0} " +
            $"budget_ms={budget.TotalMilliseconds:0} browser=chrome";
        _output.WriteLine(message);
        Console.WriteLine(message);
        Assert.True(elapsed <= budget, message);
    }
}
