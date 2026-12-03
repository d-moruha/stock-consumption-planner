using System.Diagnostics;
using Microsoft.Playwright;
using StockConsumptionPlanner.E2E.Infrastructure;

namespace StockConsumptionPlanner.E2E.Scenarios;

internal static class ConsumptionPlanScenario
{
    private const string CreatedQuantity = "1";

    private const string UpdatedQuantity = "2";

    public static async Task<TimeSpan> CreateUpdateDeleteAsync(
        IPage page,
        string appUrl,
        CurrentStockSnapshot stock)
    {
        ImportedStockRow target = ChoosePlannableRow(stock);
        Stopwatch clock = Stopwatch.StartNew();
        await PlannerUi.OpenAsync(page, appUrl + "/consumption-plans");
        await Assertions.Expect(page.GetByRole(
                AriaRole.Heading,
                new() { Name = "Consumption Plans" }))
            .ToBeVisibleAsync();

        ILocator stockRow = page.Locator(
            $"tr[data-documents~=\"{target.MaterialDocumentNumber}\"]");
        await SearchUntilFoundAsync(page, target.MaterialDocumentNumber, stockRow);
        await CreateAsync(page, stockRow);
        await UpdateAsync(page, target.SourceRowNumber);
        await DeleteAsync(page, stockRow, target.SourceRowNumber);
        await Assertions.Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
        clock.Stop();
        return clock.Elapsed;
    }

    private static ImportedStockRow ChoosePlannableRow(CurrentStockSnapshot stock)
    {
        ImportedStockRow? match = stock.Items
            .Where(row => row.TotalStockQuantity >= 2m)
            .GroupBy(row => row.MaterialDocumentNumber)
            .Where(group => group.Count() == 1)
            .Select(group => group.First())
            .OrderByDescending(row => row.TotalStockQuantity)
            .FirstOrDefault();
        if (match is null)
        {
            throw new InvalidOperationException(
                "No imported stock row has a quantity of at least 2.");
        }

        return match;
    }

    private static async Task SearchUntilFoundAsync(
        IPage page,
        string documentNumber,
        ILocator stockRow)
    {
        ILocator search = page.Locator("#planSearchInput");
        ILocator button = page.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true });
        DateTime deadline = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            await PlannerUi.SetTextAsync(search, documentNumber);
            await button.ClickAsync();
            try
            {
                await Assertions.Expect(stockRow).ToHaveCountAsync(
                    1,
                    new LocatorAssertionsToHaveCountOptions { Timeout = 3_000 });
                return;
            }
            catch (PlaywrightException)
            {
            }
        }

        await Assertions.Expect(stockRow).ToHaveCountAsync(1);
    }

    private static async Task CreateAsync(IPage page, ILocator stockRow)
    {
        ILocator dialog = page.GetByRole(AriaRole.Dialog);
        await PlannerUi.ClickUntilVisibleAsync(
            stockRow.GetByRole(AriaRole.Button, new() { Name = "Create plan" }),
            dialog.Locator("#planDialogTitle"));
        await Assertions.Expect(dialog.Locator("#planDialogTitle"))
            .ToHaveTextAsync("Create consumption plan");
        await PlannerUi.SetTextAsync(
            dialog.Locator("#planDialogQuantityInput"),
            CreatedQuantity);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Create", Exact = true })
            .ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("saved");
    }

    private static async Task UpdateAsync(IPage page, int sourceRowNumber)
    {
        ILocator quantity = PlannedQuantityCell(page, sourceRowNumber);
        await Assertions.Expect(quantity).ToHaveTextAsync(CreatedQuantity);
        await page.Locator($"#plans-{sourceRowNumber}")
            .GetByRole(AriaRole.Button, new() { Name = "Edit", Exact = true })
            .ClickAsync();

        ILocator dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.Locator("#planDialogTitle"))
            .ToHaveTextAsync("Edit consumption plan");
        await PlannerUi.SetTextAsync(
            dialog.Locator("#planDialogQuantityInput"),
            UpdatedQuantity);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })
            .ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        await Assertions.Expect(PlannedQuantityCell(page, sourceRowNumber))
            .ToHaveTextAsync(UpdatedQuantity);
    }

    private static async Task DeleteAsync(IPage page, ILocator stockRow, int sourceRowNumber)
    {
        await page.Locator($"#plans-{sourceRowNumber}")
            .GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true })
            .ClickAsync();
        ILocator dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.Locator("#deletePlanDialogTitle"))
            .ToHaveTextAsync("Delete the consumption plan?");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Delete plan", Exact = true })
            .ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("deleted");
        await Assertions.Expect(stockRow.GetByRole(AriaRole.Button, new() { Name = "Plans (0)" }))
            .ToBeDisabledAsync();
    }

    private static ILocator PlannedQuantityCell(IPage page, int sourceRowNumber)
    {
        return page.Locator($"#plans-{sourceRowNumber}")
            .Locator("tbody tr")
            .Nth(1)
            .Locator("td")
            .Nth(1);
    }
}
