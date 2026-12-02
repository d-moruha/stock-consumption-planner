using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.Tests.Features.WbsHierarchy;

public sealed class WbsElementCodeTests
{
    [Fact]
    public void TryParse_LongForm_ReadsEverySegment()
    {
        Assert.True(WbsElementCode.TryParse("PMO-UA20-25-D0100.01.02", out WbsElementCode? code));

        Assert.Equal(new WbsElementCode("PMO", "UA20", "25", "D0100", "01.02"), code);
        Assert.Equal(("01", "02"), (code.Clarification, code.SubClarification));
    }

    [Fact]
    public void TryParse_ShortForm_HasNoSubClarification()
    {
        Assert.True(WbsElementCode.TryParse("PRI-UA10-00-EN001.03", out WbsElementCode? code));

        Assert.Equal(new WbsElementCode("PRI", "UA10", "00", "EN001", "03"), code);
        Assert.Equal(("03", (string?)null), (code.Clarification, code.SubClarification));
    }

    [Fact]
    public void TryParse_AcceptsUpToTenDetailBlocks()
    {
        const string tenBlocks = "PMO-UA20-25-D0100.01.02.03.04.05.06.07.08.09.10";

        Assert.True(WbsElementCode.TryParse(tenBlocks, out WbsElementCode? code));
        Assert.Equal("01.02.03.04.05.06.07.08.09.10", code.Detail);
        Assert.Equal(("01", "02"), (code.Clarification, code.SubClarification));
        Assert.False(WbsElementCode.TryParse(tenBlocks + ".11", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pmo-UA20-25-D0100.01")]
    [InlineData("PMO-ua20-25-D0100.01")]
    [InlineData("PM1-UA20-25-D0100.01")]
    [InlineData("PMO-UA2-25-D0100.01")]
    [InlineData("PMO-UA20-2A-D0100.01")]
    [InlineData("PMO-UA20-25-D010.01")]
    [InlineData("PMO-UA20-25-D0100")]
    [InlineData("PMO-UA20-25-D0100.1")]
    [InlineData("PMO-UA20-25-D0100.01..02")]
    [InlineData("PMO-UA20-25-D0100.01.2")]
    [InlineData("PMO-UA20-25-D0100.01\n")]
    [InlineData(" PMO-UA20-25-D0100.01")]
    [InlineData("UA-01-0001.01")]
    public void TryParse_OutsideTemplate_ReturnsFalse(string? value)
    {
        Assert.False(WbsElementCode.TryParse(value, out WbsElementCode? code));
        Assert.Null(code);
    }

    [Theory]
    [InlineData("00", "00", true)]
    [InlineData("00", "25", false)]
    [InlineData("", "00", false)]
    [InlineData(null, "00", false)]
    public void IsNoYear_UsesConfiguredValue(string? noYearValue, string year, bool expected)
    {
        WbsElementCode code = new("PSO", "UA10", year, "D0100", "01");

        Assert.Equal(expected, code.IsNoYear(noYearValue));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("00")]
    [InlineData("99")]
    public void Options_AcceptEmptyOrTwoDigits(string? noYearValue)
    {
        new WbsHierarchyOptions { NoYearValue = noYearValue }.Validate();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("000")]
    [InlineData("AB")]
    public void Options_RejectOtherNoYearValues(string noYearValue)
    {
        Assert.Throws<InvalidOperationException>(
            () => new WbsHierarchyOptions { NoYearValue = noYearValue }.Validate());
    }
}
