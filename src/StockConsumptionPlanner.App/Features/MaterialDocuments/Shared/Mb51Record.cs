namespace StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

public readonly record struct Mb51DocumentKey(
    string MaterialDocument,
    string MaterialDocumentItem,
    int MaterialDocumentYear)
{
    public override string ToString()
    {
        return $"{MaterialDocument} / {MaterialDocumentItem} / {MaterialDocumentYear}";
    }
}

public sealed record Mb51Record
{
    public int SourceRowNumber { get; init; }

    public DateOnly EntryDate { get; init; }

    public TimeOnly EntryTime { get; init; }

    public DateOnly PostingDate { get; init; }

    public DateOnly DocumentDate { get; init; }

    public string MaterialDocument { get; init; } = string.Empty;

    public string MaterialDocumentItem { get; init; } = string.Empty;

    public int MaterialDocumentYear { get; init; }

    public string? WbsElement { get; init; }

    public string? Batch { get; init; }

    public string Material { get; init; } = string.Empty;

    public string? MaterialDescription { get; init; }

    public string? StorageLocation { get; init; }

    public string MovementType { get; init; } = string.Empty;

    public string? MovementTypeText { get; init; }

    public decimal Quantity { get; init; }

    public string BaseUnitOfMeasure { get; init; } = string.Empty;

    public decimal? AmountInLocalCurrency { get; init; }

    public string? Currency { get; init; }

    public string? Vendor { get; init; }

    public string? VendorName { get; init; }

    public string? DebitCreditIndicator { get; init; }

    public string? ReceiptIndicator { get; init; }

    public string? MovementIndicator { get; init; }

    public string? SpecialStock { get; init; }

    public string? MaterialGroup { get; init; }

    public string? ProductHierarchy { get; init; }

    public string? Reservation { get; init; }

    public string? ReservationItem { get; init; }

    public string? OrderNumber { get; init; }

    public string? PurchaseOrder { get; init; }

    public string? PurchaseOrderItem { get; init; }

    public string? Contract { get; init; }

    public string? ContractItem { get; init; }

    public string? PurchaseRequisition { get; init; }

    public string? PurchaseRequisitionItem { get; init; }

    public string? Network { get; init; }

    public string? CostCenter { get; init; }

    public Mb51DocumentKey Key => new(MaterialDocument, MaterialDocumentItem, MaterialDocumentYear);

    public object? GetValue(Mb51Field field)
    {
        return field switch
        {
            Mb51Field.EntryDate => EntryDate,
            Mb51Field.EntryTime => EntryTime,
            Mb51Field.PostingDate => PostingDate,
            Mb51Field.DocumentDate => DocumentDate,
            Mb51Field.MaterialDocument => MaterialDocument,
            Mb51Field.MaterialDocumentItem => MaterialDocumentItem,
            Mb51Field.MaterialDocumentYear => MaterialDocumentYear,
            Mb51Field.WbsElement => WbsElement,
            Mb51Field.Batch => Batch,
            Mb51Field.Material => Material,
            Mb51Field.MaterialDescription => MaterialDescription,
            Mb51Field.StorageLocation => StorageLocation,
            Mb51Field.MovementType => MovementType,
            Mb51Field.MovementTypeText => MovementTypeText,
            Mb51Field.Quantity => Quantity,
            Mb51Field.BaseUnitOfMeasure => BaseUnitOfMeasure,
            Mb51Field.AmountInLocalCurrency => AmountInLocalCurrency,
            Mb51Field.Currency => Currency,
            Mb51Field.Vendor => Vendor,
            Mb51Field.VendorName => VendorName,
            Mb51Field.DebitCreditIndicator => DebitCreditIndicator,
            Mb51Field.ReceiptIndicator => ReceiptIndicator,
            Mb51Field.MovementIndicator => MovementIndicator,
            Mb51Field.SpecialStock => SpecialStock,
            Mb51Field.MaterialGroup => MaterialGroup,
            Mb51Field.ProductHierarchy => ProductHierarchy,
            Mb51Field.Reservation => Reservation,
            Mb51Field.ReservationItem => ReservationItem,
            Mb51Field.OrderNumber => OrderNumber,
            Mb51Field.PurchaseOrder => PurchaseOrder,
            Mb51Field.PurchaseOrderItem => PurchaseOrderItem,
            Mb51Field.Contract => Contract,
            Mb51Field.ContractItem => ContractItem,
            Mb51Field.PurchaseRequisition => PurchaseRequisition,
            Mb51Field.PurchaseRequisitionItem => PurchaseRequisitionItem,
            Mb51Field.Network => Network,
            Mb51Field.CostCenter => CostCenter,
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null)
        };
    }
}
