using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.StockReport;
using StockConsumptionPlanner.App.Localization;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;
using StockConsumptionPlanner.Tests.Localization;
using static StockConsumptionPlanner.Tests.Features.ConsumptionPlans.ConsumptionPlanTestHost;
using static StockConsumptionPlanner.Tests.Features.StockReport.StockImportPageMappingTests;

namespace StockConsumptionPlanner.Tests.Features.StockReport;

public sealed class StockImportPageStepsTests : BunitContext
{
    private const string Steps = ".import-step";
    private const string CompleteSteps = ".import-step.import-step-complete";
    private const string OpenButton = MapView + " .import-map-button";

    private static readonly DateTimeOffset November10 = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);

    public StockImportPageStepsTests()
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(PlannerCultures.Ukrainian, "Зіставити стовпці", "Змінити зіставлення")]
    [InlineData(PlannerCultures.English, "Map columns", "Edit map")]
    public async Task Upload_DoesNotOpenPopup_StepTwoButtonDoes(
        string culture,
        string openLabel,
        string editLabel)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);

        Upload(page);
        page.WaitForElement(MapView);

        Assert.Empty(page.FindAll(Dialog));
        Assert.Equal(openLabel, page.Find(OpenButton).TextContent.Trim());
        page.Find(OpenButton).Click();
        page.WaitForElement(Dialog);
        page.Find(".modal-footer .btn-primary").Click();
        Assert.Empty(page.FindAll(Dialog));
        Assert.Equal(editLabel, page.Find(OpenButton).TextContent.Trim());
    }

    [Fact]
    public async Task ReinspectAndSheetChange_DoNotOpenPopup()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page);
        page.WaitForElement(MapView);
        OpenPopup(page);
        page.Find(".modal-footer .btn-primary").Click();

        page.Find(".import-step-file .import-reinspect-button").Click();
        Assert.Empty(page.FindAll(Dialog));
        page.Find("#sheetSelector").Change("Stock");

        Assert.Empty(page.FindAll(Dialog));
        Assert.Equal("Map columns", page.Find(OpenButton).TextContent.Trim());
    }

    [Theory]
    [InlineData(
        PlannerCultures.Ukrainian,
        "Згорнути",
        "Розгорнути",
        "Згорнути крок",
        "Розгорнути крок")]
    [InlineData(PlannerCultures.English, "Collapse", "Expand", "Collapse step", "Expand step")]
    public async Task EachStep_CollapsesAndExpandsOnUserToggle(
        string culture,
        string collapse,
        string expand,
        string collapseLabel,
        string expandLabel)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page);
        page.WaitForElement(MapView);

        for (int step = 1; step <= 3; step++)
        {
            string body = $"#importStep{step}Body";
            Assert.False(page.Find(body).ClassList.Contains("d-none"));
            Assert.Equal("true", Toggle(page, step).GetAttribute("aria-expanded"));
            Assert.Equal($"importStep{step}Body", Toggle(page, step).GetAttribute("aria-controls"));
            Assert.Equal($"{collapseLabel} {step}", Toggle(page, step).GetAttribute("aria-label"));
            Assert.Contains(collapse, Toggle(page, step).TextContent);

            Toggle(page, step).Click();

            Assert.True(page.Find(body).ClassList.Contains("d-none"));
            Assert.Equal("false", Toggle(page, step).GetAttribute("aria-expanded"));
            Assert.Equal($"{expandLabel} {step}", Toggle(page, step).GetAttribute("aria-label"));
            Assert.Contains(expand, Toggle(page, step).TextContent);
            Assert.Equal(
                step,
                page.FindAll("[id^=importStep]").Count(element =>
                    element.ClassList.Contains("d-none")));
        }

        for (int step = 1; step <= 3; step++)
        {
            Toggle(page, step).Click();
            Assert.False(page.Find($"#importStep{step}Body").ClassList.Contains("d-none"));
        }
    }

    [Fact]
    public async Task CollapsedSteps_StayCollapsedAfterUploadMapAndImport()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Toggle(page, 1).Click();
        Toggle(page, 3).Click();

        Upload(page);
        page.WaitForElement(MapView);
        OpenPopup(page);
        page.Find(".modal-footer .btn-primary").Click();
        page.Find($"{MapView} .btn-primary").Click();
        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll(CompleteSteps).Count));

        Assert.True(page.Find("#importStep1Body").ClassList.Contains("d-none"));
        Assert.True(page.Find("#importStep3Body").ClassList.Contains("d-none"));
        Assert.False(page.Find("#importStep2Body").ClassList.Contains("d-none"));
    }

    [Theory]
    [InlineData(PlannerCultures.Ukrainian, "Готово")]
    [InlineData(PlannerCultures.English, "Done")]
    public async Task CompletedSteps_AreHighlighted(string culture, string done)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Assert.Empty(page.FindAll(CompleteSteps));
        Assert.Empty(page.FindAll(".import-step-done"));

        Upload(page, withTotalValueHeader: false);
        page.WaitForElement(MapView);
        Assert.Equal([true, false, false], StepCompletion(page));

        OpenPopup(page);
        page.FindAll(".stock-mapping-preview thead tr:first-child select")[6]
            .Change("TotalStockValue");
        page.Find(".modal-footer .btn-primary").Click();
        Assert.Equal([true, true, false], StepCompletion(page));

        page.Find($"{MapView} .btn-primary").Click();
        page.WaitForAssertion(() => Assert.Equal([true, true, true], StepCompletion(page)));
        Assert.All(
            page.FindAll(".import-step-done"),
            badge => Assert.Equal($"✓ {done}", badge.TextContent.Trim()));
    }

    [Fact]
    public async Task StepHeaders_KeepOnlyTheToggle_AndActionsSitInTheFooter()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page);
        page.WaitForElement(MapView);

        Assert.Equal(["report.xlsx"], FilePills(page));
        AssertHeaderHasOnlyTheToggle(page, ".import-step-file");
        Assert.Equal(
            "Re-inspect Sheet & Headers",
            page.Find(".import-step-file .card-footer button").TextContent.Trim());
        AssertHeaderHasOnlyTheToggle(page, MapView);
        AssertHeaderHasOnlyTheToggle(page, ".stock-report-card");
        Assert.Empty(page.FindAll(".stock-report-card .card-footer"));

        OpenPopup(page);
        page.Find(".modal-footer .btn-primary").Click();
        page.Find($"{MapView} .btn-primary").Click();
        page.WaitForAssertion(() =>
            Assert.Equal(2, page.FindAll(".stock-report-card tbody tr").Count));

        AssertHeaderHasOnlyTheToggle(page, ".stock-report-card");
        Assert.Equal(
            "Clear",
            page.Find(".stock-report-card .card-footer button").TextContent.Trim());
        Assert.Equal(
            "Search material, document, description...",
            page.Find("#storedReportSearch").GetAttribute("placeholder"));
        Assert.Equal(
            "2 rows",
            page.Find(".stock-report-card .mapping-pill-required").TextContent.Trim());
    }

    [Fact]
    public async Task StoredReport_HighlightsStepThreeOnLoad()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        await host.ImportAsync(Stock("0049000001", 10m, sourceRow: 2));

        IRenderedComponent<StockImportPage> page = RenderPage(host);

        IElement step = Assert.Single(page.FindAll(CompleteSteps));
        Assert.True(step.ClassList.Contains("stock-report-card"));
    }

    private static void AssertHeaderHasOnlyTheToggle(
        IRenderedComponent<StockImportPage> page,
        string step)
    {
        IElement toggle = Assert.Single(page.FindAll($"{step} .card-header button"));
        Assert.Contains("import-step-toggle", toggle.ClassList);
    }

    private static List<string> FilePills(IRenderedComponent<StockImportPage> page)
    {
        return page.FindAll(".import-file-pill").Select(pill => pill.TextContent.Trim()).ToList();
    }

    private static IElement Toggle(IRenderedComponent<StockImportPage> page, int step)
    {
        return page.Find($"button.import-step-toggle[aria-controls=importStep{step}Body]");
    }

    private static List<bool> StepCompletion(IRenderedComponent<StockImportPage> page)
    {
        return page.FindAll(Steps)
            .Select(step => step.ClassList.Contains("import-step-complete"))
            .ToList();
    }

    private IRenderedComponent<StockImportPage> RenderPage(ConsumptionPlanTestHost host)
    {
        Services.AddFallbackServiceProvider(host.Services);
        return Render<StockImportPage>();
    }
}
