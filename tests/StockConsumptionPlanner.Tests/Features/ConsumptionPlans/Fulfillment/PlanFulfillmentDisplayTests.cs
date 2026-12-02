using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.ConsumptionPlans;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Fulfillment;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Localization;
using StockConsumptionPlanner.Tests.Features.WbsHierarchy;
using StockConsumptionPlanner.Tests.Localization;

namespace StockConsumptionPlanner.Tests.Features.ConsumptionPlans.Fulfillment;

using static PlanFulfillmentTestHost;

public sealed class PlanFulfillmentDisplayTests : BunitContext
{
    private const string Document = "0049000001";

    public PlanFulfillmentDisplayTests()
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(
        PlannerCultures.Ukrainian,
        "Виконання",
        "Виконано",
        "1 з 1",
        "Типи руху: 261 · Партія: 261129/001 · СПП-елемент: PMO-UA10-25-D0100.01"
            + " · Закриття: 15-й день наступного місяця")]
    [InlineData(
        PlannerCultures.English,
        "Fulfillment",
        "Fulfilled",
        "1 of 1",
        "Movement types: 261 · Batch: 261129/001 · WBS: PMO-UA10-25-D0100.01"
            + " · Closes on day 15 of the next month")]
    public async Task PlansPage_ShowsFulfillmentAndTheStoredRule(
        string culture,
        string header,
        string status,
        string quantity,
        string rule)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261");
        await host.ImportAsync(PlanStock(Document));
        await host.CreatePlanAsync(Document);
        await host.ImportMovementsAsync(Movement(MaterialOf(Document)));
        host.CloseDecember();
        Services.AddFallbackServiceProvider(host.Services);
        IRenderedComponent<ConsumptionPlansPage> page = Render<ConsumptionPlansPage>();
        page.WaitForElement("table");

        page.Find("tbody .dropdown-toggle").Click();

        page.WaitForElement(".plan-fulfillment-status");
        Assert.Contains(
            header,
            page.FindAll("tbody tr.small th").Select(th => th.TextContent.Trim()));
        IElement badge = page.Find(".plan-fulfillment-status");
        Assert.Equal(status, badge.TextContent.Trim());
        Assert.Contains("bg-success-subtle", badge.ClassList);
        Assert.Equal(quantity, page.Find(".plan-fulfillment-quantity").TextContent.Trim());
        Assert.Equal("100%", page.Find(".plan-fulfillment-percent").TextContent.Trim());
        Assert.Equal(rule, page.Find(".plan-fulfillment-rule").TextContent.Trim());
    }

    [Fact]
    public async Task Badge_DescribesAHierarchyRule_AndAPlanInProgress()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto main = await host.CreateNodeAsync("Main");
        WbsNodeDto department = await host.CreateNodeAsync("Dept A", main.Id);
        await host.MapAsync(department.Id, PlanWbs);
        await host.ConfigureAsync(FulfillmentWbsMatching.HierarchyLevel, 2, "201", "261");
        await host.ImportAsync(PlanStock(Document, batch: null));
        ConsumptionPlanDto plan = await host.CreatePlanAsync(Document);

        IRenderedComponent<PlanFulfillmentBadge> badge = Render<PlanFulfillmentBadge>(
            parameters => parameters.Add(component => component.Plan, plan));

        Assert.Equal("In progress", badge.Find(".plan-fulfillment-status").TextContent.Trim());
        Assert.Contains("bg-info-subtle", badge.Find(".plan-fulfillment-status").ClassList);
        Assert.Equal("0%", badge.Find(".plan-fulfillment-percent").TextContent.Trim());
        Assert.Equal("0 of 1", badge.Find(".plan-fulfillment-quantity").TextContent.Trim());
        Assert.Equal(
            "Matching material document items: 0 · Month closes on 1/15/2027",
            badge.Find(".plan-fulfillment-status").GetAttribute("title"));
        Assert.Equal(
            "Movement types: 201, 261 · Batch: — · WBS hierarchy to level 2: Main / Dept A"
                + " · Closes on day 15 of the next month",
            badge.Find(".plan-fulfillment-rule").TextContent.Trim());
    }

    [Theory]
    [InlineData(PlannerCultures.Ukrainian, "Не виконано", "Місяць закрито 15.01.2027")]
    [InlineData(PlannerCultures.English, "Not fulfilled", "Month closed on 1/15/2027")]
    public async Task Badge_AfterTheMonthCloses_ShowsAShortPlanAsNotFulfilled(
        string culture,
        string status,
        string closed)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ConfigureAsync(FulfillmentWbsMatching.Strict, null, "261");
        await host.ImportAsync(PlanStock(Document));
        ConsumptionPlanDto created = await host.CreatePlanAsync(Document, plannedQuantity: 2m);
        await host.ImportMovementsAsync(Movement(MaterialOf(Document), quantity: -1m));
        host.CloseDecember();
        ConsumptionPlanDto plan = await host.ReloadAsync(created.Id);

        IRenderedComponent<PlanFulfillmentBadge> badge = Render<PlanFulfillmentBadge>(
            parameters => parameters.Add(component => component.Plan, plan));

        IElement statusBadge = badge.Find(".plan-fulfillment-status");
        Assert.Equal(status, statusBadge.TextContent.Trim());
        Assert.Contains("bg-danger-subtle", statusBadge.ClassList);
        Assert.EndsWith(closed, statusBadge.GetAttribute("title"));
        Assert.Equal("50%", badge.Find(".plan-fulfillment-percent").TextContent.Trim());
    }

    [Fact]
    public void Badge_WithoutARule_ShowsADash()
    {
        using CultureScope _ = new(PlannerCultures.English);
        ConsumptionPlanDto plan = new(
            1,
            2026,
            Document,
            "0001",
            2026,
            12,
            1m,
            MaterialOf(Document),
            "Material",
            10m,
            false,
            false,
            null,
            null,
            Now,
            Now,
            Now,
            true,
            true,
            1);

        IRenderedComponent<PlanFulfillmentBadge> badge = Render<PlanFulfillmentBadge>(
            parameters => parameters.Add(component => component.Plan, plan));

        Assert.Equal("—", badge.Find(".plan-fulfillment-none").TextContent.Trim());
        Assert.Equal(
            "No fulfillment rule",
            badge.Find(".plan-fulfillment-none").GetAttribute("title"));
    }
}
