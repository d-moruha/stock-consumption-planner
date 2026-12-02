using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

public sealed class WbsNode
{
    public int Id { get; set; }

    public int? ParentId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string NormalizedName { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public int Version { get; set; }

    public WbsNodeSnapshot ToSnapshot() => new(Id, ParentId, Name, SortOrder);
}

public sealed class WbsElementMapping
{
    public string WbsElement { get; set; } = string.Empty;

    public int NodeId { get; set; }

    public DateTimeOffset MappedAtUtc { get; set; }
}

public sealed class WbsMappingRule
{
    public int Id { get; set; }

    public int NodeId { get; set; }

    public int Position { get; set; }

    public string? TypeCode { get; set; }

    public string? Factory { get; set; }

    public string? Year { get; set; }

    public string? WorkObject { get; set; }

    public string? Clarification { get; set; }

    public string? SubClarification { get; set; }

    public string? FurtherDetails { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public WbsRulePattern Pattern =>
        new(
            TypeCode,
            Factory,
            Year,
            WorkObject,
            Clarification,
            SubClarification,
            FurtherDetails);

    public void Apply(WbsRulePattern pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        TypeCode = pattern.TypeCode;
        Factory = pattern.Factory;
        Year = pattern.Year;
        WorkObject = pattern.WorkObject;
        Clarification = pattern.Clarification;
        SubClarification = pattern.SubClarification;
        FurtherDetails = pattern.FurtherDetails;
    }

    public WbsRuleSnapshot ToSnapshot() => new(Id, NodeId, Position, Pattern);
}

/// <summary>Single row whose revision guards every structural and rule change.</summary>
public sealed class WbsHierarchyRevision
{
    public const int SingletonId = 1;

    public int Id { get; set; }

    public int Revision { get; set; }
}

public sealed class WbsNodeConfiguration : IEntityTypeConfiguration<WbsNode>
{
    public void Configure(EntityTypeBuilder<WbsNode> entity)
    {
        entity.ToTable("WbsNodes");
        entity.HasKey(n => n.Id);
        entity.Property(n => n.Name).HasMaxLength(WbsHierarchyRules.MaxNameLength).IsRequired();
        entity.Property(n => n.NormalizedName)
            .HasMaxLength(WbsHierarchyRules.MaxNameLength)
            .IsRequired();
        entity.Property(n => n.CreatedAtUtc).IsRequired();
        entity.Property(n => n.UpdatedAtUtc).IsRequired();
        entity.Property(n => n.Version).IsConcurrencyToken();

        entity.HasOne<WbsNode>()
            .WithMany()
            .HasForeignKey(n => n.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(n => new { n.ParentId, n.NormalizedName }).IsUnique();
    }
}

public sealed class WbsElementMappingConfiguration : IEntityTypeConfiguration<WbsElementMapping>
{
    public void Configure(EntityTypeBuilder<WbsElementMapping> entity)
    {
        entity.ToTable("WbsElementMappings");
        entity.HasKey(m => m.WbsElement);
        entity.Property(m => m.WbsElement).HasMaxLength(WbsHierarchyRules.MaxWbsElementLength);
        entity.Property(m => m.MappedAtUtc).IsRequired();

        entity.HasOne<WbsNode>()
            .WithMany()
            .HasForeignKey(m => m.NodeId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(m => m.NodeId);
    }
}

public sealed class WbsMappingRuleConfiguration : IEntityTypeConfiguration<WbsMappingRule>
{
    public void Configure(EntityTypeBuilder<WbsMappingRule> entity)
    {
        entity.ToTable("WbsMappingRules");
        entity.HasKey(r => r.Id);
        entity.Property(r => r.TypeCode).HasMaxLength(3);
        entity.Property(r => r.Factory).HasMaxLength(4);
        entity.Property(r => r.Year).HasMaxLength(2);
        entity.Property(r => r.WorkObject).HasMaxLength(5);
        entity.Property(r => r.Clarification).HasMaxLength(2);
        entity.Property(r => r.SubClarification).HasMaxLength(2);
        entity.Property(r => r.FurtherDetails).HasMaxLength(WbsRulePattern.MaxFurtherDetailsLength);
        entity.Property(r => r.CreatedAtUtc).IsRequired();
        entity.Ignore(r => r.Pattern);

        entity.HasOne<WbsNode>()
            .WithMany()
            .HasForeignKey(r => r.NodeId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(r => r.NodeId);
        entity.HasIndex(r => r.Position);
    }
}

public sealed class WbsHierarchyRevisionConfiguration
    : IEntityTypeConfiguration<WbsHierarchyRevision>
{
    public void Configure(EntityTypeBuilder<WbsHierarchyRevision> entity)
    {
        entity.ToTable("WbsHierarchyRevisions");
        entity.HasKey(r => r.Id);
        entity.Property(r => r.Id).ValueGeneratedNever();
        entity.Property(r => r.Revision).IsConcurrencyToken();
        entity.HasData(new WbsHierarchyRevision { Id =
            WbsHierarchyRevision.SingletonId, Revision = 0 });
    }
}
