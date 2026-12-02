using System.Text.RegularExpressions;
using StockReportGenerator;

namespace StockConsumptionPlanner.Tests.Features.StockReport;

public sealed class WbsElementGeneratorTests
{
    public const string TemplatePattern =
        "^(?<type>[A-Z]{3})-(?<factory>[A-Z0-9]{4})-(?<year>[0-9]{2})-"
        + @"(?<object>[A-Z0-9]{5})(?<block>\.[0-9]{2}){1,2}$";

    [Fact]
    public void Next_FixedSeed_FollowsTemplate()
    {
        foreach (Match match in Generate(seed: 42, count: 1000))
        {
            Assert.True(match.Success);
            Assert.True(match.Value.Length <= WbsElementGenerator.MaxLength);

            string type = match.Groups["type"].Value;
            string factory = match.Groups["factory"].Value;
            string workObject = match.Groups["object"].Value;
            if (WbsElementGenerator.MainFactoryTypeCodes.Contains(type))
            {
                Assert.Equal(WbsElementGenerator.MainFactory, factory);
                Assert.Contains(workObject, WbsElementGenerator.MainFactoryDepartments);
            }
            else if (type == WbsElementGenerator.ServiceTypeCode)
            {
                Assert.Contains(factory, WbsElementGenerator.OtherFactories);
                Assert.Contains(workObject, WbsElementGenerator.MainFactoryDepartments);
            }
            else
            {
                Assert.Contains(type, WbsElementGenerator.PlaceholderOtherFactoryTypeCodes);
                Assert.Contains(factory, WbsElementGenerator.OtherFactories);
                Assert.Contains(workObject, WbsElementGenerator.OtherFactoryObjects);
            }
        }
    }

    [Fact]
    public void Next_FixedSeed_CoversTypeYearAndFormCases()
    {
        List<Match> matches = Generate(seed: 42, count: 1000);
        IEnumerable<string> types = WbsElementGenerator.MainFactoryTypeCodes
            .Append(WbsElementGenerator.ServiceTypeCode)
            .Concat(WbsElementGenerator.PlaceholderOtherFactoryTypeCodes);

        foreach (string type in types)
        {
            Assert.Contains(matches, match => match.Groups["type"].Value == type);
        }

        Assert.Contains(matches, match =>
            match.Groups["year"].Value == WbsElementGenerator.PlaceholderNoYear);
        Assert.Contains(matches, match =>
            match.Groups["year"].Value != WbsElementGenerator.PlaceholderNoYear);
        foreach (int blockCount in new[] { 1, 2, WbsElementGenerator.MaxDetailBlocks })
        {
            Assert.Contains(matches, match => match.Groups["block"].Captures.Count == blockCount);
        }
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
