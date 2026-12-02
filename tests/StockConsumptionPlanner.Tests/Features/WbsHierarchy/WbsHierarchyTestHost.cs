using Microsoft.Extensions.Configuration;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy;
using StockConsumptionPlanner.App.Features.WbsHierarchy.GetHierarchy;
using StockConsumptionPlanner.App.Features.WbsHierarchy.ManageNodes;
using StockConsumptionPlanner.App.Features.WbsHierarchy.ManageRules;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;

namespace StockConsumptionPlanner.Tests.Features.WbsHierarchy;

internal static class WbsHierarchyTestHost
{
    public static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    public static Task<ConsumptionPlanTestHost> StartAsync(string? noYearValue = null)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["WbsHierarchy:NoYearValue"] = noYearValue
            })
            .Build();
        return ConsumptionPlanTestHost.StartAsync(
            Now,
            services => services.AddWbsHierarchyFeature(configuration));
    }

    public static StockReportItem WbsStock(
        string documentNumber,
        string? wbsElement,
        decimal quantity = 10m,
        int sourceRow = 2)
    {
        return ConsumptionPlanTestHost.Stock(documentNumber, quantity, sourceRow: sourceRow) with
        {
            WbsElement = wbsElement
        };
    }

    public static async Task<int> RevisionAsync(this ConsumptionPlanTestHost host)
    {
        return (await host.Get<GetHierarchyHandler>().GetAsync()).Revision;
    }

    public static async Task<WbsNodeDto> CreateNodeAsync(
        this ConsumptionPlanTestHost host,
        string name,
        int? parentId = null)
    {
        WbsHierarchyResult<WbsNodeDto> result = await host.Get<ManageNodesHandler>().CreateAsync(
            new CreateWbsNodeRequest(parentId, name, await host.RevisionAsync()));
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value!;
    }

    public static async Task<WbsRuleDto> CreateRuleAsync(
        this ConsumptionPlanTestHost host,
        int nodeId,
        WbsRulePattern pattern)
    {
        WbsHierarchyResult<WbsRuleDto> result = await host.Get<ManageRulesHandler>().CreateAsync(
            new WbsRuleRequest(
                nodeId,
                pattern.TypeCode,
                pattern.Factory,
                pattern.Year,
                pattern.WorkObject,
                pattern.Clarification,
                pattern.SubClarification,
                await host.RevisionAsync(),
                pattern.FurtherDetails));
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value!;
    }
}
