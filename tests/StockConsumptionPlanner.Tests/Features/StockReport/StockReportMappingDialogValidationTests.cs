using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.Shared.ExcelImport;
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
            + "element template TTT-FACTORY-YY-OBJECT followed by 1 or 2 .00 blocks "
            + "(24 characters at most)",
        "Column B “Material Document Year”, row 7: “26” is not a 4-digit year")]
    [InlineData(
        PlannerCultures.Ukrainian,
        "Некоректні значення в рядках попереднього перегляду (2); зіставити все одно можна:",
        "Стовпець A «WBS Element», рядок 6: «PSO-UA10-2022-EN001.03» не відповідає шаблону "
            + "елемента СПП ТТТ-ЗАВОД-РР-ОБ’ЄКТ і 1 або 2 блокам .00 "
            + "(щонайбільше 24 символи)",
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

    [Theory]
    [InlineData(
        PlannerCultures.English,
        8,
        "261329/001",
        "Column I “Batch”, row 5: “261329/001” does not match the batch format yyMMdd/NNN, "
            + "for example 261129/001")]
    [InlineData(
        PlannerCultures.Ukrainian,
        8,
        "261129/01",
        "Стовпець I «Batch», рядок 5: «261129/01» не відповідає формату партії РРММДД/NNN, "
            + "наприклад 261129/001")]
    [InlineData(
        PlannerCultures.English,
        9,
        "USD",
        "Column J “Local Currency”, row 5: “USD” is not UAH")]
    [InlineData(
        PlannerCultures.Ukrainian,
        9,
        "uah",
        "Стовпець J «Local Currency», рядок 5: «uah» — це не UAH")]
    [InlineData(
        PlannerCultures.English,
        6,
        "1.2345",
        "Column G “Total Stock”, row 5: “1.2345” is not a number with at most 3 decimal places")]
    [InlineData(
        PlannerCultures.Ukrainian,
        6,
        "1,2345",
        "Стовпець G «Total Stock», рядок 5: «1,2345» — це не число з не більш ніж 3 знаками "
            + "після коми")]
    [InlineData(
        PlannerCultures.English,
        7,
        "10.005",
        "Column H “Total Value”, row 5: “10.005” is not a number with at most 2 decimal places")]
    [InlineData(
        PlannerCultures.Ukrainian,
        7,
        "abc",
        "Стовпець H «Total Value», рядок 5: «abc» — це не число з не більш ніж 2 знаками "
            + "після коми")]
    public void BatchCurrencyQuantityAndValue_AreCheckedAndListed(
        string culture,
        int cellIndex,
        string value,
        string message)
    {
        using CultureScope _ = new(culture);
        string[] cells = CreateCells("PSO-UA10-22-EN001.03", "2026", 0);
        cells[cellIndex] = value;

        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialogWithCells(cells);

        Assert.Equal([message], dialog.FindAll(IssueItems).Select(item => item.TextContent.Trim()));
        IElement invalid = Assert.Single(dialog.FindAll(InvalidCells));
        Assert.Equal(message, invalid.QuerySelector("div")?.GetAttribute("title"));
        Assert.False(dialog.Find(MapButton).HasAttribute("disabled"));
    }

    [Fact]
    public void ValidBatchCurrencyQuantityAndValue_WithCommaDecimals_ShowNoIssues()
    {
        using CultureScope _ = new(PlannerCultures.English);
        string[] cells = CreateCells("PSO-UA10-22-EN001.03", "2026", 0);
        cells[6] = "1234,567";
        cells[7] = "48210,75";

        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialogWithCells(cells);

        Assert.Empty(dialog.FindAll(IssueItems));
    }

    private IRenderedComponent<StockReportMappingDialog> RenderDialog(
        params (string Wbs, string Year)[] rows)
    {
        return RenderDialogWithCells(rows
            .Select((row, index) => CreateCells(row.Wbs, row.Year, index))
            .ToArray());
    }

    private IRenderedComponent<StockReportMappingDialog> RenderDialogWithCells(
        params string[][] rows)
    {
        return Render<StockReportMappingDialog>(parameters => parameters
            .Add(p => p.Inspection, CreateInspection(rows))
            .Add(p => p.Mapping, CreateMapping())
            .Add(p => p.OnMap, map => _mapped = map)
            .Add(p => p.OnCancel, () => { }));
    }

    private static string[] CreateCells(string wbs, string year, int index)
    {
        return
        [
            wbs, year, "MAT-" + index, "49000", "0001", "Pump", "1.5", "10", "261129/001", "UAH"
        ];
    }

    private static StockReportInspectionDto CreateInspection(string[][] rows)
    {
        List<StockReportPreviewRowDto> previewRows = rows
            .Select((cells, index) => new StockReportPreviewRowDto(index + 5, cells))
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
                new DetectedExcelColumnDto(8, "H", "Total Value", []),
                new DetectedExcelColumnDto(9, "I", "Batch", []),
                new DetectedExcelColumnDto(10, "J", "Local Currency", [])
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
            [StockReportField.TotalStockValue] = 8,
            [StockReportField.BatchNumber] = 9,
            [StockReportField.LocalCurrency] = 10
        };
    }
}
