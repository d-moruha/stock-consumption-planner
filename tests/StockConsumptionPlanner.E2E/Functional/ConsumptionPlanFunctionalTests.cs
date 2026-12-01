using StockConsumptionPlanner.E2E.Infrastructure;
using StockConsumptionPlanner.E2E.Scenarios;

namespace StockConsumptionPlanner.E2E.Functional;

[Collection(EndToEndCollection.Name)]
[Trait("Suite", "Functional")]
public sealed class ConsumptionPlanFunctionalTests
{
    private const int RowCount = 5;

    private readonly PlaywrightFixture _playwright;

    public ConsumptionPlanFunctionalTests(PlaywrightFixture playwright)
    {
        _playwright = playwright;
    }

    public static IEnumerable<object[]> Browsers()
    {
        return BrowserSupport.FunctionalChannels();
    }

    [Theory]
    [MemberData(nameof(Browsers))]
    public async Task Plans_CreateUpdateDelete_RoundTripsAgainstImportedStock(string channel)
    {
        await using PlannerAppHost app = await PlannerAppHost.StartAsync();
        await using BrowserSession session =
            await BrowserSession.OpenAsync(_playwright.Playwright, channel);
        using StockReportFixture workbook = StockReportFixture.Create(RowCount);
        await PlannerUi.ExecuteAsync(session.Page, async () =>
        {
            StockImportMeasurement imported = await StockImportScenario.ImportAsync(
                session.Page,
                app.BaseUrl,
                workbook.Path,
                RowCount);
            await ConsumptionPlanScenario.CreateUpdateDeleteAsync(
                session.Page,
                app.BaseUrl,
                imported.Stock);
        });
    }
}
