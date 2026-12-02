using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy.AssignWbsElements;
using StockConsumptionPlanner.App.Features.WbsHierarchy.GetHierarchy;
using StockConsumptionPlanner.App.Features.WbsHierarchy.GetRules;
using StockConsumptionPlanner.App.Features.WbsHierarchy.GetWbsElements;
using StockConsumptionPlanner.App.Features.WbsHierarchy.ManageNodes;
using StockConsumptionPlanner.App.Features.WbsHierarchy.ManageRules;
using StockConsumptionPlanner.App.Features.WbsHierarchy.PreviewRule;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;
using StockConsumptionPlanner.Tests.Features.ConsumptionPlans;
using static StockConsumptionPlanner.Tests.Features.WbsHierarchy.WbsHierarchyTestHost;

namespace StockConsumptionPlanner.Tests.Features.WbsHierarchy;

public sealed class WbsHierarchyHandlersTests
{
    private const string ServiceWbs = "PMO-UA20-25-D0100.01";
    private const string OwnWbs = "PRI-UA10-25-D0100.02.01";
    private const string OtherWbs = "OFA-UA20-26-10A01.01";

    [Fact]
    public async Task CreateNode_BumpsRevisionAndRejectsStaleRevision()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        Assert.Equal(0, await host.RevisionAsync());

        WbsNodeDto root = await host.CreateNodeAsync("Main factory");
        WbsNodeDto child = await host.CreateNodeAsync("Services", root.Id);

        Assert.Equal(2, await host.RevisionAsync());
        Assert.Equal(2, child.Level);
        Assert.Equal(["Main factory", "Services"], child.Path);

