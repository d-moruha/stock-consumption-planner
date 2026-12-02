using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace StockConsumptionPlanner.Tests.Features.FeatureConfiguration;

public sealed class FeatureConfigurationEndpointsIntegrationTests
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Path = "/api/feature-configuration/fulfillment";

    private readonly WebApplicationFactory<Program> _baseFactory;

    public FeatureConfigurationEndpointsIntegrationTests(
        WebApplicationFactory<Program> baseFactory)
    {
        _baseFactory = baseFactory;
    }

    [Fact]
    public async Task Get_OnAFreshDatabase_ReturnsRevisionZeroAndNoTypes()
    {
        string dbPath = CreateTempSqlitePath();
        try
        {
            await using WebApplicationFactory<Program> factory = CreateSqliteFactory(dbPath);
            using HttpClient client = factory.CreateClient();

            HttpResponseMessage response = await client.GetAsync(Path);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using JsonDocument payload = await ReadJsonAsync(response);
            Assert.Equal(0, payload.RootElement.GetProperty("revision").GetInt32());
            Assert.Equal(0, payload.RootElement.GetProperty("movementTypes").GetArrayLength());
        }
        finally
        {
            DeleteTempFile(dbPath);
        }
    }

    [Fact]
    public async Task Put_StoresTheSelection_AndGetReturnsIt()
    {
        string dbPath = CreateTempSqlitePath();
        try
        {
            await using WebApplicationFactory<Program> factory = CreateSqliteFactory(dbPath);
            using HttpClient client = factory.CreateClient();

            HttpResponseMessage put = await client.PutAsJsonAsync(
                Path,
                new { movementTypes = new[] { "261", "z61" }, revision = 0 });
            HttpResponseMessage get = await client.GetAsync(Path);

            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);
            using JsonDocument payload = await ReadJsonAsync(get);
            Assert.Equal(1, payload.RootElement.GetProperty("revision").GetInt32());
            List<(string?, int, bool)> types = payload.RootElement
                .GetProperty("movementTypes")
                .EnumerateArray()
                .Select(type => (
                    type.GetProperty("movementType").GetString(),
                    type.GetProperty("documentItemCount").GetInt32(),
                    type.GetProperty("isSelected").GetBoolean()))
                .ToList();
            Assert.Equal([("261", 0, true), ("Z61", 0, true)], types);
            Assert.Equal(
                [
                    "revision",
                    "wbsMatching",
                    "wbsHierarchyLevel",
                    "movementTypes",
                    "fulfillmentClosingDay"
                ],
                payload.RootElement.EnumerateObject().Select(property => property.Name));
        }
        finally
        {
            DeleteTempFile(dbPath);
        }
    }

    [Fact]
    public async Task Put_HierarchyLevelMatching_IsReturnedByGet()
    {
        string dbPath = CreateTempSqlitePath();
        try
        {
            await using WebApplicationFactory<Program> factory = CreateSqliteFactory(dbPath);
            using HttpClient client = factory.CreateClient();

            HttpResponseMessage put = await client.PutAsJsonAsync(
                Path,
                new
                {
                    movementTypes = new[] { "261" },
                    wbsMatching = "HierarchyLevel",
                    wbsHierarchyLevel = 2,
                    fulfillmentClosingDay = 10,
                    revision = 0
                });
            HttpResponseMessage get = await client.GetAsync(Path);

            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            using JsonDocument payload = await ReadJsonAsync(get);
            Assert.Equal(
                "HierarchyLevel",
                payload.RootElement.GetProperty("wbsMatching").GetString());
            Assert.Equal(2, payload.RootElement.GetProperty("wbsHierarchyLevel").GetInt32());
            Assert.Equal(10, payload.RootElement.GetProperty("fulfillmentClosingDay").GetInt32());
        }
        finally
        {
            DeleteTempFile(dbPath);
        }
    }

    [Fact]
    public async Task Put_WithAStaleRevision_Returns409StaleVersion()
    {
        string dbPath = CreateTempSqlitePath();
        try
        {
            await using WebApplicationFactory<Program> factory = CreateSqliteFactory(dbPath);
            using HttpClient client = factory.CreateClient();
            await client.PutAsJsonAsync(
                Path,
                new { movementTypes = new[] { "261" }, revision = 0 });

            HttpResponseMessage response = await client.PutAsJsonAsync(
                Path,
                new { movementTypes = new[] { "201" }, revision = 0 });

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            using JsonDocument payload = await ReadJsonAsync(response);
            Assert.Equal("StaleVersion", payload.RootElement.GetProperty("code").GetString());
        }
        finally
        {
            DeleteTempFile(dbPath);
        }
    }

    [Fact]
    public async Task Put_AnInvalidMovementType_Returns400Validation()
    {
        string dbPath = CreateTempSqlitePath();
        try
        {
            await using WebApplicationFactory<Program> factory = CreateSqliteFactory(dbPath);
            using HttpClient client = factory.CreateClient();

            HttpResponseMessage response = await client.PutAsJsonAsync(
                Path,
                new { movementTypes = new[] { "2611" }, revision = 0 });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            using JsonDocument payload = await ReadJsonAsync(response);
            Assert.Equal("Validation", payload.RootElement.GetProperty("code").GetString());
        }
        finally
        {
            DeleteTempFile(dbPath);
        }
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response)
    {
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private WebApplicationFactory<Program> CreateSqliteFactory(string sqliteDbPath)
    {
        return _baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Persistence:Provider"] = "Sqlite",
                    ["ConnectionStrings:Sqlite"] = $"Data Source={sqliteDbPath};Pooling=False"
                });
            });
        });
    }

    private static string CreateTempSqlitePath()
    {
        return System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"scp-feature-config-api-{Guid.NewGuid():N}.db");
    }

    private static void DeleteTempFile(string path)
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
    }
}
