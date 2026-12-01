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

public sealed class StockReportMappingDialogTests : BunitContext
{
    private const string ColumnSelects = ".stock-mapping-preview thead tr:first-child select";
    private const string MissingChips = "#mappingMissingFields .badge";
    private const string MapButton = ".modal-footer .btn-primary";

    private static readonly (string Letter, string Header)[] Columns =
    [
        ("A", "Material Document"),
        ("B", "Material Document Item"),
        ("C", "Material Document Year"),
        ("D", "Material"),
        ("E", "Material Description"),
        ("F", "Total Stock"),
        ("G", "Total Value"),
        ("H", "Vendor"),
        ("I", "Column I")
    ];

    private static readonly StockReportField[] RequiredInColumnOrder =
    [
        StockReportField.MaterialDocumentNumber,
        StockReportField.MaterialDocumentItem,
        StockReportField.MaterialDocumentYear,
        StockReportField.MaterialNumber,
        StockReportField.MaterialDescription,
        StockReportField.TotalStockQuantity,
        StockReportField.TotalStockValue
    ];

    private IReadOnlyDictionary<StockReportField, int>? _mapped;
    private int _cancelCount;

    public StockReportMappingDialogTests()
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(PlannerCultures.Ukrainian, "Усі обов’язкові поля зіставлено")]
    [InlineData(PlannerCultures.English, "All required fields are mapped")]
    public void Prefill_ShowsSuggestedFieldsAndEnablesMap(string culture, string allMapped)
    {
        using CultureScope _ = new(culture);

        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(SuggestedMapping());

        Assert.Equal(
            ["MaterialDocumentNumber", "MaterialDocumentItem", "MaterialDocumentYear",
                "MaterialNumber", "MaterialDescription", "TotalStockQuantity", "TotalStockValue",
                "Vendor", string.Empty],
            SelectValues(dialog));
        Assert.Empty(dialog.FindAll(MissingChips));
        Assert.Equal(allMapped, dialog.Find("#mappingMissingFields").TextContent.Trim());
        Assert.False(dialog.Find(MapButton).HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(PlannerCultures.Ukrainian, "Не зіставлено обов’язкові поля (2):", "Матеріал",
        "Загальна вартість", "Спочатку зіставте всі обов’язкові поля")]
    [InlineData(PlannerCultures.English, "Required fields not mapped (2):", "Material",
        "Total Value", "Map all required fields first")]
    public void MissingList_ShowsOnlyUnassignedRequiredFieldsAndDisablesMap(
        string culture,
        string heading,
        string firstMissing,
        string secondMissing,
        string mapTitle)
    {
        using CultureScope _ = new(culture);
        Dictionary<StockReportField, int> mapping = SuggestedMapping();
        mapping.Remove(StockReportField.MaterialNumber);
        mapping.Remove(StockReportField.TotalStockValue);
        mapping.Remove(StockReportField.Vendor);

        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(mapping);

        Assert.Contains(heading, dialog.Find("#mappingMissingFields").TextContent);
        Assert.Equal(
            [firstMissing, secondMissing],
            dialog.FindAll(MissingChips).Select(chip => chip.TextContent.Trim()));
        IElement map = dialog.Find(MapButton);
        Assert.True(map.HasAttribute("disabled"));
        Assert.Equal(mapTitle, map.GetAttribute("title"));
        Assert.Equal("mappingMissingFields", map.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void AssignedField_IsRemovedFromEveryOtherDropdown()
    {
        using CultureScope _ = new(PlannerCultures.English);

        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(SuggestedMapping());

        Assert.Contains("MaterialNumber", OptionValues(dialog, column: 3));
        Assert.All(
            Enumerable.Range(0, Columns.Length).Where(column => column != 3),
            column => Assert.DoesNotContain("MaterialNumber", OptionValues(dialog, column)));
        Assert.Contains("BatchNumber", OptionValues(dialog, column: 8));
    }

    [Fact]
    public void IgnoringColumn_OffersItsFieldAgainAndListsItAsMissing()
    {
        using CultureScope _ = new(PlannerCultures.English);
        Dictionary<StockReportField, int> mapping = SuggestedMapping();
        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(mapping);

        dialog.FindAll(ColumnSelects)[3].Change(string.Empty);

        Assert.DoesNotContain(StockReportField.MaterialNumber, mapping.Keys);
        Assert.Contains("MaterialNumber", OptionValues(dialog, column: 8));
        Assert.Equal(["Material"], dialog.FindAll(MissingChips).Select(c => c.TextContent.Trim()));
        Assert.True(dialog.Find(MapButton).HasAttribute("disabled"));
    }

    [Fact]
    public void AssigningLastRequiredField_EnablesMapAndSubmitsWholeMapping()
    {
        using CultureScope _ = new(PlannerCultures.English);
        Dictionary<StockReportField, int> mapping = SuggestedMapping();
        mapping.Remove(StockReportField.TotalStockValue);
        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(mapping);

        dialog.FindAll(ColumnSelects)[6].Change(nameof(StockReportField.TotalStockValue));
        dialog.Find(MapButton).Click();

        Assert.Empty(dialog.FindAll(MissingChips));
        Assert.NotNull(_mapped);
        Assert.Equal(SuggestedMapping().OrderBy(p => p.Key), _mapped.OrderBy(p => p.Key));
        Assert.Equal(0, _cancelCount);
    }

    [Fact]
    public void UnmappedOptionalFields_DoNotBlockMap()
    {
        using CultureScope _ = new(PlannerCultures.English);
        Dictionary<StockReportField, int> mapping = SuggestedMapping();
        mapping.Remove(StockReportField.Vendor);
        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(mapping);

        dialog.Find(MapButton).Click();

        Assert.Empty(dialog.FindAll(MissingChips));
        Assert.Equal(7, _mapped?.Count);
    }

    [Theory]
    [InlineData(PlannerCultures.Ukrainian, "Скинути")]
    [InlineData(PlannerCultures.English, "Reset")]
    public void Reset_SetsEveryColumnToIgnore(string culture, string resetLabel)
    {
        using CultureScope _ = new(culture);
        Dictionary<StockReportField, int> mapping = SuggestedMapping();
        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(mapping);

        IElement reset = dialog.FindAll(".modal-footer button")[0];
        Assert.Equal(resetLabel, reset.TextContent.Trim());
        reset.Click();

        Assert.Empty(mapping);
        Assert.All(SelectValues(dialog), value => Assert.Equal(string.Empty, value));
        Assert.Equal(7, dialog.FindAll(MissingChips).Count);
        Assert.True(dialog.Find(MapButton).HasAttribute("disabled"));
    }

    [Fact]
    public void ResetToAutoMapping_RestoresSuggestedMapping()
    {
        using CultureScope _ = new(PlannerCultures.English);
        Dictionary<StockReportField, int> mapping = new();
        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(mapping);

        dialog.FindAll(".modal-footer button")[1].Click();

        Assert.Equal(SuggestedMapping().OrderBy(p => p.Key), mapping.OrderBy(p => p.Key));
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("close")]
    [InlineData("escape")]
    public void Dismissing_CancelsWithoutMapping(string dismissal)
    {
        using CultureScope _ = new(PlannerCultures.English);
        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(SuggestedMapping());

        switch (dismissal)
        {
            case "cancel":
                dialog.Find(".modal-footer .btn-outline-secondary.btn:not(.btn-sm)").Click();
                break;
            case "close":
                dialog.Find(".modal-header .btn-close").Click();
                break;
            case "escape":
                dialog.Find(MapButton).KeyDown("Escape");
                break;
        }

        Assert.Equal(1, _cancelCount);
        Assert.Null(_mapped);
    }

    [Fact]
    public void BackdropClickAndEnter_KeepDialogOpen()
    {
        using CultureScope _ = new(PlannerCultures.English);
        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(SuggestedMapping());

        Assert.Throws<MissingEventHandlerException>(() => dialog.Find(".modal").Click());
        Assert.Throws<MissingEventHandlerException>(() => dialog.Find(".modal-backdrop").Click());
        dialog.FindAll(ColumnSelects)[0].KeyDown("Enter");

        Assert.Equal(0, _cancelCount);
        Assert.Null(_mapped);
    }

    [Theory]
    [InlineData(PlannerCultures.Ukrainian, "Поле для стовпця A «Material Document»", "Стовпець I",
        "Перші 3 з 40 рядків даних")]
    [InlineData(PlannerCultures.English, "Field for column A “Material Document”", "Column I",
        "First 3 of 40 data rows")]
    public void Preview_RendersRowsHeadersAndAccessibleLabels(
        string culture,
        string selectLabel,
        string unnamedHeader,
        string rowsShown)
    {
        using CultureScope _ = new(culture);

        IRenderedComponent<StockReportMappingDialog> dialog = RenderDialog(SuggestedMapping());

        IElement modal = dialog.Find(".modal");
        Assert.Equal("dialog", modal.GetAttribute("role"));
        Assert.Equal("true", modal.GetAttribute("aria-modal"));
        Assert.Equal("mappingDialogTitle", modal.GetAttribute("aria-labelledby"));
        Assert.Equal("polite", dialog.Find("#mappingMissingFields").GetAttribute("aria-live"));
        Assert.Equal(selectLabel, dialog.FindAll(ColumnSelects)[0].GetAttribute("aria-label"));
        Assert.Contains(rowsShown, dialog.Find("#mappingDialogStatus").TextContent);

        IReadOnlyList<IElement> headers = dialog.FindAll(
            ".stock-mapping-preview thead tr:nth-child(2) th");
        Assert.Equal("[A] Material Document", Normalize(headers[0].TextContent));
        Assert.Equal($"[I] {unnamedHeader}", Normalize(headers[8].TextContent));

        IReadOnlyList<IElement> rows = dialog.FindAll(".stock-mapping-preview tbody tr");
        Assert.Equal(3, rows.Count);
        Assert.Equal("5", rows[0].QuerySelector("th")?.TextContent.Trim());
        IElement cell = rows[0].QuerySelectorAll("td")[4].QuerySelector("div")!;
        Assert.Equal("Description r5", cell.GetAttribute("title"));
    }

    [Fact]
    public void Notice_IsShownInsideDialog()
    {
        using CultureScope _ = new(PlannerCultures.English);

        IRenderedComponent<StockReportMappingDialog> dialog = Render<StockReportMappingDialog>(
            parameters => parameters
                .Add(p => p.Inspection, CreateInspection())
                .Add(p => p.Mapping, SuggestedMapping())
                .Add(p => p.Notice, "Saved.")
                .Add(p => p.IsNoticeError, true));

        Assert.Equal("Saved.", dialog.Find(".modal-body .alert-danger").TextContent.Trim());
    }

    private IRenderedComponent<StockReportMappingDialog> RenderDialog(
        Dictionary<StockReportField, int> mapping)
    {
        return Render<StockReportMappingDialog>(parameters => parameters
            .Add(p => p.Inspection, CreateInspection())
            .Add(p => p.Mapping, mapping)
            .Add(p => p.OnMap, map => _mapped = map)
            .Add(p => p.OnCancel, () => _cancelCount++));
    }

    private static StockReportInspectionDto CreateInspection()
    {
        List<DetectedExcelColumnDto> columns = Columns
            .Select((column, index) => new DetectedExcelColumnDto(
                index + 1,
                column.Letter,
                column.Header,
                []))
            .ToList();
        List<StockReportPreviewRowDto> rows = Enumerable.Range(5, 3)
            .Select(rowNumber => new StockReportPreviewRowDto(
                rowNumber,
                ["49000" + rowNumber, "0001", "2026", "MAT-" + rowNumber,
                    "Description r" + rowNumber, "1.5", "10", "V-1", string.Empty]))
            .ToList();

        return new StockReportInspectionDto(
            "report.xlsx",
            ["Stock"],
            "Stock",
            4,
            5,
            44,
            columns,
            SuggestedMapping(),
            rows,
            40);
    }

    private static Dictionary<StockReportField, int> SuggestedMapping()
    {
        Dictionary<StockReportField, int> mapping = RequiredInColumnOrder
            .Select((field, index) => (field, index))
            .ToDictionary(pair => pair.field, pair => pair.index + 1);
        mapping[StockReportField.Vendor] = 8;
        return mapping;
    }

    private static List<string> SelectValues(IRenderedComponent<StockReportMappingDialog> dialog)
    {
        return dialog.FindAll(ColumnSelects)
            .Select(select => select.GetAttribute("value") ?? string.Empty)
            .ToList();
    }

    private static List<string> OptionValues(
        IRenderedComponent<StockReportMappingDialog> dialog,
        int column)
    {
        return dialog.FindAll(ColumnSelects)[column]
            .QuerySelectorAll("option")
            .Select(option => option.GetAttribute("value") ?? string.Empty)
            .ToList();
    }

    private static string Normalize(string text)
    {
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
