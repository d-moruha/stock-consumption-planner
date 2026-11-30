using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.StockReport;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.App.Localization;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;
using StockConsumptionPlanner.Tests.Localization;
using static StockConsumptionPlanner.Tests.Features.ConsumptionPlans.ConsumptionPlanTestHost;

namespace StockConsumptionPlanner.Tests.Features.StockReport;

public sealed class StockImportPageStoredReportTests : BunitContext
{
    private const string Rows = ".stock-report-card tbody tr";
    private const string Pager = ".stock-report-card .stock-report-pager";
    private const string PreviousButton = Pager + " .stock-report-previous";
    private const string NextButton = Pager + " .stock-report-next";

    private static readonly DateTimeOffset November10 = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan SearchTimeout = TimeSpan.FromSeconds(5);

    public StockImportPageStoredReportTests()
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task StoredReport_RendersOnePage_AndPagesThroughTheReport()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        await host.ImportAsync(CreateItems(120));

        IRenderedComponent<StockImportPage> page = RenderPage(host);

        page.WaitForAssertion(() =>
            Assert.Equal(StockReportItemsPage.DefaultPageSize, page.FindAll(Rows).Count));
        Assert.Equal("Rows 1–50 of 120", RangeLabel(page));
        Assert.Equal("120 rows", page.Find(".stock-report-card .mapping-pill-required").TextContent.Trim());
        Assert.True(page.Find(PreviousButton).HasAttribute("disabled"));
        Assert.False(page.Find(NextButton).HasAttribute("disabled"));

        page.Find(NextButton).Click();
        page.WaitForAssertion(() => Assert.Equal("Rows 51–100 of 120", RangeLabel(page)));
        Assert.Equal("52", FirstCellOfFirstRow(page));
        Assert.False(page.Find(PreviousButton).HasAttribute("disabled"));

        page.Find(NextButton).Click();
        page.WaitForAssertion(() => Assert.Equal("Rows 101–120 of 120", RangeLabel(page)));
        Assert.Equal(20, page.FindAll(Rows).Count);
        Assert.True(page.Find(NextButton).HasAttribute("disabled"));

        page.Find(PreviousButton).Click();
        page.WaitForAssertion(() => Assert.Equal("Rows 51–100 of 120", RangeLabel(page)));
    }

    [Fact]
    public async Task Search_IsDebounced_AndRestartsFromTheFirstPage()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        await host.ImportAsync(CreateItems(120));
        IRenderedComponent<StockImportPage> page = RenderPage(host);

        page.Find(NextButton).Click();
        page.WaitForAssertion(() => Assert.Equal("Rows 51–100 of 120", RangeLabel(page)));

        page.Find("#storedReportSearch").Input("4900000077");
        Assert.Equal("Rows 51–100 of 120", RangeLabel(page));

        page.WaitForAssertion(
            () => Assert.Equal("Rows 1–1 of 1", RangeLabel(page)),
            SearchTimeout);
        Assert.Equal("78", FirstCellOfFirstRow(page));
        Assert.Contains("(showing 1)", page.Find(".stock-report-card .card-body.bg-light").TextContent);

        page.Find("#storedReportSearch").Input(string.Empty);
        page.WaitForAssertion(
            () => Assert.Equal("Rows 1–50 of 120", RangeLabel(page)),
            SearchTimeout);
    }

    [Fact]
    public async Task Search_WithoutMatches_KeepsTheReportAndDisablesPaging()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        await host.ImportAsync(CreateItems(3));
        IRenderedComponent<StockImportPage> page = RenderPage(host);

        page.Find("#storedReportSearch").Input("missing");

        page.WaitForAssertion(() => Assert.Empty(page.FindAll(Rows)), SearchTimeout);
        Assert.Equal(string.Empty, RangeLabel(page));
        Assert.Contains("(showing 0)", page.Find(".stock-report-card .card-body.bg-light").TextContent);
        Assert.True(page.Find(PreviousButton).HasAttribute("disabled"));
        Assert.True(page.Find(NextButton).HasAttribute("disabled"));
    }

    private static StockReportItem[] CreateItems(int count)
    {
        return Enumerable.Range(1, count)
            .Select(idx => Stock($"4900{idx:D6}", 1m, sourceRow: idx + 1))
            .ToArray();
    }

    private static string RangeLabel(IRenderedComponent<StockImportPage> page)
    {
        return page.Find($"{Pager} > span").TextContent.Trim();
    }

    private static string FirstCellOfFirstRow(IRenderedComponent<StockImportPage> page)
    {
        IElement firstRow = page.FindAll(Rows)[0];
        return firstRow.QuerySelector("td")!.TextContent.Trim();
    }

    private IRenderedComponent<StockImportPage> RenderPage(ConsumptionPlanTestHost host)
    {
        Services.AddFallbackServiceProvider(host.Services);
        return Render<StockImportPage>();
    }
}
