using StockConsumptionPlanner.E2E.Infrastructure;
using StockConsumptionPlanner.E2E.Scenarios;

namespace StockConsumptionPlanner.E2E.Functional;

[Collection(EndToEndCollection.Name)]
[Trait("Suite", "Functional")]
public sealed class StockImportFunctionalTests
{
    private const int RowCount = 5;

    private readonly PlaywrightFixture _playwright;

    public StockImportFunctionalTests(PlaywrightFixture playwright)
    {
        _playwright = playwright;
    }

    public static IEnumerable<object[]> Browsers()
    {
        return BrowserSupport.FunctionalChannels();
    }

    [Theory]
    [MemberData(nameof(Browsers))]
    public async Task Import_UkrainianReport_MapsRequiredFieldsAndStoresRows(string channel)
    {
        await using PlannerAppHost app = await PlannerAppHost.StartAsync();
        await using BrowserSession session =
            await BrowserSession.OpenAsync(_playwright.Playwright, channel);
        using StockReportFixture workbook = StockReportFixture.Create(RowCount);
        await PlannerUi.ExecuteAsync(session.Page, () => StockImportScenario.ImportAsync(
            session.Page,
            app.BaseUrl,
            workbook.Path,
            RowCount));
    }
}
