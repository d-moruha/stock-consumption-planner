using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;
using StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.App.Features.StockReport.Shared;
using StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

namespace StockConsumptionPlanner.App.Persistence;

public sealed class PlannerDbContext(DbContextOptions<PlannerDbContext> options) : DbContext(options)
{
    public DbSet<StockReportBatchEntity> StockReportBatches => Set<StockReportBatchEntity>();

    public DbSet<StockReportItemEntity> StockReportItems => Set<StockReportItemEntity>();

    public DbSet<ConsumptionPlan> ConsumptionPlans => Set<ConsumptionPlan>();

    public DbSet<MaterialDocumentItemEntity> MaterialDocumentItems =>
        Set<MaterialDocumentItemEntity>();

    public DbSet<WbsNode> WbsNodes => Set<WbsNode>();

    public DbSet<WbsElementMapping> WbsElementMappings => Set<WbsElementMapping>();

    public DbSet<WbsMappingRule> WbsMappingRules => Set<WbsMappingRule>();

    public DbSet<WbsHierarchyRevision> WbsHierarchyRevisions => Set<WbsHierarchyRevision>();

    public DbSet<FulfillmentMovementType> FulfillmentMovementTypes =>
        Set<FulfillmentMovementType>();

    public DbSet<FeatureConfigurationRevision> FeatureConfigurationRevisions =>
        Set<FeatureConfigurationRevision>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite stores DateTimeOffset as TEXT, which EF Core cannot compare or order in queries.
        // All timestamps are written in UTC, so the binary encoding keeps their chronological order.
        if (Database.IsSqlite())
        {
            configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlannerDbContext).Assembly);
    }
}
