using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using StockConsumptionPlanner.App.Features.WbsHierarchy;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.App.Localization;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;
using StockConsumptionPlanner.Tests.Localization;
using static StockConsumptionPlanner.Tests.Features.WbsHierarchy.WbsHierarchyTestHost;

namespace StockConsumptionPlanner.Tests.Features.WbsHierarchy;

public sealed class WbsHierarchyPageTests : BunitContext
{
    private const string ServiceWbs = "PMO-UA20-25-D0100.01";
    private const string ForeignServiceWbs = "PMO-PL01-00-D0100.02.01";
    private const string OtherWbs = "OFA-UA20-26-10A01.01";

    public WbsHierarchyPageTests()
    {
        Services.AddLocalization();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(
        PlannerCultures.Ukrainian,
        "Ієрархія СПП",
        "Ієрархія порожня. Почніть із кореневого вузла.")]
    [InlineData(
        PlannerCultures.English,
        "WBS hierarchy",
        "The hierarchy is empty. Start with a root node.")]
    public async Task EmptyPage_ShowsLocalizedTitleAndHint(
        string culture,
        string title,
        string hint)
    {
        using CultureScope _ = new(culture);
        await using ConsumptionPlanTestHost host = await StartAsync();

        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);

        page.WaitForAssertion(() =>
            Assert.Equal(hint, page.Find("#wbsEmptyTree").TextContent.Trim()));
        Assert.Equal(title, page.Find("h1").TextContent.Trim());
    }

    [Fact]
    public async Task AddRoot_CreatesNodeThroughDialog()
    {
        using CultureScope _ = new(PlannerCultures.Ukrainian);
        await using ConsumptionPlanTestHost host = await StartAsync();
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        page.WaitForElement("#wbsEmptyTree");

        page.Find("#wbsAddRoot").Click();
        Assert.Equal(
            "Новий кореневий вузол",
            page.Find("#wbsNodeNameDialogTitle").TextContent.Trim());
        Assert.Empty(page.FindAll(".invalid-feedback"));
        Assert.DoesNotContain("is-invalid", page.Find("#wbsNodeNameInput").ClassList);
        page.Find("#wbsNodeNameInput").Input("Головний завод");
        page.Find("#wbsNodeNameForm").Submit();

        page.WaitForAssertion(() => Assert.Equal(
            "Вузол «Головний завод» створено.",
            page.Find(".alert-success span").TextContent));
        Assert.Empty(page.FindAll(".modal"));
        Assert.Equal(
            "Головний завод",
            page.Find(".wbs-tree-row-selected .wbs-tree-label").TextContent.Trim());
    }

    [Fact]
    public async Task AddRoot_DuplicateName_ShowsTheRealError()
    {
        using CultureScope _ = new(PlannerCultures.Ukrainian);
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.CreateNodeAsync("Головний завод");
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        page.WaitForElement(".wbs-tree");

        page.Find("#wbsAddRoot").Click();
        page.Find("#wbsNodeNameInput").Input("головний завод");
        page.Find("#wbsNodeNameForm").Submit();

        page.WaitForAssertion(() => Assert.Equal(
            "Вузол із такою назвою вже є на цьому місці.",
            page.Find(".invalid-feedback").TextContent.Trim()));
        Assert.Contains("is-invalid", page.Find("#wbsNodeNameInput").ClassList);
    }

    [Fact]
    public async Task AddChild_IsDisabledOnLevelFiveNodes()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync();
        int? parent = null;
        for (int level = 1; level <= WbsHierarchyRules.MaxDepth; level++)
        {
            parent = (await host.CreateNodeAsync($"Level {level}", parent)).Id;
        }

        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        SelectNode(page, parent!.Value);

        IElement addChild = page.Find("#wbsAddChild");
        Assert.True(addChild.HasAttribute("disabled"));
        Assert.Equal("The hierarchy can have at most 5 levels.", addChild.GetAttribute("title"));
        SelectNode(page, parent.Value - 1);
        Assert.False(page.Find("#wbsAddChild").HasAttribute("disabled"));
    }

    [Fact]
    public async Task MoveDialog_ListsOnlyValidTargets()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto a = await host.CreateNodeAsync("A");
        WbsNodeDto b = await host.CreateNodeAsync("B", a.Id);
        WbsNodeDto c = await host.CreateNodeAsync("C", b.Id);
        await host.CreateNodeAsync("D", c.Id);
        WbsNodeDto e = await host.CreateNodeAsync("E");
        await host.CreateNodeAsync("F", e.Id);

        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        SelectNode(page, e.Id);
        page.Find("#wbsMove").Click();

        Assert.Equal(
            ["A", "B", "C"],
            page.FindAll(".wbs-move-targets label span:not(.badge)")
                .Select(span => span.TextContent));
    }

    [Fact]
    public async Task Delete_IsBlockedForNonEmptyNodesAndConfirmDeletesLeaf()
    {
        using CultureScope _ = new(PlannerCultures.Ukrainian);
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto root = await host.CreateNodeAsync("Головний завод");
        WbsNodeDto leaf = await host.CreateNodeAsync("Послуги", root.Id);
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);

        SelectNode(page, root.Id);
        IElement blocked = page.Find("#wbsDelete");
        Assert.True(blocked.HasAttribute("disabled"));
        Assert.Equal(
            "Видалити можна лише вузол без дочірніх вузлів, прив’язок СПП і правил.",
            blocked.GetAttribute("title"));

        SelectNode(page, leaf.Id);
        page.Find("#wbsDelete").Click();
        Assert.Equal(
            "Вузол «Головний завод › Послуги» буде остаточно видалено.",
            page.Find("#wbsDeleteDialogMessage").TextContent.Trim());
        page.Find(".modal-footer .btn-danger").Click();

        page.WaitForAssertion(() => Assert.Equal(
            "Вузол «Послуги» видалено.",
            page.Find(".alert-success span").TextContent));
        Assert.Empty(page.FindAll($"[data-node-id='{leaf.Id}']"));
    }

    [Fact]
    public async Task UnassignedTab_AssignsSelectedValuesToTheNode()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ImportAsync(
            WbsStock("0049000001", ServiceWbs),
            WbsStock("0049000002", OtherWbs, 2m, 3));
        WbsNodeDto root = await host.CreateNodeAsync("Main factory");
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        SelectNode(page, root.Id);

        page.Find("#wbs-tab-unassigned").Click();
        page.WaitForAssertion(() => Assert.Equal([ServiceWbs, OtherWbs], WbsColumn(page)));
        page.Find($"input[aria-label='{ServiceWbs}']").Change(true);
        page.Find("#wbsAssignSelected").Click();

        page.WaitForAssertion(() => Assert.Equal(
            "1 WBS elements assigned to “Main factory”.",
            page.Find(".alert-success span").TextContent));
        Assert.Equal([OtherWbs], WbsColumn(page));
        page.Find("#wbs-tab-assigned").Click();
        page.WaitForAssertion(() => Assert.Equal([ServiceWbs], WbsColumn(page)));
        Assert.Contains("Exact", page.Find(".wbs-elements-table tbody tr").TextContent);
    }

    [Fact]
    public async Task CreateRuleFromFilters_PrefillsEditorWithPreviewAndSavesRule()
    {
        using CultureScope _ = new(PlannerCultures.Ukrainian);
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ImportAsync(
            WbsStock("0049000001", ServiceWbs),
            WbsStock("0049000002", ForeignServiceWbs, sourceRow: 3),
            WbsStock("0049000003", OtherWbs, sourceRow: 4));
        WbsNodeDto root = await host.CreateNodeAsync("Відділ D0100");
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        SelectNode(page, root.Id);

        page.Find("#wbs-tab-unassigned").Click();
        page.WaitForElement(".wbs-elements-table");
        page.Find("#wbsFilterType").Change("pmo");
        page.Find("#wbsFilterObject").Change("d0100");
        page.Find("#wbsRuleFromFilters").Click();

        page.WaitForAssertion(() => Assert.Equal(
            "Збігається з СПП-елементами поточних залишків: 2.",
            page.Find("#wbsRulePreview .fw-semibold").TextContent));
        Assert.Equal("PMO-*-*-D0100.*", page.Find("#wbsRulePattern").TextContent);
        Assert.Equal("PMO", page.Find("#wbsRuleType").GetAttribute("value"));

        page.Find(".wbs-rule-editor .btn-primary").Click();

        page.WaitForAssertion(() => Assert.Equal(
            "Правило PMO-*-*-D0100.* збережено.",
            page.Find(".alert-success span").TextContent));
        page.WaitForAssertion(() => Assert.Equal(
            "PMO-*-*-D0100.*",
            page.Find("#wbsRulesTable tbody code").TextContent));
        Assert.Equal("2", page.Find("#wbsRulesTable tbody td.text-end").TextContent);
    }

    [Fact]
    public async Task RuleEditor_ShowsLocalizedSegmentProblem()
    {
        using CultureScope _ = new(PlannerCultures.Ukrainian);
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto root = await host.CreateNodeAsync("Головний завод");
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        SelectNode(page, root.Id);

        page.Find("#wbsAddRule").Click();
        page.Find("#wbsRuleYear").Change("2A");

        Assert.Equal(
            "Рік — 2 символи: цифри, ? або *.",
            page.Find("#wbsRuleProblem").TextContent);
    }

    [Fact]
    public async Task RuleEditor_FlagsASegmentLongerThanTheTemplateWhileTyping()
    {
        using CultureScope _ = new(PlannerCultures.Ukrainian);
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto root = await host.CreateNodeAsync("Головний завод");
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        SelectNode(page, root.Id);

        page.Find("#wbsAddRule").Click();
        page.Find("#wbsRuleType").Input("T???");

        IElement type = page.Find("#wbsRuleType");
        Assert.Contains("is-invalid", type.ClassList);
        Assert.Equal("true", type.GetAttribute("aria-invalid"));
        Assert.Equal(
            "Тип — 3 символи: літери A–Z, ? або *.",
            page.Find(".wbs-rule-editor .invalid-feedback").TextContent.Trim());

        page.Find(".wbs-rule-editor .btn-primary").Click();

        Assert.Equal(
            "Тип — 3 символи: літери A–Z, ? або *.",
            page.Find("#wbsRuleProblem").TextContent);
        Assert.Empty(page.FindAll("#wbsRulesTable tbody tr"));

        page.Find("#wbsRuleType").Input("T??");
        Assert.DoesNotContain("is-invalid", page.Find("#wbsRuleType").ClassList);
        Assert.Empty(page.FindAll(".wbs-rule-editor .invalid-feedback"));
    }

    [Fact]
    public async Task ChildRule_KeepsParentSegmentsLocked()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto parent = await host.CreateNodeAsync("Services");
        WbsNodeDto child = await host.CreateNodeAsync("Department", parent.Id);
        await host.CreateRuleAsync(parent.Id, new WbsRulePattern(TypeCode: "PMO"));
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        SelectNode(page, child.Id);

        page.Find("#wbsAddRule").Click();
        IElement type = page.Find("#wbsRuleType");
        Assert.Equal("PMO", type.GetAttribute("value"));
        Assert.NotNull(type.GetAttribute("readonly"));

        page.Find("#wbsRuleObject").Change("D0100");
        page.Find(".wbs-rule-editor .btn-primary").Click();

        page.WaitForAssertion(() => Assert.Equal(
            "PMO-*-*-D0100.*",
            page.Find("#wbsRulesTable tbody code").TextContent));
    }

    [Fact]
    public async Task ChildRule_CanOverrideAWildcardSegmentWithANarrowerOne()
    {
        using CultureScope _ = new(PlannerCultures.Ukrainian);
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto parent = await host.CreateNodeAsync("Закупівлі ІТ");
        WbsNodeDto child = await host.CreateNodeAsync("ITI", parent.Id);
        await host.CreateRuleAsync(parent.Id, new WbsRulePattern(TypeCode: "I*"));
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        SelectNode(page, child.Id);

        page.Find("#wbsAddRule").Click();
        page.Find("#wbsRuleType").Change("I?I");
        page.Find(".wbs-rule-editor .btn-primary").Click();

        page.WaitForAssertion(() => Assert.Equal(
            "I?I-*-*-*.*",
            page.Find("#wbsRulesTable tbody code").TextContent));
    }

    [Fact]
    public async Task ChildRule_CannotWidenAWildcardSegment()
    {
        using CultureScope _ = new(PlannerCultures.Ukrainian);
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto parent = await host.CreateNodeAsync("Закупівлі ІТ");
        WbsNodeDto child = await host.CreateNodeAsync("ITI", parent.Id);
        await host.CreateRuleAsync(parent.Id, new WbsRulePattern(TypeCode: "I?I"));
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        SelectNode(page, child.Id);

        page.Find("#wbsAddRule").Click();
        page.Find("#wbsRuleType").Change("I*");
        page.Find(".wbs-rule-editor .btn-primary").Click();

        Assert.Equal(
            "Дочірнє правило не може змінити сегмент, який уже задано правилом батька.",
            page.Find("#wbsRuleProblem").TextContent);
        Assert.Empty(page.FindAll("#wbsRulesTable tbody tr"));
    }

    [Fact]
    public async Task ChildRule_CanNarrowAParentWildcard()
    {
        using CultureScope _ = new(PlannerCultures.English);
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto parent = await host.CreateNodeAsync("Services");
        WbsNodeDto child = await host.CreateNodeAsync("Department", parent.Id);
        await host.CreateRuleAsync(parent.Id, new WbsRulePattern(TypeCode: "P*"));
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        SelectNode(page, child.Id);

        page.Find("#wbsAddRule").Click();
        IElement type = page.Find("#wbsRuleType");
        Assert.Equal("P*", type.GetAttribute("value"));
        Assert.False(type.HasAttribute("readonly"));

        type.Change("PMO");
        page.Find("#wbsRuleObject").Change("D0100");
        page.Find(".wbs-rule-editor .btn-primary").Click();

        page.WaitForAssertion(() => Assert.Equal(
            "PMO-*-*-D0100.*",
            page.Find("#wbsRulesTable tbody code").TextContent));
    }

    [Fact]
    public async Task RuleEditor_CanAddAThirdDetailBlock()
    {
        using CultureScope _ = new(PlannerCultures.Ukrainian);
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto root = await host.CreateNodeAsync("Головний завод");
        IRenderedComponent<WbsHierarchyPage> page = RenderPage(host);
        SelectNode(page, root.Id);

        page.Find("#wbsAddRule").Click();
        Assert.Empty(page.FindAll("#wbsRuleDetail2"));

        page.Find("#wbsAddDetail").Click();
        page.Find("#wbsRuleType").Input("PMO");
        page.Find("#wbsRuleDetail2").Input("0A");

        Assert.Contains("is-invalid", page.Find("#wbsRuleDetail2").ClassList);
        Assert.DoesNotContain("is-invalid", page.Find("#wbsRuleDetail0").ClassList);
        page.Find(".wbs-rule-editor .btn-primary").Click();
        Assert.Equal(
            "Уточнення — 2 символи: цифри, ? або *.",
            page.Find("#wbsRuleProblem").TextContent);
        Assert.Empty(page.FindAll("#wbsRulesTable tbody tr"));

        page.Find("#wbsRuleDetail2").Input("03");
        page.Find(".wbs-rule-editor .btn-primary").Click();

        page.WaitForAssertion(() => Assert.Equal(
            "PMO-*-*-*.*.*.03",
            page.Find("#wbsRulesTable tbody code").TextContent));
    }

    private IRenderedComponent<WbsHierarchyPage> RenderPage(ConsumptionPlanTestHost host)
    {
        Services.AddFallbackServiceProvider(host.Services);
        return Render<WbsHierarchyPage>();
    }

    private static void SelectNode(IRenderedComponent<WbsHierarchyPage> page, int nodeId)
    {
        string selector = $"[data-node-id='{nodeId}'] .wbs-tree-label";
        page.WaitForElement(selector);
        page.Find(selector).Click();
        page.WaitForElement($".wbs-tree-row-selected[data-node-id='{nodeId}']");
    }

    private static IReadOnlyList<string> WbsColumn(IRenderedComponent<WbsHierarchyPage> page)
    {
        return page.FindAll(".wbs-elements-table tbody td:nth-child(2) code")
            .Select(code => code.TextContent)
            .ToList();
    }
}
