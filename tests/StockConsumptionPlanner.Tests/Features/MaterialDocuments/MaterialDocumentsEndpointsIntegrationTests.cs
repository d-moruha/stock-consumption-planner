using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockReportGenerator;

namespace StockConsumptionPlanner.Tests.Features.MaterialDocuments;

public sealed class MaterialDocumentsEndpointsIntegrationTests
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const int SampleRows = 12;

    private readonly WebApplicationFactory<Program> _baseFactory;

    public MaterialDocumentsEndpointsIntegrationTests(WebApplicationFactory<Program> baseFactory)
    {
        _baseFactory = baseFactory;
    }

    [Fact]
    public async Task Inspect_GeneratedUkrainianSample_SuggestsAll37Fields()
    {
        string dbPath = CreateTempSqlitePath();
        try
        {
            await using WebApplicationFactory<Program> factory = CreateSqliteFactory(dbPath);
            using HttpClient client = factory.CreateClient();

            HttpResponseMessage response = await PostAsync(client, "inspect", Sample(), null);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using JsonDocument payload = await ReadJsonAsync(response);
            JsonElement root = payload.RootElement;
            Assert.Equal("MB51", root.GetProperty("activeSheetName").GetString());
            Assert.Equal(37, root.GetProperty("columns").GetArrayLength());
            Assert.Equal(37, root.GetProperty("suggestedMapping").EnumerateObject().Count());
            Assert.Equal(
                (int)Mb51Field.MaterialDocumentItem + 1,
                root.GetProperty("suggestedMapping")
                    .GetProperty("MaterialDocumentItem")
                    .GetInt32());
            Assert.Equal(
                SampleRows + Mb51WorkbookGenerator.ErrorRowCount,
                root.GetProperty("dataRowCount").GetInt32());
        }
        finally
        {
            DeleteTempFile(dbPath);
        }
    }

    [Fact]
    public async Task Import_TwiceWithErrors_InsertsThenSkips_AndKeepsHistory()
    {
        string dbPath = CreateTempSqlitePath();
        try
        {
            await using WebApplicationFactory<Program> factory = CreateSqliteFactory(dbPath);
            using HttpClient client = factory.CreateClient();
            string mapping = FullMappingJson();

            HttpResponseMessage first = await PostAsync(client, "import", Sample(), mapping);
            HttpResponseMessage second = await PostAsync(client, "import", Sample(), mapping);

            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            using JsonDocument firstPayload = await ReadJsonAsync(first);
            using JsonDocument secondPayload = await ReadJsonAsync(second);
            int validRows = SampleRows - 1;
            int errorRows = Mb51WorkbookGenerator.ErrorRowCount + 1;
            Assert.Equal((validRows, 0, 0, errorRows), Counts(firstPayload.RootElement));
            Assert.Equal((0, 0, validRows, errorRows), Counts(secondPayload.RootElement));
            Assert.Equal(
                SampleRows + Mb51WorkbookGenerator.ErrorRowCount,
                firstPayload.RootElement.GetProperty("totalRowsProcessed").GetInt32());

            using IServiceScope scope = factory.Services.CreateScope();
            int stored = await scope.ServiceProvider
                .GetRequiredService<IMaterialDocumentRepository>()
                .CountAsync();
            Assert.Equal(validRows, stored);
        }
        finally
        {
            DeleteTempFile(dbPath);
        }
    }

    [Fact]
    public async Task Import_MappingKeyedByUkrainianHeaders_IsAccepted()
    {
        string dbPath = CreateTempSqlitePath();
        try
        {
            await using WebApplicationFactory<Program> factory = CreateSqliteFactory(dbPath);
            using HttpClient client = factory.CreateClient();
            Dictionary<string, int> fieldColumnMap = Mb51FieldCatalog.Required.ToDictionary(
                metadata => metadata.UkrainianHeader,
                metadata => (int)metadata.Field + 1);
            string mapping = JsonSerializer.Serialize(new
            {
                sheetName = "MB51",
                headerRowNumber = 1,
                fieldColumnMap
            });

            HttpResponseMessage response = await PostAsync(client, "import", Sample(), mapping);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using JsonDocument payload = await ReadJsonAsync(response);
            Assert.Equal(SampleRows - 1, payload.RootElement.GetProperty("inserted").GetInt32());
        }
        finally
        {
            DeleteTempFile(dbPath);
        }
    }

    [Theory]
    [InlineData("""{"fieldColumnMap":{"Material":1,"Unknown":2}}""", "Unknown")]
    [InlineData("""{"fieldColumnMap":{"Material":10}}""", "required")]
    [InlineData("not json", "mapping")]
    public async Task Import_InvalidMapping_ReturnsBadRequestAndStoresNothing(
        string mapping,
        string expectedMessage)
    {
        string dbPath = CreateTempSqlitePath();
        try
        {
            await using WebApplicationFactory<Program> factory = CreateSqliteFactory(dbPath);
            using HttpClient client = factory.CreateClient();

            HttpResponseMessage response = await PostAsync(client, "import", Sample(), mapping);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(
                expectedMessage,
                await response.Content.ReadAsStringAsync(),
                StringComparison.OrdinalIgnoreCase);
            using IServiceScope scope = factory.Services.CreateScope();
            Assert.Equal(
                0,
                await scope.ServiceProvider.GetRequiredService<IMaterialDocumentRepository>()
                    .CountAsync());
        }
        finally
        {
            DeleteTempFile(dbPath);
        }
    }

    private static byte[] Sample()
    {
        using MemoryStream stream = new();
        Mb51WorkbookGenerator.Generate(stream, new Mb51GeneratorOptions
        {
            RowCount = SampleRows,
            Seed = 42,
            IncludeErrorRows = true
        });
        return stream.ToArray();
    }

    private static string FullMappingJson()
    {
        return JsonSerializer.Serialize(new
        {
            sheetName = "MB51",
            headerRowNumber = 1,
            dataStartRowNumber = 2,
            fieldColumnMap = Mb51FieldCatalog.All.ToDictionary(
                metadata => metadata.Key,
                metadata => (int)metadata.Field + 1)
        });
    }

    private static (int, int, int, int) Counts(JsonElement root)
    {
        return (
            root.GetProperty("inserted").GetInt32(),
            root.GetProperty("updated").GetInt32(),
            root.GetProperty("skipped").GetInt32(),
            root.GetProperty("errors").GetInt32());
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string action,
        byte[] fileBytes,
        string? mappingJson)
    {
        using MultipartFormDataContent form = new();
        ByteArrayContent fileContent = new(fileBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        form.Add(fileContent, "file", "mb51.xlsx");
        if (mappingJson is not null)
        {
            form.Add(new StringContent(mappingJson), "mapping");
        }

        return await client.PostAsync($"/api/material-documents/{action}", form);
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
        return Path.Combine(Path.GetTempPath(), $"scp-mb51-api-{Guid.NewGuid():N}.db");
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
        catch
        {
            // Ignore cleanup lock races in test teardown.
        }
    }
}
