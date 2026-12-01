using System.Text.Json.Serialization;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Mb51Field
{
    EntryDate = 0,
    EntryTime = 1,
    PostingDate = 2,
    DocumentDate = 3,
    MaterialDocument = 4,
    MaterialDocumentItem = 5,
    MaterialDocumentYear = 6,
    WbsElement = 7,
    Batch = 8,
    Material = 9,
    MaterialDescription = 10,
    StorageLocation = 11,
    MovementType = 12,
    MovementTypeText = 13,
    Quantity = 14,
    BaseUnitOfMeasure = 15,
    AmountInLocalCurrency = 16,
    Currency = 17,
    Vendor = 18,
    VendorName = 19,
    DebitCreditIndicator = 20,
    ReceiptIndicator = 21,
    MovementIndicator = 22,
    SpecialStock = 23,
    MaterialGroup = 24,
    ProductHierarchy = 25,
    Reservation = 26,
    ReservationItem = 27,
    OrderNumber = 28,
    PurchaseOrder = 29,
    PurchaseOrderItem = 30,
    Contract = 31,
    ContractItem = 32,
    PurchaseRequisition = 33,
    PurchaseRequisitionItem = 34,
    Network = 35,
    CostCenter = 36
}

public enum Mb51FieldType
{
    Text = 0,
    ItemNumber = 1,
    Year = 2,
    Date = 3,
    Time = 4,
    Decimal = 5
}
