using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace StockConsumptionPlanner.E2E.Infrastructure;

internal sealed class PlannerAppHost : IAsyncDisposable
{
    private readonly string _databasePath;

    private readonly StringBuilder _log = new();

    private Process? _process;

    private PlannerAppHost(string baseUrl, string databasePath)
    {
        BaseUrl = baseUrl;
        _databasePath = databasePath;
    }

    public string BaseUrl { get; }

    public static async Task<PlannerAppHost> StartAsync()
    {
        int port = ReservePort();
        string databasePath = Path.Combine(
            Path.GetTempPath(),
            $"scp-e2e-{Guid.NewGuid():N}.db");
        PlannerAppHost host = new($"http://127.0.0.1:{port}", databasePath);
        try
        {
            await host.StartProcessAsync();
            return host;
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        Process? process = _process;
        _process = null;
        if (process is not null)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync();
                }
            }
            catch (InvalidOperationException)
            {
            }

            process.Dispose();
        }

        DeleteDatabase();
    }

    private async Task StartProcessAsync()
    {
        ProcessStartInfo start = new()
        {
            FileName = DotNetHost(),
            WorkingDirectory = RepoPaths.Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        start.ArgumentList.Add("run");
        start.ArgumentList.Add("--project");
        start.ArgumentList.Add(RepoPaths.AppProject);
        start.ArgumentList.Add("--configuration");
        start.ArgumentList.Add(BuildConfiguration());
        start.ArgumentList.Add("--no-build");
        start.ArgumentList.Add("--no-launch-profile");

        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["ASPNETCORE_URLS"] = BaseUrl;
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment["Persistence__Provider"] = "Sqlite";
        start.Environment["ConnectionStrings__Sqlite"] =
            $"Data Source={_databasePath};Pooling=False";
        start.Environment["Localization__Mode"] = "English";
        start.Environment["ConsumptionPlans__PurgeInterval"] = "00:00:00";
        start.Environment["Logging__LogLevel__Default"] = "Information";
        start.Environment["Logging__LogLevel__Microsoft.AspNetCore"] = "Warning";

        Process process = new() { StartInfo = start };
        process.OutputDataReceived += (_, args) => AppendLog(args.Data);
        process.ErrorDataReceived += (_, args) => AppendLog(args.Data);
        if (!process.Start())
        {
            throw new InvalidOperationException("Failed to start the planner app.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        _process = process;
        await WaitUntilHealthyAsync(process);
    }

    private async Task WaitUntilHealthyAsync(Process process)
    {
        using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(2) };
        DateTime deadline = DateTime.UtcNow.AddSeconds(60);
        string healthUrl = BaseUrl + "/healthz";
        while (DateTime.UtcNow < deadline)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException(
                    $"Planner app exited with code {process.ExitCode}.{Environment.NewLine}" +
                    TailLog());
            }

            try
            {
                using HttpResponseMessage response = await client.GetAsync(healthUrl);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException)
            {
            }

            await Task.Delay(200);
        }

        throw new TimeoutException(
            "Planner app did not become healthy within 60 seconds." +
            Environment.NewLine +
            TailLog());
    }

    private void AppendLog(string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (_log)
        {
            _log.AppendLine(line);
        }
    }

    private string TailLog()
    {
        string text;
        lock (_log)
        {
            text = _log.ToString();
        }

        const int limit = 4000;
        if (text.Length <= limit)
        {
            return text;
        }

        return text[^limit..];
    }

    private void DeleteDatabase()
    {
        TryDelete(_databasePath);
        TryDelete(_databasePath + "-wal");
        TryDelete(_databasePath + "-shm");
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static int ReservePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string DotNetHost()
    {
        string? root = Environment.GetEnvironmentVariable("DOTNET_ROOT");
        if (!string.IsNullOrWhiteSpace(root))
        {
            string candidate = Path.Combine(root, "dotnet");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return "dotnet";
    }

    private static string BuildConfiguration()
    {
#if DEBUG
        return "Debug";
#else
        return "Release";
#endif
    }
}

internal static class RepoPaths
{
    public static string Root { get; } = FindRoot();

    public static string AppProject { get; } = Path.Combine(
        Root,
        "src",
        "StockConsumptionPlanner.App",
        "StockConsumptionPlanner.App.csproj");

    private static string FindRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string solution = Path.Combine(directory.FullName, "StockConsumptionPlanner.slnx");
            if (File.Exists(solution))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            "Could not find StockConsumptionPlanner.slnx above the test output directory.");
    }
}
