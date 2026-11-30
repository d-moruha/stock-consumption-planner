using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.StockReport;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.App.Localization;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;
using StockConsumptionPlanner.Tests.Localization;
using static StockConsumptionPlanner.Tests.Features.ConsumptionPlans.ConsumptionPlanTestHost;

namespace StockConsumptionPlanner.Tests.Features.StockReport;

public sealed class StockImportPageMappingTests : BunitContext
{
    internal const string Dialog = ".stock-mapping-dialog";
    internal const string MapView = ".stock-mapping-card";
    private const string ColumnSelects = ".stock-mapping-preview thead tr:first-child select";

    private static readonly DateTimeOffset November10 = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);

    public StockImportPageMappingTests()
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task StepTwoButton_OpensPrefilledPopup()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);

        Upload(page);
        OpenPopup(page);

        Assert.Equal(9, page.FindAll(ColumnSelects).Count);
        Assert.Equal(2, page.FindAll(".stock-mapping-preview tbody tr").Count);
        Assert.False(page.Find(".modal-footer .btn-primary").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Map_ShowsConfiguredMapWithoutImporting()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page);
        OpenPopup(page);

        page.Find(".modal-footer .btn-primary").Click();

        Assert.Empty(page.FindAll(Dialog));
        Assert.Equal(
            "Step 2 — Configured Column Mapping",
            page.Find($"{MapView} .card-header .fw-semibold").TextContent.Trim());
        Assert.Empty(page.FindAll($"{MapView} .card-header button:not(.import-step-toggle)"));
        IReadOnlyList<IElement> cards =
            page.FindAll($"{MapView} .mapping-grid-required .mapping-card");
        Assert.Equal(StockReportFieldCatalog.Required.Count(), cards.Count);
        Assert.Equal(
            "[A] MaterialDocumentNumber → Material Document",
            Normalize(cards[0].TextContent));
        Assert.Empty(page.FindAll($"{MapView} .mapping-grid-optional"));
        Assert.Equal(
            ["Edit map", "Cancel", "Import Mapped Stock Report"],
            page.FindAll($"{MapView} .card-footer button").Select(b => b.TextContent.Trim()));
        Assert.Null(await host.Repository.GetCurrentAsync());
    }

    [Fact]
    public async Task Import_FromConfiguredMap_StoresReportAndKeepsMap()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page);
        OpenPopup(page);
        page.Find(".modal-footer .btn-primary").Click();

        page.Find($"{MapView} .btn-primary").Click();

        page.WaitForAssertion(() => Assert.Equal(
            2,
            page.FindAll(".stock-report-card tbody tr").Count));
        Assert.Single(page.FindAll(MapView));
        StockReportBatch? stored = await host.Repository.GetCurrentAsync();
        Assert.Equal(2, stored?.TotalRows);
        Assert.Equal("Vendor A", stored?.Items[0].VendorName);
    }

    [Fact]
    public async Task EditMap_ReopensWithCurrentAssignmentsAndCancelKeepsThem()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page);
        OpenPopup(page);
        page.FindAll(ColumnSelects)[7].Change(string.Empty);
        page.Find(".modal-footer .btn-primary").Click();

        page.Find($"{MapView} .import-map-button").Click();
        Assert.Equal(string.Empty, page.FindAll(ColumnSelects)[7].GetAttribute("value"));
        page.FindAll(ColumnSelects)[0].Change(string.Empty);
        page.Find(".modal-header .btn-close").Click();

        Assert.Empty(page.FindAll(Dialog));
        Assert.Contains(
            "[A] MaterialDocumentNumber → Material Document",
            page.FindAll($"{MapView} .mapping-card").Select(b => Normalize(b.TextContent)));
        Assert.DoesNotContain(
            "Vendor",
            page.Find($"{MapView} .card-body").TextContent);
        page.Find($"{MapView} .import-map-button").Click();
        Assert.Equal(
            nameof(StockReportField.MaterialDocumentNumber),
            page.FindAll(ColumnSelects)[0].GetAttribute("value"));
    }

    [Fact]
    public async Task CancelInConfiguredMap_DiscardsUploadAndKeepsStoredReport()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        await host.ImportAsync(Stock("0049000001", 10m, sourceRow: 2));
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page);
        OpenPopup(page);
        page.Find(".modal-footer .btn-primary").Click();

        page.Find($"{MapView} .import-cancel-button").Click();

        Assert.Empty(page.FindAll(MapView));
        Assert.Empty(page.FindAll(".card-header .badge.bg-primary"));
        Assert.True(page.Find("#sheetSelector").HasAttribute("disabled"));
        Assert.Single(page.FindAll(".stock-report-card tbody tr"));
        Assert.Equal(1, (await host.Repository.GetCurrentAsync())?.TotalRows);
    }

    [Fact]
    public async Task PopupCancelOnFirstOpen_ShowsAutoMappingWithImportDisabledWhenIncomplete()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync(November10);
        IRenderedComponent<StockImportPage> page = RenderPage(host);
        Upload(page, withTotalValueHeader: false);
        OpenPopup(page);

        page.Find(".modal-footer .btn-outline-secondary.btn:not(.btn-sm)").Click();

        Assert.Empty(page.FindAll(Dialog));
        Assert.True(page.Find($"{MapView} .btn-primary").HasAttribute("disabled"));
        IElement unmapped = Assert.Single(page.FindAll($"{MapView} .mapping-card-unmapped"));
        Assert.Contains("Total Value", unmapped.TextContent);
        Assert.Contains("Not mapped", unmapped.TextContent);
        Assert.DoesNotContain("[", unmapped.TextContent);
    }

    internal static void Upload(
        IRenderedComponent<StockImportPage> page,
        bool withTotalValueHeader = true)
    {
        using MemoryStream workbook = OpenXmlStockReportServiceTests.CreateSingleSheetWorkbook(
            "Stock",
            new Dictionary<int, IReadOnlyList<(int Column, object Value)>>
            {
                [1] =
                [
                    (1, "MaterialDocumentNumber"),
                    (2, "MaterialDocumentItem"),
                    (3, "MaterialDocumentYear"),
                    (4, "MaterialNumber"),
                    (5, "MaterialDescription"),
                    (6, "TotalStockQuantity"),
                    (7, withTotalValueHeader ? "TotalStockValue" : "Amount"),
                    (8, "VendorName"),
                    (9, "Comment")
                ],
                [2] =
                [
                    (1, "4900000001"), (2, "0001"), (3, 2026), (4, "MAT-1"), (5, "Cable"),
                    (6, 10.5), (7, 100.25), (8, "Vendor A"), (9, "x")
                ],
                [3] =
                [
                    (1, "4900000002"), (2, "0002"), (3, 2025), (4, "MAT-2"), (5, "Pipe"),
                    (6, 2), (7, 40), (8, "Vendor B"), (9, "y")
                ]
            });

        page.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromBinary(workbook.ToArray(), "report.xlsx"));
    }

    internal static void OpenPopup(IRenderedComponent<StockImportPage> page)
    {
        page.WaitForElement(MapView);
        Assert.Empty(page.FindAll(Dialog));
        page.Find($"{MapView} .import-map-button").Click();
        page.WaitForElement(Dialog);
    }

    private IRenderedComponent<StockImportPage> RenderPage(ConsumptionPlanTestHost host)
    {
        Services.AddFallbackServiceProvider(host.Services);
        return Render<StockImportPage>();
    }

    private static string Normalize(string text)
    {
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
