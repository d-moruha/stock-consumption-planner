using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

namespace StockConsumptionPlanner.Tests.Features.FeatureConfiguration;

public sealed class MovementTypeCodeTests
{
    [Theory]
    [InlineData("261", "261")]
    [InlineData(" 201 ", "201")]
    [InlineData("z61", "Z61")]
    [InlineData("9", "9")]
    public void TryNormalize_AcceptsOneToThreeLettersOrDigits(string value, string expected)
    {
        Assert.True(MovementTypeCode.TryNormalize(value, out string? code));
        Assert.Equal(expected, code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("2611")]
    [InlineData("26-")]
    [InlineData("2 1")]
    [InlineData("ЯЯЯ")]
    public void TryNormalize_RejectsAnythingElse(string? value)
    {
        Assert.False(MovementTypeCode.TryNormalize(value, out string? code));
        Assert.Null(code);
    }
}
