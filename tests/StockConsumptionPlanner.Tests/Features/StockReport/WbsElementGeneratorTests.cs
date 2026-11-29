using System.Text.RegularExpressions;
using StockReportGenerator;

namespace StockConsumptionPlanner.Tests.Features.StockReport;

public sealed class WbsElementGeneratorTests
{
    public const string TemplatePattern =
        "^(?<type>[A-Z]{3})-(?<factory>[A-Z0-9]{4})-(?<year>[0-9]{2})-"
        + @"(?<object>[A-Z0-9]{5})\.[0-9]{2}(?<subClarification>\.[0-9]{2})?$";

    [Fact]
    public void Next_FixedSeed_FollowsTemplate()
    {
        foreach (Match match in Generate(seed: 42, count: 1000))
        {
            Assert.True(match.Success);
            Assert.Contains(match.Groups["type"].Value, WbsElementGenerator.PlaceholderTypeCodes);

            string factory = match.Groups["factory"].Value;
            string workObject = match.Groups["object"].Value;
            if (factory == WbsElementGenerator.MainFactory)
            {
                Assert.Contains(workObject, WbsElementGenerator.MainFactoryDepartments);
            }
            else
            {
                Assert.Contains(factory, WbsElementGenerator.OtherFactories);
                Assert.Contains(
                    workObject,
                    WbsElementGenerator.MainFactoryDepartments
                        .Concat(WbsElementGenerator.OtherFactoryObjects));
            }
        }
    }

    [Fact]
    public void Next_FixedSeed_CoversFactoryAndYearCases()
    {
        List<Match> matches = Generate(seed: 42, count: 1000);

        Assert.Contains(matches, match =>
            match.Groups["factory"].Value == WbsElementGenerator.MainFactory);
        Assert.Contains(matches, match =>
            match.Groups["factory"].Value != WbsElementGenerator.MainFactory
            && WbsElementGenerator.MainFactoryDepartments.Contains(match.Groups["object"].Value));
        Assert.Contains(matches, match =>
            WbsElementGenerator.OtherFactoryObjects.Contains(match.Groups["object"].Value));
        Assert.Contains(matches, match =>
            match.Groups["year"].Value == WbsElementGenerator.PlaceholderNoYear);
        Assert.Contains(matches, match =>
            match.Groups["year"].Value != WbsElementGenerator.PlaceholderNoYear);
        Assert.Contains(matches, match => match.Groups["subClarification"].Success);
        Assert.Contains(matches, match => !match.Groups["subClarification"].Success);
    }

    [Fact]
    public void Next_SameSeed_RepeatsSequence()
    {
        Random first = new(7);
        Random second = new(7);

        for (int index = 0; index < 100; index++)
        {
            Assert.Equal(WbsElementGenerator.Next(first), WbsElementGenerator.Next(second));
        }
    }

    private static List<Match> Generate(int seed, int count)
    {
        Random random = new(seed);
        return Enumerable.Range(0, count)
            .Select(_ => Regex.Match(WbsElementGenerator.Next(random), TemplatePattern))
            .ToList();
    }
}
