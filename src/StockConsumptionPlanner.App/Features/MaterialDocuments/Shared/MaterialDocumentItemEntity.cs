using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

public sealed class MaterialDocumentItemEntity
{
    public int Id { get; set; }

    public DateOnly EntryDate { get; set; }

    public TimeOnly EntryTime { get; set; }

    public DateOnly PostingDate { get; set; }

    public DateOnly DocumentDate { get; set; }

    public string MaterialDocument { get; set; } = string.Empty;

    public string MaterialDocumentItem { get; set; } = string.Empty;

    public int MaterialDocumentYear { get; set; }

    public string? WbsElement { get; set; }

    public string? Batch { get; set; }

    public string Material { get; set; } = string.Empty;

    public string? MaterialDescription { get; set; }

    public string? StorageLocation { get; set; }

    public string MovementType { get; set; } = string.Empty;

    public string? MovementTypeText { get; set; }

    public decimal Quantity { get; set; }

    public string BaseUnitOfMeasure { get; set; } = string.Empty;

    public decimal? AmountInLocalCurrency { get; set; }

    public string? Currency { get; set; }

    public string? Vendor { get; set; }

    public string? VendorName { get; set; }

    public string? DebitCreditIndicator { get; set; }

    public string? ReceiptIndicator { get; set; }

    public string? MovementIndicator { get; set; }

    public string? SpecialStock { get; set; }

    public string? MaterialGroup { get; set; }

    public string? ProductHierarchy { get; set; }

    public string? Reservation { get; set; }

    public string? ReservationItem { get; set; }

    public string? OrderNumber { get; set; }

    public string? PurchaseOrder { get; set; }

    public string? PurchaseOrderItem { get; set; }

    public string? Contract { get; set; }

    public string? ContractItem { get; set; }

    public string? PurchaseRequisition { get; set; }

    public string? PurchaseRequisitionItem { get; set; }

    public string? Network { get; set; }

    public string? CostCenter { get; set; }

    public string RowHash { get; set; } = string.Empty;

    public string SourceFileName { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public void CopyFrom(Mb51Record record)
    {
        ArgumentNullException.ThrowIfNull(record);

        EntryDate = record.EntryDate;
        EntryTime = record.EntryTime;
        PostingDate = record.PostingDate;
        DocumentDate = record.DocumentDate;
        MaterialDocument = record.MaterialDocument;
        MaterialDocumentItem = record.MaterialDocumentItem;
        MaterialDocumentYear = record.MaterialDocumentYear;
        WbsElement = record.WbsElement;
        Batch = record.Batch;
        Material = record.Material;
        MaterialDescription = record.MaterialDescription;
        StorageLocation = record.StorageLocation;
        MovementType = record.MovementType;
        MovementTypeText = record.MovementTypeText;
        Quantity = record.Quantity;
        BaseUnitOfMeasure = record.BaseUnitOfMeasure;
        AmountInLocalCurrency = record.AmountInLocalCurrency;
        Currency = record.Currency;
        Vendor = record.Vendor;
        VendorName = record.VendorName;
        DebitCreditIndicator = record.DebitCreditIndicator;
        ReceiptIndicator = record.ReceiptIndicator;
        MovementIndicator = record.MovementIndicator;
        SpecialStock = record.SpecialStock;
        MaterialGroup = record.MaterialGroup;
        ProductHierarchy = record.ProductHierarchy;
        Reservation = record.Reservation;
        ReservationItem = record.ReservationItem;
        OrderNumber = record.OrderNumber;
        PurchaseOrder = record.PurchaseOrder;
        PurchaseOrderItem = record.PurchaseOrderItem;
        Contract = record.Contract;
        ContractItem = record.ContractItem;
        PurchaseRequisition = record.PurchaseRequisition;
        PurchaseRequisitionItem = record.PurchaseRequisitionItem;
        Network = record.Network;
        CostCenter = record.CostCenter;
    }

    public Mb51Record ToRecord()
    {
        return new Mb51Record
        {
            EntryDate = EntryDate,
            EntryTime = EntryTime,
            PostingDate = PostingDate,
            DocumentDate = DocumentDate,
            MaterialDocument = MaterialDocument,
            MaterialDocumentItem = MaterialDocumentItem,
            MaterialDocumentYear = MaterialDocumentYear,
            WbsElement = WbsElement,
            Batch = Batch,
            Material = Material,
            MaterialDescription = MaterialDescription,
            StorageLocation = StorageLocation,
            MovementType = MovementType,
            MovementTypeText = MovementTypeText,
            Quantity = Quantity,
            BaseUnitOfMeasure = BaseUnitOfMeasure,
            AmountInLocalCurrency = AmountInLocalCurrency,
            Currency = Currency,
            Vendor = Vendor,
            VendorName = VendorName,
            DebitCreditIndicator = DebitCreditIndicator,
            ReceiptIndicator = ReceiptIndicator,
            MovementIndicator = MovementIndicator,
            SpecialStock = SpecialStock,
            MaterialGroup = MaterialGroup,
            ProductHierarchy = ProductHierarchy,
            Reservation = Reservation,
            ReservationItem = ReservationItem,
            OrderNumber = OrderNumber,
            PurchaseOrder = PurchaseOrder,
            PurchaseOrderItem = PurchaseOrderItem,
            Contract = Contract,
            ContractItem = ContractItem,
            PurchaseRequisition = PurchaseRequisition,
            PurchaseRequisitionItem = PurchaseRequisitionItem,
            Network = Network,
            CostCenter = CostCenter
        };
    }
}

public sealed class MaterialDocumentItemEntityConfiguration
    : IEntityTypeConfiguration<MaterialDocumentItemEntity>
{
    public const int RowHashLength = 64;

    public const int SourceFileNameMaxLength = 512;

    public void Configure(EntityTypeBuilder<MaterialDocumentItemEntity> entity)
    {
        entity.ToTable("MaterialDocumentItems");
        entity.HasKey(item => item.Id);

        foreach (Mb51FieldMetadata metadata in Mb51FieldCatalog.All)
        {
            if (metadata.MaxLength is int maxLength)
            {
                entity.Property(metadata.Key).HasMaxLength(maxLength);
            }

            if (metadata.Scale is int scale)
            {
                entity.Property(metadata.Key).HasPrecision(18, scale);
            }
        }

        entity.Property(item => item.MaterialDocument).IsRequired();
        entity.Property(item => item.MaterialDocumentItem).IsRequired();
        entity.Property(item => item.Material).IsRequired();
        entity.Property(item => item.MovementType).IsRequired();
        entity.Property(item => item.BaseUnitOfMeasure).IsRequired();
        entity.Property(item => item.RowHash)
            .HasMaxLength(RowHashLength)
            .IsFixedLength()
            .IsRequired();
        entity.Property(item => item.SourceFileName)
            .HasMaxLength(SourceFileNameMaxLength)
            .IsRequired();
        entity.Property(item => item.CreatedAtUtc).IsRequired();
        entity.Property(item => item.UpdatedAtUtc).IsRequired();

        entity.HasIndex(item => new
            {
                item.MaterialDocument,
                item.MaterialDocumentItem,
                item.MaterialDocumentYear
            })
            .IsUnique();
        entity.HasIndex(item => item.PostingDate);
        entity.HasIndex(item => item.Material);
        entity.HasIndex(item => item.MovementType);
    }
}
