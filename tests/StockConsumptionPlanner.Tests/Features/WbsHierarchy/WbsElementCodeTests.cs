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
    public void TryParse_AcceptsOneOrTwoDetailBlocksWithin24Characters()
    {
        const string oneBlock = "PMO-UA20-25-D0100.01";
        const string twoBlocks = "PMO-UA20-25-D0100.01.02";
        const string threeBlocks = "PMO-UA20-25-D0100.01.02.03";

        Assert.Equal(20, oneBlock.Length);
        Assert.Equal(23, twoBlocks.Length);
        Assert.Equal(26, threeBlocks.Length);
        Assert.True(WbsElementCode.TryParse(oneBlock, out _));
        Assert.True(WbsElementCode.TryParse(twoBlocks, out WbsElementCode? code));
        Assert.Equal("01.02", code.Detail);
        Assert.Equal(("01", "02"), (code.Clarification, code.SubClarification));
        Assert.False(WbsElementCode.TryParse(threeBlocks, out _));
        Assert.Equal(24, WbsElementCode.MaxLength);
        Assert.Equal(2, WbsElementCode.MaxDetailBlocks);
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
