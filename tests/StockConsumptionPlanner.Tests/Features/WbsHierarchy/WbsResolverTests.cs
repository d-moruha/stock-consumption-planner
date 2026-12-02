using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.Tests.Features.WbsHierarchy;

public sealed class WbsResolverTests
{
    private const string ServiceWbs = "PMO-UA20-25-D0100.01";

    [Fact]
    public void Resolve_ExactMappingBeatsRules()
    {
        WbsResolver resolver = new(
            new Dictionary<string, int> { [ServiceWbs] = 7 },
            [Rule(1, nodeId: 3, position: 1, new WbsRulePattern(TypeCode: "PMO"))]);

        WbsResolution resolution = resolver.Resolve(ServiceWbs);

        Assert.Equal(7, resolution.NodeId);
        Assert.Equal(WbsResolutionSource.Exact, resolution.Source);
        Assert.Null(resolution.RuleId);
    }

    [Fact]
    public void Resolve_FirstMatchingRuleByPositionWins()
    {
        WbsResolver resolver = new(
            new Dictionary<string, int>(),
            [
                Rule(10, nodeId: 1, position: 2, new WbsRulePattern(Factory: "UA20")),
                Rule(11, nodeId: 2, position: 1, new WbsRulePattern("PMO", WorkObject: "D0100")),
                Rule(12, nodeId: 3, position: 3, new WbsRulePattern(TypeCode: "PMO"))
            ]);

        WbsResolution resolution = resolver.Resolve(ServiceWbs);

        Assert.Equal(2, resolution.NodeId);
        Assert.Equal(WbsResolutionSource.Rule, resolution.Source);
        Assert.Equal(11, resolution.RuleId);
    }

    [Fact]
    public void Resolve_NarrowerRuleWinsOverAnEarlierWildcard()
    {
        WbsResolver resolver = new(
            new Dictionary<string, int>(),
            [
                Rule(1, nodeId: 1, position: 1, new WbsRulePattern(TypeCode: "P*")),
                Rule(2, nodeId: 2, position: 2, new WbsRulePattern(TypeCode: "PMO"))
            ]);

        WbsResolution resolution = resolver.Resolve(ServiceWbs);

        Assert.Equal(2, resolution.NodeId);
        Assert.Equal(2, resolution.RuleId);
    }

    [Fact]
    public void Resolve_PmoRuleCatchesMainFactoryServiceWorkUnderOtherFactoryCodes()
    {
        WbsResolver resolver = new(
            new Dictionary<string, int>(),
            [Rule(1, nodeId: 5, position: 1, new WbsRulePattern("PMO", WorkObject: "D0100"))]);

        Assert.Equal(5, resolver.Resolve("PMO-UA20-25-D0100.01").NodeId);
        Assert.Equal(5, resolver.Resolve("PMO-PL01-00-D0100.02.01").NodeId);
        Assert.Null(resolver.Resolve("PRI-UA10-25-D0100.01").NodeId);
    }

    [Fact]
    public void Resolve_ValueOutsideTemplateStaysUnassignedEvenWhenMapped()
    {
        WbsResolver resolver = new(
            new Dictionary<string, int> { ["UA-01-0001.01"] = 1 },
            [Rule(1, nodeId: 2, position: 1, new WbsRulePattern(Factory: "UA20"))]);

        WbsResolution resolution = resolver.Resolve("UA-01-0001.01");

        Assert.Null(resolution.Code);
        Assert.Null(resolution.NodeId);
        Assert.Equal(WbsResolutionSource.None, resolution.Source);
    }

    [Fact]
    public void Resolve_NoMatch_ReturnsParsedCodeWithoutNode()
    {
        WbsResolver resolver = new(new Dictionary<string, int>(), []);

        WbsResolution resolution = resolver.Resolve(ServiceWbs);

        Assert.NotNull(resolution.Code);
        Assert.Null(resolution.NodeId);
        Assert.Equal(WbsResolutionSource.None, resolution.Source);
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(2, 1)]
    [InlineData(1, 3)]
    public void InsertionIndex_PlacesNewRuleAboveLessSpecificRules(int specificity, int expected)
    {
        List<WbsRuleSnapshot> rules =
        [
            Rule(1, 1, 1, new WbsRulePattern("PMO", "UA20")),
            Rule(2, 1, 2, new WbsRulePattern(Factory: "UA10")),
            Rule(3, 1, 3, new WbsRulePattern(TypeCode: "PRI"))
        ];
        WbsRulePattern pattern = specificity switch
        {
            3 => new WbsRulePattern("PMO", "UA20", "25"),
            2 => new WbsRulePattern("PSO", "UA10"),
            _ => new WbsRulePattern(TypeCode: "ITI")
        };

        Assert.Equal(expected, WbsResolver.InsertionIndex(rules, pattern));
    }

    private static WbsRuleSnapshot Rule(int id, int nodeId, int position, WbsRulePattern pattern)
    {
        return new WbsRuleSnapshot(id, nodeId, position, pattern);
    }
}
