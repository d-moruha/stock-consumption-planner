using Microsoft.Playwright;

namespace StockConsumptionPlanner.E2E.Infrastructure;

internal static class PlannerUi
{
    public static async Task OpenAsync(IPage page, string absoluteUrl)
    {
        await page.RunAndWaitForWebSocketAsync(
            () => page.GotoAsync(
                absoluteUrl,
                new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded }),
            new PageRunAndWaitForWebSocketOptions
            {
                Timeout = 20_000,
                Predicate = socket => socket.Url.Contains(
                    "/_blazor",
                    StringComparison.OrdinalIgnoreCase)
            });
        await Assertions.Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
    }

    public static async Task ClickUntilVisibleAsync(ILocator button, ILocator expected)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            if (await expected.IsVisibleAsync())
            {
                return;
            }

            await button.ClickAsync();
            await expected.Page.WaitForTimeoutAsync(300);
        }

        await Assertions.Expect(expected).ToBeVisibleAsync();
    }

    public static async Task SetTextAsync(ILocator input, string value)
    {
        await input.ClickAsync();
        await input.FillAsync(value);
        await input.PressAsync("Tab");
    }

    public static async Task ExecuteAsync(IPage page, Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception)
        {
            await TryScreenshotAsync(page);
            throw;
        }
    }

    private static async Task TryScreenshotAsync(IPage page)
    {
        try
        {
            string path = Path.Combine(
                Path.GetTempPath(),
                $"scp-e2e-fail-{Guid.NewGuid():N}.png");
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = path,
                FullPage = true
            });
            Console.WriteLine($"E2E screenshot: {path}");
        }
        catch (PlaywrightException)
        {
        }
    }
}
