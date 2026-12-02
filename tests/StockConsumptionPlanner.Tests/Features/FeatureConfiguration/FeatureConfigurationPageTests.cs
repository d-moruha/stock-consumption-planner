using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.FeatureConfiguration;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Localization;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;
using StockConsumptionPlanner.Tests.Localization;

namespace StockConsumptionPlanner.Tests.Features.FeatureConfiguration;

public sealed class FeatureConfigurationPageTests : BunitContext
{
    private const string Table = "#fulfillmentMovementTypesTable";
    private const string Save = "#fulfillmentSave";

    public FeatureConfigurationPageTests()
    {
        Services.AddLocalization();
    }

    [Theory]
    [InlineData(
        PlannerCultures.Ukrainian,
        "Налаштування функцій",
        "Виконання планів споживання",
        "Документи матеріалів ще не імпортовано")]
    [InlineData(
        PlannerCultures.English,
        "Feature configuration",
        "Consumption plan fulfillment",
        "No material documents have been imported")]
    public async Task InitialRender_WithoutData_ShowsHeadingAndEmptyState(
        string culture,
        string heading,
        string section,
        string empty)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();

        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);

        page.WaitForElement("#fulfillmentEmpty");
        Assert.Equal(heading, page.Find("h1").TextContent.Trim());
        Assert.Equal(section, page.Find("#fulfillmentMovementTypesTitle").TextContent.Trim());
        Assert.StartsWith(empty, page.Find("#fulfillmentEmpty").TextContent.Trim());
        Assert.Equal(
            "/material-documents-import",
            page.Find("#fulfillmentEmpty a").GetAttribute("href"));
        Assert.True(page.Find(Save).HasAttribute("disabled"));
    }

    [Fact]
    public async Task Render_ListsImportedMovementTypes_WithTextAndItemCount()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await host.ImportMovementsAsync(
            ("261", "Витрата на замовлення"),
            ("261", "Витрата на замовлення"),
            ("101", "Надходження товару"));
        await host.SetMovementTypesAsync(0, "261");

        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);

        page.WaitForElement(Table);
        Assert.Equal(["101", "261"], RowCodes(page));
        IElement row = Row(page, "261");
        Assert.Equal("Витрата на замовлення", row.Children[2].TextContent.Trim());
        Assert.Equal("2", row.Children[3].TextContent.Trim());
        Assert.True(Checkbox(page, "261").HasAttribute("checked"));
        Assert.False(Checkbox(page, "101").HasAttribute("checked"));
        Assert.Equal("Selected: 1", page.Find("#fulfillmentSelectedCount").TextContent.Trim());
    }

    [Fact]
    public async Task CheckingATypeAndSaving_StoresIt_AndShowsTheSavedMessage()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await host.ImportMovementsAsync(("261", "Витрата на замовлення"), ("101", null));
        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);
        page.WaitForElement(Table);

        Checkbox(page, "261").Change(true);

        Assert.Equal("Unsaved changes", page.Find("#fulfillmentUnsaved").TextContent.Trim());
        page.Find(Save).Click();

        page.WaitForAssertion(() => Assert.Equal(
            "Saved. Movement types that count toward consumption plan fulfillment: 1.",
            page.Find("#featureConfigurationStatus span").TextContent.Trim()));
        Assert.Empty(page.FindAll("#fulfillmentUnsaved"));
        Assert.True(page.Find(Save).HasAttribute("disabled"));
        Assert.Equal(["261"], (await host.GetMovementTypesAsync()).Selected);
    }

    [Theory]
    [InlineData(PlannerCultures.Ukrainian, "Немає в імпортованих документах")]
    [InlineData(PlannerCultures.English, "Not in imported documents")]
    public async Task AddingACode_SelectsIt_AndMarksItAsNotImported(string culture, string badge)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);
        page.WaitForElement("#fulfillmentEmpty");

        page.Find("#fulfillmentAddInput").Input(" z61 ");
        page.Find("#fulfillmentAddForm").Submit();

        page.WaitForElement(Table);
        Assert.Equal(["Z61"], RowCodes(page));
        Assert.True(Checkbox(page, "Z61").HasAttribute("checked"));
        Assert.Equal(badge, Row(page, "Z61").QuerySelector(".fulfillment-not-imported")!
            .TextContent.Trim());
        Assert.Equal(string.Empty, page.Find("#fulfillmentAddInput").GetAttribute("value"));
        Assert.False(page.Find(Save).HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(
        PlannerCultures.Ukrainian,
        "«2-1» не є типом руху. Введіть 1–3 літери або цифри, наприклад 261.")]
    [InlineData(
        PlannerCultures.English,
        "'2-1' is not a movement type. Enter 1–3 letters or digits, such as 261.")]
    public async Task AddingAnInvalidCode_ShowsTheError_AndSelectsNothing(
        string culture,
        string error)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);
        page.WaitForElement("#fulfillmentEmpty");

        page.Find("#fulfillmentAddInput").Input("2-1");
        page.Find("#fulfillmentAddForm").Submit();

        Assert.Equal(error, page.Find("#fulfillmentAddError").TextContent.Trim());
        Assert.Contains("is-invalid", page.Find("#fulfillmentAddInput").ClassList);
        Assert.Empty(page.FindAll(Table));
        Assert.True(page.Find(Save).HasAttribute("disabled"));
    }

    [Fact]
    public async Task TypingAfterAnInvalidCode_ClearsTheError()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);
        page.WaitForElement("#fulfillmentEmpty");
        page.Find("#fulfillmentAddInput").Input("2-1");
        page.Find("#fulfillmentAddForm").Submit();
        page.WaitForElement("#fulfillmentAddError");

        page.Find("#fulfillmentAddInput").Input("26");

        Assert.Empty(page.FindAll("#fulfillmentAddError"));
        Assert.DoesNotContain("is-invalid", page.Find("#fulfillmentAddInput").ClassList);
    }

    [Fact]
    public async Task ChoosingHierarchyLevelMatching_SavesTheModeAndLevel()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);
        page.WaitForElement("#fulfillmentEmpty");
        Assert.True(page.Find("#fulfillmentWbsStrict").HasAttribute("checked"));
        Assert.True(page.Find("#fulfillmentWbsLevel").HasAttribute("disabled"));

        page.Find("#fulfillmentWbsHierarchy").Change(true);
        page.Find("#fulfillmentWbsLevel").Change("3");

        Assert.False(page.Find("#fulfillmentWbsLevel").HasAttribute("disabled"));
        Assert.Contains(
            "on every level from 1 to 3",
            page.Find("#fulfillmentWbsMatchingHint").TextContent);
        page.Find(Save).Click();
        page.WaitForElement("#featureConfigurationStatus");
        FulfillmentConfigurationDto stored = await host.GetMovementTypesAsync();
        Assert.Equal(FulfillmentWbsMatching.HierarchyLevel, stored.WbsMatching);
        Assert.Equal(3, stored.WbsHierarchyLevel);
        Assert.Empty(page.FindAll("#fulfillmentUnsaved"));
    }

    [Fact]
    public async Task ChangingTheClosingDay_SavesIt_AndRejectsDaysOutOfRange()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);
        page.WaitForElement("#fulfillmentEmpty");
        Assert.Equal("15", page.Find("#fulfillmentClosingDay").GetAttribute("value"));

        page.Find("#fulfillmentClosingDay").Input("31");

        Assert.Equal(
            "Enter a day from 1 to 28.",
            page.Find("#fulfillmentClosingDayError").TextContent.Trim());
        Assert.True(page.Find(Save).HasAttribute("disabled"));

        page.Find("#fulfillmentClosingDay").Input("10");
        page.Find(Save).Click();

        page.WaitForElement("#featureConfigurationStatus");
        Assert.Empty(page.FindAll("#fulfillmentClosingDayError"));
        Assert.Equal(10, (await host.GetMovementTypesAsync()).FulfillmentClosingDay);
    }

    [Theory]
    [InlineData(
        PlannerCultures.Ukrainian,
        "Кожен план зберігає правило, що діяло під час його створення.")]
    [InlineData(
        PlannerCultures.English,
        "Each plan keeps the rule that applied when it was created.")]
    public async Task Render_ExplainsThatPlansKeepTheirRule(string culture, string note)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();

        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);

        page.WaitForElement("#fulfillmentRuleSnapshotNote");
        Assert.StartsWith(note, page.Find("#fulfillmentRuleSnapshotNote").TextContent.Trim());
    }

    [Fact]
    public async Task Discard_RestoresTheSavedSelection()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await host.ImportMovementsAsync(("261", null), ("101", null));
        await host.SetMovementTypesAsync(0, "261");
        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);
        page.WaitForElement(Table);

        Checkbox(page, "261").Change(false);
        Checkbox(page, "101").Change(true);
        page.Find("#fulfillmentDiscard").Click();

        Assert.True(Checkbox(page, "261").HasAttribute("checked"));
        Assert.False(Checkbox(page, "101").HasAttribute("checked"));
        Assert.Empty(page.FindAll("#fulfillmentUnsaved"));
    }

    [Fact]
    public async Task SavingAfterSomeoneElseSaved_ReloadsTheirSelection_AndSaysSo()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await host.ImportMovementsAsync(("261", null), ("201", null));
        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);
        page.WaitForElement(Table);
        await host.SetMovementTypesAsync(0, "201");

        Checkbox(page, "261").Change(true);
        page.Find(Save).Click();

        page.WaitForAssertion(() => Assert.StartsWith(
            "Someone else changed these settings.",
            page.Find("#featureConfigurationStatus span").TextContent.Trim()));
        Assert.True(Checkbox(page, "201").HasAttribute("checked"));
        Assert.False(Checkbox(page, "261").HasAttribute("checked"));
        Assert.Equal(["201"], (await host.GetMovementTypesAsync()).Selected);
    }

    [Fact]
    public async Task ImportedTypeThatIsNotAMovementTypeCode_CannotBeSelected()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host =
            await FeatureConfigurationTestHost.StartAsync();
        await host.ImportMovementsAsync(("2611", null));

        IRenderedComponent<FeatureConfigurationPage> page = RenderPage(host);

        page.WaitForElement(Table);
        IElement checkbox = Checkbox(page, "2611");
        Assert.True(checkbox.HasAttribute("disabled"));
        Assert.Equal("Not a valid movement type", checkbox.GetAttribute("title"));
    }

    private static List<string?> RowCodes(IRenderedComponent<FeatureConfigurationPage> page)
    {
        return page.FindAll($"{Table} tbody tr")
            .Select(row => row.GetAttribute("data-movement-type"))
            .ToList();
    }

    private static IElement Row(IRenderedComponent<FeatureConfigurationPage> page, string code)
    {
        return page.Find($"{Table} tbody tr[data-movement-type='{code}']");
    }

    private static IElement Checkbox(
        IRenderedComponent<FeatureConfigurationPage> page,
        string code)
    {
        return page.Find($"{Table} tbody tr[data-movement-type='{code}'] input[type=checkbox]");
    }

    private IRenderedComponent<FeatureConfigurationPage> RenderPage(ConsumptionPlanTestHost host)
    {
        Services.AddFallbackServiceProvider(host.Services);
        return Render<FeatureConfigurationPage>();
    }
}
