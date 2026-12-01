using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.MaterialDocuments;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.App.Localization;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;
using StockConsumptionPlanner.Tests.Localization;
using StockReportGenerator;

namespace StockConsumptionPlanner.Tests.Features.MaterialDocuments;

public sealed class MaterialDocumentImportPageTests : BunitContext
{
    private const int SampleRows = 9;
    private const string MapView = ".mb51-mapping-card";
    private const string Dialog = ".stock-mapping-dialog";
    private const string ImportButton = ".mb51-import-button";

    public MaterialDocumentImportPageTests()
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(
        PlannerCultures.Ukrainian,
        "Імпорт документів матеріалів SAP (MB51, .xlsx)",
        "У цьому сеансі ще нічого не імпортовано.")]
    [InlineData(
        PlannerCultures.English,
        "Import SAP material documents (MB51, .xlsx)",
        "No file has been imported in this session yet.")]
    public async Task InitialRender_ShowsHeadingAndEmptySummary(
        string culture,
        string heading,
        string empty)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await ImportMaterialDocumentsHandlerTests
            .StartHostAsync();

        IRenderedComponent<MaterialDocumentImportPage> page = RenderPage(host);

        Assert.Equal(heading, page.Find("h1").TextContent.Trim());
        Assert.Equal(empty, page.Find(".mb51-summary-empty").TextContent.Trim());
        Assert.Empty(page.FindAll(MapView));
        Assert.True(page.Find("#mb51SheetSelector").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(PlannerCultures.Ukrainian, "Обов’язкові: 11/11", "Зіставити стовпці")]
    [InlineData(PlannerCultures.English, "Required: 11/11", "Map columns")]
    public async Task Upload_SuggestsEveryRequiredField_AndEnablesImport(
        string culture,
        string requiredPill,
        string mapButton)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await ImportMaterialDocumentsHandlerTests
            .StartHostAsync();
        IRenderedComponent<MaterialDocumentImportPage> page = RenderPage(host);

        Upload(page);

        page.WaitForElement(MapView);
        Assert.Equal(
            requiredPill,
            page.Find($"{MapView} .mapping-pill-required").TextContent.Trim());
        Assert.Equal(mapButton, page.Find($"{MapView} .import-map-button").TextContent.Trim());
        Assert.Equal(11, page.FindAll($"{MapView} .mapping-grid-required .mapping-card").Count);
        Assert.False(page.Find(ImportButton).HasAttribute("disabled"));
        Assert.Equal(["mb51.xlsx"], page.FindAll(".import-file-pill")
            .Select(pill => pill.TextContent.Trim()));
    }

    [Theory]
    [InlineData(PlannerCultures.Ukrainian, "Зіставлення стовпців — mb51.xlsx / MB51", "Кількість")]
    [InlineData(PlannerCultures.English, "Column mapping — mb51.xlsx / MB51", "Quantity")]
    public async Task MappingDialog_ListsMb51Fields_AndMapClosesIt(
        string culture,
        string title,
        string quantityField)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await ImportMaterialDocumentsHandlerTests
            .StartHostAsync();
        IRenderedComponent<MaterialDocumentImportPage> page = RenderPage(host);
        Upload(page);
        page.WaitForElement(MapView);

        page.Find($"{MapView} .import-map-button").Click();
        page.WaitForElement(Dialog);

        Assert.Equal(title, page.Find("#mappingDialogTitle").TextContent.Trim());
        Assert.Contains(quantityField, page.Find(Dialog).TextContent);
        page.Find(".modal-footer .btn-primary").Click();
        Assert.Empty(page.FindAll(Dialog));
    }

    [Theory]
    [InlineData(
        PlannerCultures.Ukrainian,
        "Додано",
        "Документ / позиція / рік",
        "Поле «Матеріал» є обов’язковим.")]
    [InlineData(
        PlannerCultures.English,
        "Inserted",
        "Material document / item / year",
        "Material is required.")]
    public async Task Import_ShowsSummaryCountersAndLocalizedRowErrors(
        string culture,
        string insertedLabel,
        string duplicateField,
        string missingMaterial)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await ImportMaterialDocumentsHandlerTests
            .StartHostAsync();
        IRenderedComponent<MaterialDocumentImportPage> page = RenderPage(host);
        Upload(page);
        page.WaitForElement(MapView);

        page.Find(ImportButton).Click();

        page.WaitForElement(".mb51-summary-inserted");
        Assert.Equal(SampleRows - 1, Counter(page, "inserted"));
        Assert.Equal(0, Counter(page, "updated"));
        Assert.Equal(0, Counter(page, "skipped"));
        Assert.Equal(Mb51WorkbookGenerator.ErrorRowCount + 1, Counter(page, "errors"));
        Assert.Contains(insertedLabel, page.Find(".mb51-summary-inserted").TextContent);
        List<IElement> errorRows = page.FindAll(".import-errors-card tbody tr").ToList();
        Assert.Equal(4, errorRows.Count);
        Assert.Equal(duplicateField, errorRows[0].Children[1].TextContent.Trim());
        Assert.Contains(errorRows, row => row.Children[3].TextContent.Trim() == missingMaterial);
        Assert.Equal(
            SampleRows - 1,
            await host.Get<IMaterialDocumentRepository>().CountAsync());
    }

    [Fact]
    public async Task ImportingTheSameFileAgain_ReportsSkippedRows()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await ImportMaterialDocumentsHandlerTests
            .StartHostAsync();
        IRenderedComponent<MaterialDocumentImportPage> page = RenderPage(host);
        Upload(page);
        page.WaitForElement(MapView);
        page.Find(ImportButton).Click();
        page.WaitForElement(".mb51-summary-inserted");

        page.Find(ImportButton).Click();

        page.WaitForAssertion(() => Assert.Equal(SampleRows - 1, Counter(page, "skipped")));
        Assert.Equal(0, Counter(page, "inserted"));
        Assert.Equal(0, Counter(page, "updated"));
    }

    [Fact]
    public async Task Cancel_ClearsTheUpload()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await ImportMaterialDocumentsHandlerTests
            .StartHostAsync();
        IRenderedComponent<MaterialDocumentImportPage> page = RenderPage(host);
        Upload(page);
        page.WaitForElement(MapView);

        page.Find($"{MapView} .import-cancel-button").Click();

        Assert.Empty(page.FindAll(MapView));
        Assert.Empty(page.FindAll(".import-file-pill"));
    }

    private static int Counter(IRenderedComponent<MaterialDocumentImportPage> page, string name)
    {
        return int.Parse(page.Find($".mb51-summary-{name} .mb51-summary-value").TextContent.Trim());
    }

    private static void Upload(IRenderedComponent<MaterialDocumentImportPage> page)
    {
        using MemoryStream workbook = new();
        Mb51WorkbookGenerator.Generate(workbook, new Mb51GeneratorOptions
        {
            RowCount = SampleRows,
            Seed = 11,
            IncludeErrorRows = true
        });
        page.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromBinary(workbook.ToArray(), "mb51.xlsx"));
    }

    private IRenderedComponent<MaterialDocumentImportPage> RenderPage(ConsumptionPlanTestHost host)
    {
        Services.AddFallbackServiceProvider(host.Services);
        return Render<MaterialDocumentImportPage>();
    }
}
