using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

public sealed class FulfillmentMovementType
{
    public string MovementType { get; set; } = string.Empty;

    public DateTimeOffset AddedAtUtc { get; set; }
}

public sealed class FeatureConfigurationSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; }

    public int Revision { get; set; }

    public FulfillmentWbsMatching WbsMatching { get; set; } = FulfillmentWbsMatching.Strict;

    public int? WbsHierarchyLevel { get; set; }

    public int FulfillmentClosingDay { get; set; } = FulfillmentClosing.DefaultDay;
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

public sealed class FeatureConfigurationSettingsConfiguration
    : IEntityTypeConfiguration<FeatureConfigurationSettings>
{
    public void Configure(EntityTypeBuilder<FeatureConfigurationSettings> entity)
    {
        entity.ToTable("FeatureConfigurationSettings");
        entity.HasKey(settings => settings.Id);
        entity.Property(settings => settings.Id).ValueGeneratedNever();
        entity.Property(settings => settings.Revision).IsConcurrencyToken();
        entity.Property(settings => settings.WbsMatching)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        entity.HasData(new FeatureConfigurationSettings
        {
            Id = FeatureConfigurationSettings.SingletonId,
            Revision = 0,
            WbsMatching = FulfillmentWbsMatching.Strict,
            FulfillmentClosingDay = FulfillmentClosing.DefaultDay
        });
    }
}
