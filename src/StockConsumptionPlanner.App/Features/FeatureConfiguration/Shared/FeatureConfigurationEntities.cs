using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

public sealed class FulfillmentMovementType
{
    public string MovementType { get; set; } = string.Empty;

    public DateTimeOffset AddedAtUtc { get; set; }
}

public sealed class FeatureConfigurationRevision
{
    public const int SingletonId = 1;

    public int Id { get; set; }

    public int Revision { get; set; }
}

public sealed class FulfillmentMovementTypeConfiguration
    : IEntityTypeConfiguration<FulfillmentMovementType>
{
    public void Configure(EntityTypeBuilder<FulfillmentMovementType> entity)
    {
        entity.ToTable("FulfillmentMovementTypes");
        entity.HasKey(type => type.MovementType);
        entity.Property(type => type.MovementType).HasMaxLength(MovementTypeCode.MaxLength);
        entity.Property(type => type.AddedAtUtc).IsRequired();
    }
}

public sealed class FeatureConfigurationRevisionConfiguration
    : IEntityTypeConfiguration<FeatureConfigurationRevision>
{
    public void Configure(EntityTypeBuilder<FeatureConfigurationRevision> entity)
    {
        entity.ToTable("FeatureConfigurationRevisions");
        entity.HasKey(revision => revision.Id);
        entity.Property(revision => revision.Id).ValueGeneratedNever();
        entity.Property(revision => revision.Revision).IsConcurrencyToken();
        entity.HasData(new FeatureConfigurationRevision
        {
            Id = FeatureConfigurationRevision.SingletonId,
            Revision = 0
        });
    }
}