        WbsHierarchyResult<WbsNodeDto> stale = await host.Get<ManageNodesHandler>()
            .CreateAsync(new CreateWbsNodeRequest(null, "Late", Revision: 1));
        Assert.Equal(WbsHierarchyErrorCode.StaleVersion, stale.Error?.Code);
    }

    [Fact]
    public async Task CreateRoot_RejectsDuplicateNameIgnoringCaseAndSpaces()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.CreateNodeAsync("Main factory");

        WbsHierarchyResult<WbsNodeDto> duplicate = await host.Get<ManageNodesHandler>()
            .CreateAsync(
                new CreateWbsNodeRequest(null, "  MAIN FACTORY ", await host.RevisionAsync()));

        Assert.Equal(WbsHierarchyErrorCode.DuplicateName, duplicate.Error?.Code);
    }

    [Fact]
    public async Task CreateChild_UnderLevelFive_IsRejected()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        int? parent = null;
        for (int level = 1; level <= WbsHierarchyRules.MaxDepth; level++)
        {
            parent = (await host.CreateNodeAsync($"Level {level}", parent)).Id;
        }

        WbsHierarchyResult<WbsNodeDto> tooDeep = await host.Get<ManageNodesHandler>()
            .CreateAsync(new CreateWbsNodeRequest(parent, "Level 6", await host.RevisionAsync()));

        Assert.Equal(WbsHierarchyErrorCode.MaxDepthExceeded, tooDeep.Error?.Code);
    }

    [Fact]
    public async Task Rename_ChecksNodeVersion()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto node = await host.CreateNodeAsync("Main factory");
        ManageNodesHandler handler = host.Get<ManageNodesHandler>();

        WbsHierarchyResult<WbsNodeDto> renamed = await handler.RenameAsync(
            node.Id,
            new RenameWbsNodeRequest(" Main plant ", node.Version));
        WbsHierarchyResult<WbsNodeDto> stale = await handler.RenameAsync(
            node.Id,
            new RenameWbsNodeRequest("Again", node.Version));

        Assert.Equal("Main plant", renamed.Value?.Name);
        Assert.Equal(node.Version + 1, renamed.Value?.Version);
        Assert.Equal(WbsHierarchyErrorCode.StaleVersion, stale.Error?.Code);
    }

    [Fact]
    public async Task MoveAndReorder_PersistTheNewStructure()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto main = await host.CreateNodeAsync("Main factory");
        WbsNodeDto served = await host.CreateNodeAsync("Served factories");
        WbsNodeDto services = await host.CreateNodeAsync("Services", main.Id);
        ManageNodesHandler handler = host.Get<ManageNodesHandler>();

        WbsHierarchyResult<WbsHierarchyDto> moved = await handler.MoveAsync(
            services.Id,
            new MoveWbsNodeRequest(served.Id, await host.RevisionAsync()));
        WbsHierarchyResult<WbsHierarchyDto> reordered = await handler.ReorderAsync(
            null,
            new ReorderWbsNodesRequest([served.Id, main.Id], await host.RevisionAsync()));
        WbsHierarchyResult<WbsHierarchyDto> intoOwnSubtree = await handler.MoveAsync(
            served.Id,
            new MoveWbsNodeRequest(services.Id, await host.RevisionAsync()));

        Assert.True(moved.IsSuccess);
        Assert.Equal(
            ["Served factories", "Services"],
            moved.Value!.Nodes.Single(n => n.Id == services.Id).Path);
        Assert.Equal(
            ["Served factories", "Services", "Main factory"],
            reordered.Value!.Nodes.Select(n => n.Name));
        Assert.Equal(WbsHierarchyErrorCode.MoveIntoOwnSubtree, intoOwnSubtree.Error?.Code);
    }

    [Fact]
    public async Task Delete_IsBlockedByChildMappingOrRule()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto withChild = await host.CreateNodeAsync("With child");
        await host.CreateNodeAsync("Child", withChild.Id);
        WbsNodeDto withMapping = await host.CreateNodeAsync("With mapping");
        WbsNodeDto withRule = await host.CreateNodeAsync("With rule");
        WbsNodeDto empty = await host.CreateNodeAsync("Empty");
        await host.Get<AssignWbsElementsHandler>()
            .HandleAsync(new AssignWbsElementsRequest(withMapping.Id, [ServiceWbs]));
        await host.CreateRuleAsync(withRule.Id, new WbsRulePattern(TypeCode: "PRI"));
        ManageNodesHandler handler = host.Get<ManageNodesHandler>();

        foreach (WbsNodeDto blocked in new[] { withChild, withMapping, withRule })
        {
            WbsHierarchyResult<bool> result =
                await handler.DeleteAsync(blocked.Id, await host.RevisionAsync());
            Assert.Equal(WbsHierarchyErrorCode.NodeNotEmpty, result.Error?.Code);
        }

        WbsHierarchyResult<bool> deleted =
            await handler.DeleteAsync(empty.Id, await host.RevisionAsync());
        Assert.True(deleted.IsSuccess);
        Assert.DoesNotContain(
            (await host.Get<GetHierarchyHandler>().GetAsync()).Nodes,
            node => node.Id == empty.Id);
    }

    [Fact]
    public async Task ExactMappings_SurviveImportsAndFlagValuesMissingFromStock()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ImportAsync(
            WbsStock("0049000001", ServiceWbs),
            WbsStock("0049000002", OwnWbs, sourceRow: 3));
        WbsNodeDto node = await host.CreateNodeAsync("Department D0100");

        WbsHierarchyResult<AssignWbsElementsResultDto> assigned =
            await host.Get<AssignWbsElementsHandler>()
            .HandleAsync(
                new AssignWbsElementsRequest(node.Id, [$" {ServiceWbs} ", OwnWbs, ServiceWbs]));
        await host.ImportAsync(WbsStock("0049000003", ServiceWbs, 5m));

        Assert.Equal(2, assigned.Value?.Count);
        IReadOnlyList<WbsElementDto> elements = await ListAsync(host, new GetWbsElementsQuery());
        WbsElementDto service = elements.Single(e => e.WbsElement == ServiceWbs);
        WbsElementDto own = elements.Single(e => e.WbsElement == OwnWbs);
        Assert.Equal((node.Id, WbsResolutionSource.Exact, 1, 50m, true),
            (
                service.NodeId,
                service.ResolvedBy,
                service.ActiveRowCount,
                service.TotalStockValue,
                service.InCurrentStock));
        Assert.Equal((node.Id, 0, false), (own.NodeId, own.ActiveRowCount, own.InCurrentStock));

        await host.Get<AssignWbsElementsHandler>()
            .HandleAsync(new AssignWbsElementsRequest(null, [OwnWbs]));
        Assert.DoesNotContain(
            await ListAsync(host, new GetWbsElementsQuery()),
            e => e.WbsElement == OwnWbs);
    }

    [Fact]
    public async Task Assign_RejectsValuesOutsideTemplateAndUnknownNodes()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto node = await host.CreateNodeAsync("Main factory");
        AssignWbsElementsHandler handler = host.Get<AssignWbsElementsHandler>();

        WbsHierarchyResult<AssignWbsElementsResultDto> legacy =
            await handler.HandleAsync(new AssignWbsElementsRequest(node.Id, ["UA-01-0001.01"]));
        WbsHierarchyResult<AssignWbsElementsResultDto> empty =
            await handler.HandleAsync(new AssignWbsElementsRequest(node.Id, []));
        WbsHierarchyResult<AssignWbsElementsResultDto> tooMany = await handler.HandleAsync(
            new AssignWbsElementsRequest(
                node.Id,
                Enumerable.Repeat(ServiceWbs, WbsHierarchyRules.MaxMappingBatch + 1).ToList()));
        WbsHierarchyResult<AssignWbsElementsResultDto> unknown =
            await handler.HandleAsync(new AssignWbsElementsRequest(999, [ServiceWbs]));

        Assert.Equal(WbsHierarchyErrorCode.Validation, legacy.Error?.Code);
        Assert.Equal(WbsHierarchyErrorCode.Validation, empty.Error?.Code);
        Assert.Equal(WbsHierarchyErrorCode.Validation, tooMany.Error?.Code);
        Assert.Equal(WbsHierarchyErrorCode.NotFound, unknown.Error?.Code);
    }

    [Fact]
    public async Task ValuesOutsideTemplate_AreListedAsUnassigned()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ImportAsync(
            WbsStock("0049000001", "UA-01-0001.01"),
            WbsStock("0049000002", null, sourceRow: 3));
        WbsNodeDto node = await host.CreateNodeAsync("Everything");
        await host.CreateRuleAsync(node.Id, new WbsRulePattern(Factory: "UA01"));

        WbsElementDto legacy = Assert.Single(await ListAsync(host, new GetWbsElementsQuery()));

        Assert.Equal("UA-01-0001.01", legacy.WbsElement);
        Assert.False(legacy.InTemplate);
        Assert.Null(legacy.NodeId);
        Assert.Equal(WbsResolutionSource.None, legacy.ResolvedBy);
    }

    [Fact]
    public async Task Rules_AreInsertedBySpecificityAndResolveLaterImports()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto factory = await host.CreateNodeAsync("Factory UA20");
        WbsNodeDto department = await host.CreateNodeAsync("Department D0100");
        WbsRuleDto broad =
            await host.CreateRuleAsync(factory.Id, new WbsRulePattern(Factory: "ua20"));
        WbsRuleDto specific = await host.CreateRuleAsync(
            department.Id,
            new WbsRulePattern(TypeCode: "PMO", WorkObject: "D0100"));

        await host.ImportAsync(
            WbsStock("0049000001", ServiceWbs),
            WbsStock("0049000002", OtherWbs, sourceRow: 3));

        WbsRulesDto rules = await host.Get<GetRulesHandler>().GetAsync();
        Assert.Equal([specific.Id, broad.Id], rules.Rules.Select(r => r.Id));
        Assert.Equal([1, 2], rules.Rules.Select(r => r.Position));
        Assert.Equal("*-UA20-*-*.*", broad.Pattern);
        Assert.Equal([1, 1], rules.Rules.Select(r => r.MatchCount));

        IReadOnlyList<WbsElementDto> elements = await ListAsync(host, new GetWbsElementsQuery());
        Assert.Equal(department.Id, elements.Single(e => e.WbsElement == ServiceWbs).NodeId);
        Assert.Equal(factory.Id, elements.Single(e => e.WbsElement == OtherWbs).NodeId);
    }

    [Fact]
    public async Task Rules_RejectDuplicatesAndInvalidSegments_AndSupportUpdateDeleteReorder()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto node = await host.CreateNodeAsync("Main factory");
        WbsNodeDto other = await host.CreateNodeAsync("Other");
        WbsRuleDto first = await host.CreateRuleAsync(node.Id, new WbsRulePattern(TypeCode: "PRI"));
        WbsRuleDto second =
            await host.CreateRuleAsync(node.Id, new WbsRulePattern(TypeCode: "PSO"));
        WbsRuleDto third = await host.CreateRuleAsync(node.Id, new WbsRulePattern(TypeCode: "ITI"));
        ManageRulesHandler handler = host.Get<ManageRulesHandler>();

        WbsHierarchyResult<WbsRuleDto> duplicate = await handler.CreateAsync(
            RuleRequest(other.Id, await host.RevisionAsync(), typeCode: "pri"));
        WbsHierarchyResult<WbsRuleDto> invalid = await handler.CreateAsync(
            RuleRequest(node.Id, await host.RevisionAsync(), typeCode: "PR1"));
        WbsHierarchyResult<WbsRuleDto> noSegment = await handler.CreateAsync(
            RuleRequest(node.Id, await host.RevisionAsync(), typeCode: " "));
        WbsHierarchyResult<WbsRuleDto> updated = await handler.UpdateAsync(
            second.Id,
            RuleRequest(other.Id, await host.RevisionAsync(), typeCode: "PSO", factory: "UA10"));
        WbsHierarchyResult<bool> deleted =
            await handler.DeleteAsync(first.Id, await host.RevisionAsync());
        WbsHierarchyResult<WbsRulesDto> reordered = await handler.ReorderAsync(
            new ReorderWbsRulesRequest([third.Id, second.Id], await host.RevisionAsync()));
        WbsHierarchyResult<WbsRulesDto> partial = await handler.ReorderAsync(
            new ReorderWbsRulesRequest([third.Id], await host.RevisionAsync()));

        Assert.Equal(WbsHierarchyErrorCode.DuplicateRule, duplicate.Error?.Code);
        Assert.Equal(WbsHierarchyErrorCode.Validation, invalid.Error?.Code);
        Assert.Equal(WbsHierarchyErrorCode.Validation, noSegment.Error?.Code);
        Assert.Equal((other.Id, "PSO-UA10-*-*.*"), (updated.Value?.NodeId, updated.Value?.Pattern));
        Assert.True(deleted.IsSuccess);
        Assert.Equal([third.Id, second.Id], reordered.Value!.Rules.Select(r => r.Id));
        Assert.Equal([1, 2], reordered.Value.Rules.Select(r => r.Position));
        Assert.Equal(WbsHierarchyErrorCode.Validation, partial.Error?.Code);
    }

    [Fact]
    public async Task GetWbsElements_FiltersByStatusSourceNodeSegmentsAndSearch()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ImportAsync(
            WbsStock("0049000001", ServiceWbs, 1m),
            WbsStock("0049000002", OwnWbs, 3m, sourceRow: 3),
            WbsStock("0049000003", OtherWbs, 1.5m, sourceRow: 4),
            WbsStock("0049000004", ServiceWbs, 1m, sourceRow: 5));
        WbsNodeDto main = await host.CreateNodeAsync("Main factory");
        WbsNodeDto department = await host.CreateNodeAsync("Department D0100", main.Id);
        await host.Get<AssignWbsElementsHandler>()
            .HandleAsync(new AssignWbsElementsRequest(department.Id, [OwnWbs]));
        await host.CreateRuleAsync(main.Id, new WbsRulePattern(TypeCode: "PMO"));

        IReadOnlyList<WbsElementDto> all = await ListAsync(host, new GetWbsElementsQuery());
        Assert.Equal([OwnWbs, ServiceWbs, OtherWbs], all.Select(e => e.WbsElement));
        Assert.Equal(2, all.Single(e => e.WbsElement == ServiceWbs).ActiveRowCount);

        Assert.Equal(
            [OtherWbs],
            await WbsAsync(host, new GetWbsElementsQuery(WbsAssignmentFilter.Unassigned)));
        Assert.Equal([ServiceWbs], await WbsAsync(
            host,
            new GetWbsElementsQuery(ResolvedBy: WbsResolutionSource.Rule)));
        Assert.Equal([ServiceWbs], await WbsAsync(host, new GetWbsElementsQuery(NodeId: main.Id)));
        Assert.Equal([OwnWbs, ServiceWbs], await WbsAsync(
            host,
            new GetWbsElementsQuery(NodeId: main.Id, IncludeDescendants: true)));
        Assert.Equal([OtherWbs], await WbsAsync(
            host,
            new GetWbsElementsQuery(
                Factory: "ua20",
                Year: "26",
                WorkObject: "10A01",
                TypeCode: "OFA")));
        Assert.Equal([OwnWbs], await WbsAsync(host, new GetWbsElementsQuery(Search: "department")));

        WbsHierarchyResult<PagedResult<WbsElementDto>> missing =
            await host.Get<GetWbsElementsHandler>()
            .ListAsync(new GetWbsElementsQuery(NodeId: 404));
        Assert.Equal(WbsHierarchyErrorCode.NotFound, missing.Error?.Code);
    }

    [Fact]
    public async Task Preview_CountsMatchesAndValuesAssignedElsewhere()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        await host.ImportAsync(
            WbsStock("0049000001", ServiceWbs, 1m),
            WbsStock("0049000002", "PMO-PL01-00-D0100.02.01", 3m, sourceRow: 3),
            WbsStock("0049000003", OwnWbs, 2m, sourceRow: 4));
        WbsNodeDto department = await host.CreateNodeAsync("Department D0100");
        WbsNodeDto factory = await host.CreateNodeAsync("Factory UA20");
        await host.CreateRuleAsync(factory.Id, new WbsRulePattern(Factory: "UA20"));

        WbsHierarchyResult<WbsRulePreviewDto> preview = await host.Get<PreviewRuleHandler>()
            .PreviewAsync(new WbsRulePattern(TypeCode: "pmo", WorkObject: "D0100"), department.Id);
        WbsHierarchyResult<WbsRulePreviewDto> invalid = await host.Get<PreviewRuleHandler>()
            .PreviewAsync(new WbsRulePattern(), department.Id);

        Assert.Equal("PMO-*-*-D0100.*", preview.Value?.Pattern);
        Assert.Equal(2, preview.Value?.MatchCount);
        Assert.Equal(1, preview.Value?.ResolvedElsewhereCount);
        Assert.Equal(["PMO-PL01-00-D0100.02.01", ServiceWbs], preview.Value?.Sample);
        Assert.Equal(WbsHierarchyErrorCode.Validation, invalid.Error?.Code);
    }

    [Fact]
    public async Task NoYearValue_MarksTheConfiguredYearOnElements()
    {
        await using ConsumptionPlanTestHost host = await StartAsync(noYearValue: "00");
        await host.ImportAsync(
            WbsStock("0049000001", "PSO-UA10-00-D0200.01", 1m),
            WbsStock("0049000002", OtherWbs, 2m, sourceRow: 3));
        WbsNodeDto main = await host.CreateNodeAsync("Main factory");
        WbsNodeDto legacy = await host.CreateNodeAsync("Legacy", main.Id);
        await host.CreateRuleAsync(legacy.Id, new WbsRulePattern(TypeCode: "PSO"));

        IReadOnlyList<WbsElementDto> elements = await ListAsync(host, new GetWbsElementsQuery());
        WbsElementDto noYear = elements.Single(e => e.WbsElement == "PSO-UA10-00-D0200.01");

        Assert.True(noYear.IsNoYear);
        Assert.Equal(legacy.Id, noYear.NodeId);
        Assert.False(elements.Single(e => e.WbsElement == OtherWbs).IsNoYear);
    }

    [Fact]
    public async Task ChildRule_InheritsParentSegmentsAndCannotOverrideThem()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto parent = await host.CreateNodeAsync("Services");
        WbsNodeDto child = await host.CreateNodeAsync("Department", parent.Id);
        WbsRuleDto parentRule = await host.CreateRuleAsync(
            parent.Id,
            new WbsRulePattern(TypeCode: "PMO"));
        ManageRulesHandler handler = host.Get<ManageRulesHandler>();

        WbsHierarchyResult<WbsRuleDto> extended = await handler.CreateAsync(
            Request(child.Id, await host.RevisionAsync(), workObject: "D0100"));
        WbsHierarchyResult<WbsRuleDto> overridden = await handler.CreateAsync(
            Request(child.Id, await host.RevisionAsync(), typeCode: "PRI", workObject: "D0200"));
        WbsHierarchyResult<WbsRuleDto> unchanged = await handler.CreateAsync(
            Request(child.Id, await host.RevisionAsync(), typeCode: "PMO"));

        Assert.Equal("PMO-*-*-D0100.*", extended.Value?.Pattern);
        Assert.Equal(WbsHierarchyErrorCode.OverridesInheritedRule, overridden.Error?.Code);
        Assert.Equal(WbsHierarchyErrorCode.RuleNotExtended, unchanged.Error?.Code);

        WbsHierarchyResult<WbsRuleDto> changed = await handler.UpdateAsync(
            parentRule.Id,
            Request(parent.Id, await host.RevisionAsync(), typeCode: "PRI"));
        Assert.True(changed.IsSuccess, changed.Error?.Message);
        WbsRuleDto childRule = (await host.Get<GetRulesHandler>().GetAsync()).Rules
            .Single(rule => rule.NodeId == child.Id);
        Assert.Equal("PRI-*-*-D0100.*", childRule.Pattern);
    }

    [Fact]
    public async Task ChildRule_CanNarrowAParentWildcard()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto parent = await host.CreateNodeAsync("Services");
        WbsNodeDto child = await host.CreateNodeAsync("Department", parent.Id);
        await host.CreateRuleAsync(parent.Id, new WbsRulePattern(TypeCode: "P*"));
        ManageRulesHandler handler = host.Get<ManageRulesHandler>();

        WbsHierarchyResult<WbsRuleDto> narrowed = await handler.CreateAsync(
            Request(child.Id, await host.RevisionAsync(), typeCode: "PMO", workObject: "D01??"));
        WbsHierarchyResult<WbsRuleDto> widened = await handler.CreateAsync(
            Request(child.Id, await host.RevisionAsync(), typeCode: "*"));

        Assert.Equal("PMO-*-*-D01??.*", narrowed.Value?.Pattern);
        Assert.Equal(WbsHierarchyErrorCode.OverridesInheritedRule, widened.Error?.Code);
    }

    [Fact]
    public async Task ChildRule_CanOverrideOnlyTheWildcardSegment()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto parent = await host.CreateNodeAsync("IT");
        WbsNodeDto child = await host.CreateNodeAsync("ITI", parent.Id);
        await host.CreateRuleAsync(parent.Id, new WbsRulePattern(TypeCode: "I*"));

        WbsHierarchyResult<WbsRuleDto> overridden = await host.Get<ManageRulesHandler>()
            .CreateAsync(Request(child.Id, await host.RevisionAsync(), typeCode: "I?I"));

        Assert.Equal("I?I-*-*-*.*", overridden.Value?.Pattern);
    }

    [Fact]
    public async Task Move_ReinheritsFromTheNewParentTopDown()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto services = await host.CreateNodeAsync("Services");
        WbsNodeDto invest = await host.CreateNodeAsync("Invest");
        WbsNodeDto dept = await host.CreateNodeAsync("Dept");
        WbsNodeDto team = await host.CreateNodeAsync("Team", dept.Id);
        await host.CreateRuleAsync(services.Id, new WbsRulePattern(TypeCode: "PMO"));
        await host.CreateRuleAsync(invest.Id, new WbsRulePattern("PRI", "UA10"));
        await host.CreateRuleAsync(dept.Id, new WbsRulePattern(WorkObject: "D0100"));
        await host.CreateRuleAsync(
            team.Id,
            new WbsRulePattern(WorkObject: "D0100", Clarification: "01"));

        Assert.True((await MoveAsync(host, dept.Id, services.Id)).IsSuccess);
        Assert.Equal(
            ("PMO-*-*-D0100.*", "PMO-*-*-D0100.01"),
            await PatternsAsync(host, dept.Id, team.Id));

        Assert.True((await MoveAsync(host, dept.Id, invest.Id)).IsSuccess);
        Assert.Equal(
            ("PRI-UA10-*-D0100.*", "PRI-UA10-*-D0100.01"),
            await PatternsAsync(host, dept.Id, team.Id));

        Assert.True((await MoveAsync(host, dept.Id, null)).IsSuccess);
        Assert.Equal(
            ("*-*-*-D0100.*", "*-*-*-D0100.01"),
            await PatternsAsync(host, dept.Id, team.Id));
    }

    [Fact]
    public async Task Move_KeepsOwnOverridesAndRejectsOnesTheNewParentContradicts()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto it = await host.CreateNodeAsync("IT");
        WbsNodeDto threeLetter = await host.CreateNodeAsync("Three letters");
        WbsNodeDto services = await host.CreateNodeAsync("Services");
        WbsNodeDto dept = await host.CreateNodeAsync("Dept", it.Id);
        await host.CreateRuleAsync(it.Id, new WbsRulePattern(TypeCode: "I*"));
        await host.CreateRuleAsync(threeLetter.Id, new WbsRulePattern(TypeCode: "I??"));
        await host.CreateRuleAsync(services.Id, new WbsRulePattern(TypeCode: "PMO"));
        await host.CreateRuleAsync(dept.Id, new WbsRulePattern("I?I", WorkObject: "D0100"));

        WbsHierarchyResult<WbsHierarchyDto> rejected = await MoveAsync(host, dept.Id, services.Id);
        Assert.Equal(WbsHierarchyErrorCode.OverridesInheritedRule, rejected.Error?.Code);
        Assert.Equal("I?I-*-*-D0100.*", (await PatternsAsync(host, dept.Id, dept.Id)).Item1);

        Assert.True((await MoveAsync(host, dept.Id, threeLetter.Id)).IsSuccess);
        Assert.Equal("I?I-*-*-D0100.*", (await PatternsAsync(host, dept.Id, dept.Id)).Item1);
    }

    [Fact]
    public async Task Move_RejectsAResultThatDuplicatesAnotherRule()
    {
        await using ConsumptionPlanTestHost host = await StartAsync();
        WbsNodeDto services = await host.CreateNodeAsync("Services");
        WbsNodeDto other = await host.CreateNodeAsync("Other");
        WbsNodeDto dept = await host.CreateNodeAsync("Dept");
        await host.CreateRuleAsync(services.Id, new WbsRulePattern(TypeCode: "PMO"));
        await host.CreateRuleAsync(other.Id, new WbsRulePattern("PMO", WorkObject: "D0100"));
        await host.CreateRuleAsync(dept.Id, new WbsRulePattern(WorkObject: "D0100"));

        WbsHierarchyResult<WbsHierarchyDto> moved = await MoveAsync(host, dept.Id, services.Id);

        Assert.Equal(WbsHierarchyErrorCode.DuplicateRule, moved.Error?.Code);
        Assert.Equal("*-*-*-D0100.*", (await PatternsAsync(host, dept.Id, dept.Id)).Item1);
    }

    private static async Task<WbsHierarchyResult<WbsHierarchyDto>> MoveAsync(
        ConsumptionPlanTestHost host,
        int nodeId,
        int? newParentId)
    {
        return await host.Get<ManageNodesHandler>().MoveAsync(
            nodeId,
            new MoveWbsNodeRequest(newParentId, await host.RevisionAsync()));
    }

    private static async Task<(string, string)> PatternsAsync(
        ConsumptionPlanTestHost host,
        int firstNodeId,
        int secondNodeId)
    {
        IReadOnlyList<WbsRuleDto> rules = (await host.Get<GetRulesHandler>().GetAsync()).Rules;
        return (
            rules.Single(rule => rule.NodeId == firstNodeId).Pattern,
            rules.Single(rule => rule.NodeId == secondNodeId).Pattern);
    }

    private static WbsRuleRequest Request(
        int nodeId,
        int revision,
        string? typeCode = null,
        string? workObject = null)
    {
        return new WbsRuleRequest(
            nodeId,
            typeCode,
            null,
            null,
            workObject,
            null,
            null,
            revision);
    }

    private static WbsRuleRequest RuleRequest(
        int nodeId,
        int revision,
        string? typeCode = null,
        string? factory = null)
    {
        return new WbsRuleRequest(nodeId, typeCode, factory, null, null, null, null, revision);
    }

    private static async Task<IReadOnlyList<WbsElementDto>> ListAsync(
        ConsumptionPlanTestHost host,
        GetWbsElementsQuery query)
    {
        WbsHierarchyResult<PagedResult<WbsElementDto>> result =
            await host.Get<GetWbsElementsHandler>().ListAsync(query);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value!.Items;
    }

    private static async Task<IReadOnlyList<string>> WbsAsync(
        ConsumptionPlanTestHost host,
        GetWbsElementsQuery query)
    {
        return (await ListAsync(host, query)).Select(e => e.WbsElement).ToList();
    }
}
