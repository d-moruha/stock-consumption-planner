using StockConsumptionPlanner.E2E.Infrastructure;

namespace StockConsumptionPlanner.Performance;

[CollectionDefinition(Name)]
public sealed class PerformanceCollection : ICollectionFixture<PlaywrightFixture>
{
    public const string Name = "Performance";
}
