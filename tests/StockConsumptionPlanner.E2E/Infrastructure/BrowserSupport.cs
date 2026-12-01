using Microsoft.Playwright;

namespace StockConsumptionPlanner.E2E.Infrastructure;

internal static class BrowserSupport
{
    public const string Chrome = "chrome";

    public const string Edge = "msedge";

    private static readonly string[] EdgeExecutables =
    [
        "/usr/bin/microsoft-edge",
        "/usr/bin/microsoft-edge-stable",
        "/opt/microsoft/msedge/msedge"
    ];

    public static bool IsEdgeInstalled => EdgeExecutables.Any(File.Exists);

    public static IEnumerable<object[]> FunctionalChannels()
    {
        yield return new object[] { Chrome };

        if (IsEdgeInstalled)
        {
            yield return new object[] { Edge };
        }
    }

    public static Task<IBrowser> LaunchAsync(IPlaywright playwright, string channel)
    {
        ArgumentNullException.ThrowIfNull(playwright);
        ArgumentException.ThrowIfNullOrWhiteSpace(channel);

        return playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Channel = channel,
            Headless = true,
            Args = ["--no-sandbox", "--disable-dev-shm-usage"]
        });
    }
}

internal sealed class BrowserSession : IAsyncDisposable
{
    private readonly IBrowser _browser;

    private BrowserSession(IBrowser browser, IPage page)
    {
        _browser = browser;
        Page = page;
    }

    public IPage Page { get; }

    public static async Task<BrowserSession> OpenAsync(IPlaywright playwright, string channel)
    {
        IBrowser browser = await BrowserSupport.LaunchAsync(playwright, channel);
        IBrowserContext context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            Locale = "en-US",
            ViewportSize = new ViewportSize { Width = 1600, Height = 1000 }
        });
        IPage page = await context.NewPageAsync();
        page.SetDefaultTimeout(30_000);
        Assertions.SetDefaultExpectTimeout(30_000);
        return new BrowserSession(browser, page);
    }

    public async ValueTask DisposeAsync()
    {
        await _browser.CloseAsync();
    }
}
