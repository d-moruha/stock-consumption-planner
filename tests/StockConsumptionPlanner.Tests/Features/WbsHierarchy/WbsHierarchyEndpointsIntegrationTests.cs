using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy.AssignWbsElements;
using StockConsumptionPlanner.App.Features.WbsHierarchy.ManageNodes;
using StockConsumptionPlanner.App.Features.WbsHierarchy.ManageRules;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using static StockConsumptionPlanner.Tests.Features.WbsHierarchy.WbsHierarchyTestHost;

namespace StockConsumptionPlanner.Tests.Features.WbsHierarchy;

public sealed class WbsHierarchyEndpointsIntegrationTests(
    WebApplicationFactory<Program> baseFactory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Api = "/api/wbs-hierarchy";
    private const string ServiceWbs = "PMO-UA20-25-D0100.01";

    [Fact]
    public async Task NodeEndpoints_EnforceTreeRulesAndReturnProblemDetails()
    {
        string dbPath = NewDbPath();
        try
        {
            await using WebApplicationFactory<Program> factory = CreateFactory(dbPath);
            using HttpClient client = factory.CreateClient();

            WbsHierarchyDto empty = await GetHierarchyAsync(client);
            Assert.Equal(0, empty.Revision);
            Assert.Empty(empty.Nodes);

            HttpResponseMessage created = await client.PostAsJsonAsync(
                $"{Api}/nodes",
                new CreateWbsNodeRequest(null, "Main factory", 0));
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            WbsNodeDto root = (await created.Content.ReadFromJsonAsync<WbsNodeDto>())!;
            Assert.Equal($"{Api}/nodes/{root.Id}", created.Headers.Location?.ToString());

            await AssertProblemAsync(
                await PostNodeAsync(client, new CreateWbsNodeRequest(null, "Late", 0)),
                HttpStatusCode.Conflict,
                WbsHierarchyErrorCode.StaleVersion);
            await AssertProblemAsync(
                await PostNodeAsync(client, new CreateWbsNodeRequest(null, "main FACTORY", 1)),
                HttpStatusCode.Conflict,
                WbsHierarchyErrorCode.DuplicateName);
            await AssertProblemAsync(
                await PostNodeAsync(client, new CreateWbsNodeRequest(null, " ", 1)),
                HttpStatusCode.BadRequest,
                WbsHierarchyErrorCode.Validation);
            await AssertProblemAsync(
                await PostNodeAsync(client, new CreateWbsNodeRequest(404, "Child", 1)),
                HttpStatusCode.NotFound,
                WbsHierarchyErrorCode.NotFound);

            int parentId = root.Id;
            for (int level = 2; level <= WbsHierarchyRules.MaxDepth; level++)
            {
                WbsHierarchyDto current = await GetHierarchyAsync(client);
                HttpResponseMessage child = await client.PostAsJsonAsync(
                    $"{Api}/nodes",
                    new CreateWbsNodeRequest(parentId, $"Level {level}", current.Revision));
                parentId = (await child.Content.ReadFromJsonAsync<WbsNodeDto>())!.Id;
            }

            WbsHierarchyDto deep = await GetHierarchyAsync(client);
            await AssertProblemAsync(
                await client.PostAsJsonAsync(
                    $"{Api}/nodes",
                    new CreateWbsNodeRequest(parentId, "Level 6", deep.Revision)),
                HttpStatusCode.UnprocessableEntity,
                WbsHierarchyErrorCode.MaxDepthExceeded);
            await AssertProblemAsync(
                await client.PostAsJsonAsync(
                    $"{Api}/nodes/{root.Id}/move",
                    new MoveWbsNodeRequest(parentId, deep.Revision)),
                HttpStatusCode.UnprocessableEntity,
                WbsHierarchyErrorCode.MoveIntoOwnSubtree);
            await AssertProblemAsync(
                await client.DeleteAsync($"{Api}/nodes/{root.Id}?revision={deep.Revision}"),
                HttpStatusCode.UnprocessableEntity,
                WbsHierarchyErrorCode.NodeNotEmpty);

            HttpResponseMessage renamed = await client.PutAsJsonAsync(
                $"{Api}/nodes/{root.Id}",
                new RenameWbsNodeRequest("Main plant", root.Version));
            Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);

            HttpResponseMessage other = await client.PostAsJsonAsync(
                $"{Api}/nodes",
                new CreateWbsNodeRequest(null, "Served factories", deep.Revision));
            WbsNodeDto otherRoot = (await other.Content.ReadFromJsonAsync<WbsNodeDto>())!;
            HttpResponseMessage reordered = await client.PostAsJsonAsync(
                $"{Api}/nodes/root/reorder",
                new ReorderWbsNodesRequest([otherRoot.Id, root.Id], deep.Revision + 1));
            Assert.Equal(HttpStatusCode.OK, reordered.StatusCode);
            WbsHierarchyDto afterReorder =
                (await reordered.Content.ReadFromJsonAsync<WbsHierarchyDto>())!;
            Assert.Equal(otherRoot.Id, afterReorder.Nodes[0].Id);

            HttpResponseMessage deleted = await client.DeleteAsync(
                $"{Api}/nodes/{otherRoot.Id}?revision={afterReorder.Revision}");
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }
        finally
        {
            DeleteDb(dbPath);
        }
    }

    [Fact]
    public async Task MappingRuleAndPathEndpoints_ResolveCurrentStock()
    {
        string dbPath = NewDbPath();
        try
        {
            await using WebApplicationFactory<Program> factory = CreateFactory(dbPath);
            using HttpClient client = factory.CreateClient();
            await factory.Services.GetRequiredService<IStockReportRepository>().SaveCurrentAsync(
                new StockReportBatch(
                    "stock.xlsx",
                    "Sheet1",
                    Now,
                    [
                        WbsStock("0049000001", ServiceWbs),
                        WbsStock("0049000002", "PRI-UA10-25-EN001.03.01", sourceRow: 3),
                        WbsStock("0049000003", "UA-01-0001.01", sourceRow: 4)
                    ]));

            HttpResponseMessage createdRoot = await client.PostAsJsonAsync(
                $"{Api}/nodes",
                new CreateWbsNodeRequest(null, "Main factory", 0));
            WbsNodeDto main = (await createdRoot.Content.ReadFromJsonAsync<WbsNodeDto>())!;

            HttpResponseMessage preview = await client.GetAsync(
                $"{Api}/rules/preview?nodeId={main.Id}&typeCode=pmo&workObject=D0100");
            Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
            WbsRulePreviewDto? previewDto =
                await preview.Content.ReadFromJsonAsync<WbsRulePreviewDto>();
            Assert.Equal(1, previewDto?.MatchCount);
            await AssertProblemAsync(
                await client.GetAsync($"{Api}/rules/preview?year=2026"),
                HttpStatusCode.BadRequest,
                WbsHierarchyErrorCode.Validation);

            HttpResponseMessage rule = await client.PostAsJsonAsync(
                $"{Api}/rules",
                new WbsRuleRequest(main.Id, "PMO", null, null, "D0100", null, null, 1));
            Assert.Equal(HttpStatusCode.Created, rule.StatusCode);
            WbsRuleDto ruleDto = (await rule.Content.ReadFromJsonAsync<WbsRuleDto>())!;
            Assert.Equal(1, ruleDto.MatchCount);
            await AssertProblemAsync(
                await client.PostAsJsonAsync(
                    $"{Api}/rules",
                    new WbsRuleRequest(main.Id, "PMO", null, null, "D0100", null, null, 2)),
                HttpStatusCode.Conflict,
                WbsHierarchyErrorCode.DuplicateRule);

            HttpResponseMessage mapped = await client.PutAsJsonAsync(
                $"{Api}/mappings",
                new AssignWbsElementsRequest(main.Id, ["PRI-UA10-25-EN001.03.01"]));
            Assert.Equal(HttpStatusCode.OK, mapped.StatusCode);
            await AssertProblemAsync(
                await client.PutAsJsonAsync(
                    $"{Api}/mappings",
                    new AssignWbsElementsRequest(main.Id, ["UA-01-0001.01"])),
                HttpStatusCode.BadRequest,
                WbsHierarchyErrorCode.Validation);
            await AssertProblemAsync(
                await client.PutAsJsonAsync(
                    $"{Api}/mappings",
                    new AssignWbsElementsRequest(404, [ServiceWbs])),
                HttpStatusCode.NotFound,
                WbsHierarchyErrorCode.NotFound);

            PagedResult<WbsElementDto>? unassigned =
                await client.GetFromJsonAsync<PagedResult<WbsElementDto>>(
                $"{Api}/wbs-elements?status=unassigned");
            Assert.Equal(["UA-01-0001.01"], unassigned?.Items.Select(e => e.WbsElement));
            PagedResult<WbsElementDto>? byRule =
                await client.GetFromJsonAsync<PagedResult<WbsElementDto>>(
                $"{Api}/wbs-elements?resolvedBy=rule&object=d0100");
            Assert.Equal([ServiceWbs], byRule?.Items.Select(e => e.WbsElement));
            await AssertProblemAsync(
                await client.GetAsync($"{Api}/wbs-elements?status=maybe"),
                HttpStatusCode.BadRequest,
                WbsHierarchyErrorCode.Validation);
            await AssertProblemAsync(
                await client.GetAsync($"{Api}/wbs-elements?resolvedBy=none"),
                HttpStatusCode.BadRequest,
                WbsHierarchyErrorCode.Validation);

            using JsonDocument paths =
                JsonDocument.Parse(await client.GetStringAsync($"{Api}/paths"));
            Assert.Equal(2, paths.RootElement.GetArrayLength());
            JsonElement first = paths.RootElement[0];
            Assert.Equal("PMO-UA20-25-D0100.01", first.GetProperty("wbsElement").GetString());
            Assert.Equal("Rule", first.GetProperty("resolvedBy").GetString());
            Assert.Equal("Main factory", first.GetProperty("level1").GetString());
            Assert.Equal(JsonValueKind.Null, first.GetProperty("level2").ValueKind);

            WbsRulesDto? rules = await client.GetFromJsonAsync<WbsRulesDto>($"{Api}/rules");
            HttpResponseMessage deletedRule = await client.DeleteAsync(
                $"{Api}/rules/{ruleDto.Id}?revision={rules!.Revision}");
            Assert.Equal(HttpStatusCode.NoContent, deletedRule.StatusCode);
            await AssertProblemAsync(
                await client.DeleteAsync($"{Api}/rules/{ruleDto.Id}?revision={rules.Revision + 1}"),
                HttpStatusCode.NotFound,
                WbsHierarchyErrorCode.NotFound);
        }
        finally
        {
            DeleteDb(dbPath);
        }
    }

    private WebApplicationFactory<Program> CreateFactory(string sqliteDbPath)
    {
        return baseFactory.WithWebHostBuilder(builder =>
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

    private static Task<HttpResponseMessage> PostNodeAsync(
        HttpClient client,
        CreateWbsNodeRequest request)
    {
        return client.PostAsJsonAsync($"{Api}/nodes", request);
    }

    private static async Task<WbsHierarchyDto> GetHierarchyAsync(HttpClient client)
    {
        return (await client.GetFromJsonAsync<WbsHierarchyDto>(Api))!;
    }

    private static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        WbsHierarchyErrorCode expectedCode)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expectedCode.ToString(), problem.RootElement.GetProperty("code").GetString());
    }

    private static string NewDbPath()
    {
        return Path.Combine(Path.GetTempPath(), $"scp-wbs-api-{Guid.NewGuid():N}.db");
    }

    private static void DeleteDb(string dbPath)
    {
        try
        {
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
        catch (IOException)
        {
            // Ignore cleanup lock races in test teardown.
        }
    }
}
