using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.Tests.Features.WbsHierarchy;

public sealed class WbsRulePatternTests
{
    [Fact]
    public void Normalize_TrimsUppercasesAndTreatsBlankAsAny()
    {
        WbsRulePattern pattern = new(" pmo ", "", "  ", "d0100", null, null);

        Assert.Equal(new WbsRulePattern("PMO", null, null, "D0100"), pattern.Normalize());
        Assert.Equal(2, pattern.Normalize().Specificity);
    }

    [Fact]
    public void Matches_ComparesOnlySetSegments()
    {
        WbsElementCode code = Parse("PMO-UA20-25-D0100.01.02");

        Assert.True(new WbsRulePattern(TypeCode: "PMO", WorkObject: "D0100").Matches(code));
        Assert.True(new WbsRulePattern(Factory: "UA20", Year: "25").Matches(code));
        Assert.False(new WbsRulePattern(Factory: "UA10").Matches(code));
        Assert.False(new WbsRulePattern(TypeCode: "PMO", Clarification: "02").Matches(code));
    }

    [Fact]
    public void Matches_SubClarificationSkipsShortFormAndBlankMatchesBoth()
    {
        WbsElementCode shortForm = Parse("PRI-UA10-25-EN001.01");
        WbsElementCode longForm = Parse("PRI-UA10-25-EN001.01.02");
        WbsRulePattern withSub = new(WorkObject: "EN001", SubClarification: "02");
        WbsRulePattern withoutSub = new(WorkObject: "EN001", Clarification: "01");

        Assert.False(withSub.Matches(shortForm));
        Assert.True(withSub.Matches(longForm));
        Assert.True(withoutSub.Matches(shortForm));
        Assert.True(withoutSub.Matches(longForm));
        Assert.True(withSub.Matches(Parse("PRI-UA10-25-EN001.01.02.05.07")));
    }

    [Theory]
    [InlineData(null, null, null, null, null, null, WbsRuleProblem.NoSegment)]
    [InlineData("P-M", null, null, null, null, null, WbsRuleProblem.TypeCode)]
    [InlineData("PM1", null, null, null, null, null, WbsRuleProblem.TypeCode)]
    [InlineData(null, "UA-1", null, null, null, null, WbsRuleProblem.Factory)]
    [InlineData(null, null, "2A", null, null, null, WbsRuleProblem.Year)]
    [InlineData(null, null, null, "D01-0", null, null, WbsRuleProblem.WorkObject)]
    [InlineData(null, null, null, null, "1A", null, WbsRuleProblem.Clarification)]
    [InlineData(null, null, null, null, null, "AB", WbsRuleProblem.SubClarification)]
    public void FindProblem_NamesTheInvalidSegment(
        string? type,
        string? factory,
        string? year,
        string? workObject,
        string? clarification,
        string? subClarification,
        WbsRuleProblem expected)
    {
        WbsRulePattern pattern =
            new(type, factory, year, workObject, clarification, subClarification);

        Assert.Equal(expected, pattern.FindProblem());
        Assert.NotNull(pattern.Validate());
    }

    [Theory]
    [InlineData("T???", WbsRuleProblem.TypeCode)]
    [InlineData("PM", WbsRuleProblem.TypeCode)]
    [InlineData("PMOO", WbsRuleProblem.TypeCode)]
    [InlineData("T???*", WbsRuleProblem.TypeCode)]
    [InlineData("??*?*?", WbsRuleProblem.TypeCode)]
    public void FindProblem_TypeMustFitThreeCharacters(string type, WbsRuleProblem expected)
    {
        Assert.Equal(expected, new WbsRulePattern(TypeCode: type).FindProblem());
    }

    [Theory]
    [InlineData("T??")]
    [InlineData("T*")]
    [InlineData("T??*")]
    [InlineData("*")]
    [InlineData("*P*")]
    [InlineData("???")]
    public void FindProblem_TypeThatCanMatchThreeCharactersIsValid(string type)
    {
        Assert.Null(new WbsRulePattern(TypeCode: type).FindProblem());
    }

    [Fact]
    public void SegmentProblems_ListsEverySegmentWithAWrongLength()
    {
        WbsRulePattern pattern = new("T???", "UA2", "2", "D010", "1", "123");

        Assert.Equal(
            [
                WbsRuleProblem.TypeCode,
                WbsRuleProblem.Factory,
                WbsRuleProblem.Year,
                WbsRuleProblem.WorkObject,
                WbsRuleProblem.Clarification,
                WbsRuleProblem.SubClarification
            ],
            pattern.SegmentProblems());
        Assert.Empty(new WbsRulePattern("T*", "UA2?", "2?", "D010?", "1*", "*").SegmentProblems());
    }

    [Fact]
    public void FindProblem_ValidPattern_ReturnsNull()
    {
        WbsRulePattern pattern = new("PMO", "UA20", "25", "D0100", "01", "02");

        Assert.Null(pattern.FindProblem());
        Assert.Null(pattern.Validate());
    }

