using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.StockReport;
using StockConsumptionPlanner.App.Features.StockReport.InspectStockReport;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.App.Localization;
using StockConsumptionPlanner.Tests.Localization;

namespace StockConsumptionPlanner.Tests.Features.StockReport;

public sealed class StockReportMappingDialogValidationTests : BunitContext
{
    private const string ColumnSelects = ".stock-mapping-preview thead tr:first-child select";
    private const string InvalidCells = ".stock-mapping-preview td.mapping-cell-invalid";
    private const string IssueItems = "#mappingPreviewIssues li";
    private const string MapButton = ".modal-footer .btn-primary";

    private IReadOnlyDictionary<StockReportField, int>? _mapped;

    public StockReportMappingDialogValidationTests()
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ValidPreview_ShowsNoIssues()
    {
        using CultureScope _ = new(PlannerCultures.English);

        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(
            ("PSO-UA10-22-EN001.03", "2026"),
            ("OFA-UA20-00-10A01.03.02", "2025"));

        Assert.Empty(dialog.FindAll(InvalidCells));
        Assert.Empty(dialog.FindAll(IssueItems));
    }

    [Theory]
    [InlineData(
        PlannerCultures.English,
        "Invalid values in the preview rows (2); Map is still available:",
        "Column A “WBS Element”, row 6: “PSO-UA10-2022-EN001.03” does not match the WBS "
            + "element template TTT-FACTORY-YY-OBJECT followed by 1 to 10 .00 blocks",
        "Column B “Material Document Year”, row 7: “26” is not a 4-digit year")]
    [InlineData(
        PlannerCultures.Ukrainian,
        "Некоректні значення в рядках попереднього перегляду (2); зіставити все одно можна:",
        "Стовпець A «WBS Element», рядок 6: «PSO-UA10-2022-EN001.03» не відповідає шаблону "
            + "елемента СПП ТТТ-ЗАВОД-РР-ОБ’ЄКТ і від 1 до 10 блоків .00",
        "Стовпець B «Material Document Year», рядок 7: «26» — це не рік із 4 цифр")]
    public void InvalidCells_AreMarkedAndListedWithColumnAndRow(
        string culture,
        string title,
        string wbsMessage,
        string yearMessage)
    {
        using CultureScope _ = new(culture);

        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(
            ("PSO-UA10-22-EN001.03", "2026"),
            ("PSO-UA10-2022-EN001.03", "2026"),
            ("PSO-UA10-22-EN001.03", "26"));

        Assert.Contains(title, dialog.Find("#mappingPreviewIssues").TextContent);
        Assert.Equal(
            [wbsMessage, yearMessage],
            dialog.FindAll(IssueItems).Select(item => item.TextContent.Trim()));
        IReadOnlyList<IElement> invalid = dialog.FindAll(InvalidCells);
        Assert.Equal(2, invalid.Count);
        Assert.Equal(wbsMessage, invalid[0].QuerySelector("div")?.GetAttribute("title"));
        Assert.Equal(yearMessage, invalid[1].QuerySelector("div")?.GetAttribute("title"));
        Assert.Contains("PSO-UA10-2022-EN001.03", invalid[0].TextContent);
    }

    [Fact]
    public void InvalidCells_DoNotDisableMap()
    {
        using CultureScope _ = new(PlannerCultures.English);
        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(("BAD", "26"));

        Assert.False(dialog.Find(MapButton).HasAttribute("disabled"));
        dialog.Find(MapButton).Click();

        Assert.NotNull(_mapped);
    }

    [Fact]
    public void IgnoringColumn_RemovesItsIssues()
    {
        using CultureScope _ = new(PlannerCultures.English);
        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(("BAD", "26"));

        dialog.FindAll(ColumnSelects)[0].Change(string.Empty);

        IReadOnlyList<IElement> items = dialog.FindAll(IssueItems);
        Assert.Single(items);
        Assert.Contains("Column B", items[0].TextContent);
        Assert.Single(dialog.FindAll(InvalidCells));
    }

    [Fact]
    public void EmptyCells_AreNotErrors()
    {
        using CultureScope _ = new(PlannerCultures.English);

        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(
            (string.Empty, string.Empty),
            ("  ", "2026"));

        Assert.Empty(dialog.FindAll(InvalidCells));
        Assert.Empty(dialog.FindAll(IssueItems));
    }

    private IRenderedComponent<StockReportMappingDialog> RenderDialog(
        params (string Wbs, string Year)[] rows)
    {
        return Render<StockReportMappingDialog>(parameters => parameters
            .Add(p => p.Inspection, CreateInspection(rows))
            .Add(p => p.Mapping, CreateMapping())
            .Add(p => p.OnMap, map => _mapped = map)
            .Add(p => p.OnCancel, () => { }));
    }

    private static StockReportInspectionDto CreateInspection((string Wbs, string Year)[] rows)
    {
        List<StockReportPreviewRowDto> previewRows = rows
            .Select((row, index) => new StockReportPreviewRowDto(
                index + 5,
                [row.Wbs, row.Year, "MAT-" + index, "49000", "0001", "Pump", "1.5", "10"]))
            .ToList();

        return new StockReportInspectionDto(
            "report.xlsx",
            ["Stock"],
            "Stock",
            4,
            5,
            rows.Length + 4,
            [
                new DetectedExcelColumnDto(1, "A", "WBS Element", []),
                new DetectedExcelColumnDto(2, "B", "Material Document Year", []),
                new DetectedExcelColumnDto(3, "C", "Material", []),
                new DetectedExcelColumnDto(4, "D", "Material Document", []),
                new DetectedExcelColumnDto(5, "E", "Material Document Item", []),
                new DetectedExcelColumnDto(6, "F", "Material Description", []),
                new DetectedExcelColumnDto(7, "G", "Total Stock", []),
                new DetectedExcelColumnDto(8, "H", "Total Value", [])
            ],
            CreateMapping(),
            previewRows,
            rows.Length);
    }

    private static Dictionary<StockReportField, int> CreateMapping()
    {
        return new Dictionary<StockReportField, int>
        {
            [StockReportField.WbsElement] = 1,
            [StockReportField.MaterialDocumentYear] = 2,
            [StockReportField.MaterialNumber] = 3,
            [StockReportField.MaterialDocumentNumber] = 4,
            [StockReportField.MaterialDocumentItem] = 5,
            [StockReportField.MaterialDescription] = 6,
            [StockReportField.TotalStockQuantity] = 7,
            [StockReportField.TotalStockValue] = 8
        };
    }
}
