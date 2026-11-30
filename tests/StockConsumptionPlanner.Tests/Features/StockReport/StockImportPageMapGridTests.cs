using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.StockReport;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.App.Localization;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;
using StockConsumptionPlanner.Tests.Localization;
using static StockConsumptionPlanner.Tests.Features.ConsumptionPlans.ConsumptionPlanTestHost;
using static StockConsumptionPlanner.Tests.Features.StockReport.StockImportPageMappingTests;

namespace StockConsumptionPlanner.Tests.Features.StockReport;

public sealed class StockImportPageMapGridTests : BunitContext
{
    private const string RequiredGrid = MapView + " .mapping-grid-required .mapping-card";
    private const string OptionalGrid = MapView + " .mapping-grid-optional .mapping-card";
    private const string OptionalToggle = MapView + " .mapping-optional-toggle";

    private static readonly DateTimeOffset November10 = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);

    public StockImportPageMapGridTests()
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(PlannerCultures.English, "Required: 7/7", "Optional: 1", "Ignored: 1")]
    [InlineData(PlannerCultures.Ukrainian, "Обов’язкові: 7/7", "Додаткові: 1", "Ігноруються: 1")]
    public async Task SummaryPills_UseTheRealMapping(
        string culture,
        string required,
        string optional,
        string ignored)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page);
        page.WaitForElement(MapView);

        Assert.Equal(7, StockReportFieldCatalog.Required.Count());
        Assert.Equal(required, Pill(page, "required"));
        Assert.Equal(optional, Pill(page, "optional"));
        Assert.Equal(ignored, Pill(page, "ignored"));
        Assert.Equal(
            StockReportFieldCatalog.Required.Count(),
            page.FindAll(RequiredGrid).Count);
    }

    [Fact]
    public async Task UnmappedRequiredField_StaysInTheGridWithoutAColumnLetter()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page, withTotalValueHeader: false);
        page.WaitForElement(MapView);

        Assert.Equal("Required: 6/7", Pill(page, "required"));
        IElement unmapped = Assert.Single(page.FindAll(MapView + " .mapping-card-unmapped"));
        Assert.Equal("Not mapped → Total Value", Normalize(unmapped.TextContent));
        Assert.DoesNotContain("[", unmapped.TextContent);
        Assert.True(page.Find(MapView + " .btn-primary").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(
        PlannerCultures.English,
        "Filter by column or field...",
        "Item",
        "Material Document Item")]
    [InlineData(
        PlannerCultures.Ukrainian,
        "Фільтр за стовпцем або полем...",
        "MaterialDocumentItem",
        "Позиція у док.мат")]
    public async Task Filter_MatchesColumnOrField_AndEmptyFilterShowsTheSection(
        string culture,
        string placeholder,
        string query,
        string expectedField)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page);
        page.WaitForElement(MapView);

        IElement filter = page.Find("#mapFilterInput");
        Assert.Equal(placeholder, filter.GetAttribute("placeholder"));
        filter.Input(query);

        IElement match = Assert.Single(page.FindAll(RequiredGrid));
        Assert.Contains(expectedField, match.TextContent);
        Assert.Empty(page.FindAll(OptionalGrid));

        filter.Input(string.Empty);
        Assert.Equal(7, page.FindAll(RequiredGrid).Count);
    }

    [Theory]
    [InlineData(PlannerCultures.English, "Show 1 more optional SAP fields ▾", "Vendor Name")]
    [InlineData(
        PlannerCultures.Ukrainian,
        "Показати ще 1 додаткових полів SAP ▾",
        "Ім`я постачальника")]
    public async Task OptionalFields_StayBehindTheToggle(
        string culture,
        string showLabel,
        string fieldName)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page);
        page.WaitForElement(MapView);

        IElement toggle = page.Find(OptionalToggle);
        Assert.Equal("false", toggle.GetAttribute("aria-expanded"));
        Assert.Equal(showLabel, toggle.TextContent.Trim());
        Assert.Empty(page.FindAll(OptionalGrid));

        toggle.Click();

        Assert.Equal("true", page.Find(OptionalToggle).GetAttribute("aria-expanded"));
        IElement card = Assert.Single(page.FindAll(OptionalGrid));
        Assert.Contains("[H]", card.TextContent);
        Assert.Contains("VendorName", card.TextContent);
        Assert.Contains(fieldName, card.TextContent);
        Assert.Equal(7, page.FindAll(RequiredGrid).Count);
    }

    [Fact]
    public async Task Actions_SitInTheFooter_AndTheHeaderKeepsOnlyTheToggle()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page);
        page.WaitForElement(MapView);

        Assert.Equal(
            ["button"],
            page.FindAll(MapView + " .card-header button")
                .Select(button => button.TagName.ToLowerInvariant()));
        Assert.Single(page.FindAll(MapView + " .card-header .import-step-toggle"));
        Assert.Equal(
            ["Map columns", "Cancel", "Import Mapped Stock Report"],
            page.FindAll(MapView + " .card-footer button")
                .Select(button => button.TextContent.Trim()));
        Assert.Contains(
            "btn-outline-secondary",
            page.Find(MapView + " .import-map-button").ClassList);
        Assert.False(page.Find(MapView + " .btn-primary").HasAttribute("disabled"));
    }

    private static string Pill(IRenderedComponent<StockImportPage> page, string kind)
    {
        return page.Find($"{MapView} .mapping-pill-{kind}").TextContent.Trim();
    }

    private static string Normalize(string text)
    {
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private IRenderedComponent<StockImportPage> RenderPage(ConsumptionPlanTestHost host)
    {
        Services.AddFallbackServiceProvider(host.Services);
        return Render<StockImportPage>();
    }
}