    [Fact]
    public void Matches_QuestionMarkIsOneCharacterAndStarIsAnyRun()
    {
        WbsElementCode code = Parse("PMO-UA20-25-D0100.01");

        Assert.True(new WbsRulePattern(TypeCode: "P?O").Matches(code));
        Assert.True(new WbsRulePattern(TypeCode: "P*").Matches(code));
        Assert.True(new WbsRulePattern(TypeCode: "*").Matches(code));
        Assert.True(new WbsRulePattern(WorkObject: "D01??").Matches(code));
        Assert.True(new WbsRulePattern(WorkObject: "D*").Matches(code));
        Assert.False(new WbsRulePattern(TypeCode: "P??O").Matches(code));
        Assert.False(new WbsRulePattern(WorkObject: "D02*").Matches(code));
        Assert.False(new WbsRulePattern(TypeCode: "I*").Matches(code));
    }

    [Theory]
    [InlineData("PMO", "P*", true)]
    [InlineData("PMO", "P?O", true)]
    [InlineData("PMO", "*", true)]
    [InlineData("P*", "PMO", false)]
    [InlineData("P?O", "PMO", false)]
    [InlineData("D0100", "D*", true)]
    [InlineData("D010?", "D01??", true)]
    [InlineData("D01??", "D0100", false)]
    [InlineData("*", "*", true)]
    [InlineData("PMO", "ITI", false)]
    public void Refines_WildcardCanBeNarrowedButNotWidened(
        string child,
        string parent,
        bool expected)
    {
        WbsRulePattern childPattern = new(TypeCode: child);
        WbsRulePattern parentPattern = new(TypeCode: parent);

        Assert.Equal(expected, childPattern.Refines(parentPattern));
        Assert.Equal(expected && child != parent, childPattern.IsStricterThan(parentPattern));
    }

    [Fact]
    public void FindProblem_AllowsWildcardsInTheSegmentCharacterClass()
    {
        Assert.Null(new WbsRulePattern("P*", "UA?0", "2?", "D*", "0?", "*").FindProblem());
        Assert.Equal(
            WbsRuleProblem.Year,
            new WbsRulePattern(Year: "2*A").FindProblem());
    }

    [Fact]
    public void ToString_ShowsAnySegmentAsStar()
    {
        Assert.Equal("PMO-*-*-D0100.*", new WbsRulePattern("PMO", WorkObject: "D0100").ToString());
        Assert.Equal("*-UA10-*-*.01.02", new WbsRulePattern(Factory: "UA10", Clarification: "01",
            SubClarification: "02").ToString());
    }

    [Fact]
    public void Matches_FurtherDetailBlocksBeyondTheSecond()
    {
        WbsElementCode three = Parse("PMO-UA20-25-D0100.01.02.03");
        WbsElementCode two = Parse("PMO-UA20-25-D0100.01.02");
        WbsRulePattern third = new(FurtherDetails: "03");
        WbsRulePattern hole = new(Clarification: "01", FurtherDetails: ".04");

        Assert.True(third.Matches(three));
        Assert.False(third.Matches(two));
        Assert.False(third.Matches(Parse("PMO-UA20-25-D0100.01.02.04")));
        Assert.True(hole.Matches(Parse("PMO-UA20-25-D0100.01.02.09.04")));
        Assert.False(hole.Matches(three));
        Assert.True(new WbsRulePattern(FurtherDetails: "*").Matches(two));
        Assert.Equal(2, hole.Normalize().Specificity);
        Assert.Equal("*-*-*-*.01.*.*.04", hole.ToString());
        Assert.Equal(
            WbsRuleProblem.FurtherDetail,
            new WbsRulePattern(FurtherDetails: "AB").FindProblem());
        Assert.Equal(
            WbsRuleProblem.FurtherDetail,
            new WbsRulePattern(FurtherDetails: "01.02.03.04.05.06.07.08.09").FindProblem());
        Assert.Null(new WbsRulePattern(FurtherDetails: "0?").FindProblem());
        Assert.Equal("0?", new WbsRulePattern(FurtherDetails: " 0? ").Normalize().FurtherDetails);
    }

    [Fact]
    public void MergeUnder_KeepsANarrowerFurtherDetail()
    {
        WbsRulePattern parent = new(FurtherDetails: "0*");
        WbsRulePattern child = new(FurtherDetails: "0?");

        Assert.True(child.Refines(parent));
        Assert.True(child.IsStricterThan(parent));
        Assert.Equal("0?", child.MergeUnder(parent).FurtherDetails);
        Assert.Equal("0?", child.Without(parent).FurtherDetails);
        Assert.Null(new WbsRulePattern(FurtherDetails: "0*").Without(parent).FurtherDetails);
    }

    private static WbsElementCode Parse(string value)
    {
        Assert.True(WbsElementCode.TryParse(value, out WbsElementCode? code));
        return code;
    }
}
