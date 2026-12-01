using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.E2E.Infrastructure;

namespace StockConsumptionPlanner.E2E.Scenarios;

internal static class StockImportScenario
{
    public static async Task<StockImportMeasurement> ImportAsync(
        IPage page,
        string appUrl,
        string workbookPath,
        int rowCount)
    {
        Stopwatch clock = Stopwatch.StartNew();
        await PlannerUi.OpenAsync(page, appUrl + "/stock-import");
        await WaitUntilImportPageInteractiveAsync(page);
        await UploadWorkbookAsync(page, workbookPath);
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Inspected");

        await page.GetByRole(AriaRole.Button, new() { Name = "Map columns" }).ClickAsync();
        ILocator dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await ResetMappingAsync(dialog);
        await MapRequiredFieldsAsync(dialog);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Map", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();

        ILocator importButton = page.GetByRole(
            AriaRole.Button,
            new() { Name = "Import Mapped Stock Report" });
        await Assertions.Expect(importButton).ToBeEnabledAsync();
        await importButton.ClickAsync();

        ILocator alert = page.GetByRole(AriaRole.Alert);
        await Assertions.Expect(alert).ToContainTextAsync(
            $"Imported {rowCount} valid rows",
            new LocatorAssertionsToContainTextOptions { Timeout = 60_000 });
        await Assertions.Expect(alert).ToContainTextAsync("0 rows with errors");
        await Assertions.Expect(page.Locator(".stock-report-card .mapping-pill-required"))
            .ToHaveTextAsync(new Regex($@"^\s*{rowCount} rows\s*$"));
        await Assertions.Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
        clock.Stop();

        CurrentStockSnapshot stock = await CurrentStockReader.ReadAsync(appUrl);
        Assert.Equal(rowCount, stock.TotalRows);
        Assert.Equal(rowCount, stock.Items.Count);
        return new StockImportMeasurement(clock.Elapsed, stock);
    }

    private static async Task WaitUntilImportPageInteractiveAsync(IPage page)
    {
        ILocator body = page.Locator("#importStep1Body");
        ILocator collapse = page.GetByRole(
            AriaRole.Button,
            new() { Name = "Collapse step 1" });
        DateTime deadline = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            if (await body.IsHiddenAsync())
            {
                await page.GetByRole(AriaRole.Button, new() { Name = "Expand step 1" })
                    .ClickAsync();
                await Assertions.Expect(page.Locator("#excelFileInput")).ToBeVisibleAsync();
                return;
            }

            await collapse.ClickAsync();
            await page.WaitForTimeoutAsync(300);
        }

        throw new TimeoutException("The import page did not accept a click.");
    }

    private static async Task UploadWorkbookAsync(IPage page, string workbookPath)
    {
        IFileChooser chooser = await page.RunAndWaitForFileChooserAsync(
            () => page.Locator("#excelFileInput").ClickAsync());
        await chooser.SetFilesAsync(workbookPath);
    }

    private static async Task ResetMappingAsync(ILocator dialog)
    {
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Reset", Exact = true })
            .ClickAsync();
        await Assertions.Expect(dialog.Locator("#mappingMissingFields"))
            .ToContainTextAsync("not mapped");
        ILocator mapButton = dialog.GetByRole(
            AriaRole.Button,
            new() { Name = "Map", Exact = true });
        await Assertions.Expect(mapButton).ToBeDisabledAsync();
    }

    private static async Task MapRequiredFieldsAsync(ILocator dialog)
    {
        foreach (StockReportFieldMetadata metadata in StockReportFieldCatalog.Required)
        {
            ILocator select = dialog.Locator(ColumnSelector(metadata.UkrainianName));
            await Assertions.Expect(select).ToHaveCountAsync(1);
            await select.SelectOptionAsync(metadata.Key);
            await Assertions.Expect(select).ToHaveValueAsync(metadata.Key);
        }

        await Assertions.Expect(dialog.Locator("#mappingMissingFields"))
            .ToContainTextAsync("All required fields are mapped");
    }

    private static string ColumnSelector(string ukrainianHeader)
    {
        string quotedHeader = "\u201C" + ukrainianHeader + "\u201D";
        return $"select[aria-label*=\"{quotedHeader}\"]";
    }
}

internal sealed record StockImportMeasurement(TimeSpan Elapsed, CurrentStockSnapshot Stock);
