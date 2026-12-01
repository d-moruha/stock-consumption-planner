using System.Globalization;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

public sealed record Mb51FieldMetadata(
    Mb51Field Field,
    string EnglishName,
    string UkrainianHeader,
    string SapField,
    Mb51FieldType DataType,
    bool IsRequired,
    int? MaxLength,
    int? Scale,
    IReadOnlyList<string> Aliases)
{
    public string Key => Field.ToString();

    public IEnumerable<string> HeaderForms =>
        new[] { UkrainianHeader, EnglishName, SapField, Key }.Concat(Aliases);

    public string GetDisplayName(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return string.Equals(
                culture.TwoLetterISOLanguageName,
                "uk",
                StringComparison.OrdinalIgnoreCase)
            ? UkrainianHeader
            : EnglishName;
    }
}

public static class Mb51FieldCatalog
{
    public const int CodeMaxLength = 64;

    public const int TextMaxLength = 256;

    public const int ItemNumberLength = 4;

    public const int QuantityScale = 3;

    public const int AmountScale = 2;

    public static IReadOnlyList<Mb51FieldMetadata> All { get; } =
    [
        Date(Mb51Field.EntryDate, "Entry Date", "Дата введення", "CPUDT"),
        Time(Mb51Field.EntryTime, "Entry Time", "Час введення", "CPUTM"),
        Date(Mb51Field.PostingDate, "Posting Date", "Дата проводки", "BUDAT"),
        Date(Mb51Field.DocumentDate, "Document Date", "Дата документа", "BLDAT"),
        Code(Mb51Field.MaterialDocument, "Material Document", "Документ матеріалу", "MBLNR", true),
        new(
            Mb51Field.MaterialDocumentItem,
            "Material Document Item",
            "Позиція у док.мат.",
            "ZEILE",
            Mb51FieldType.ItemNumber,
            true,
            CodeMaxLength,
            null,
            []),
        new(
            Mb51Field.MaterialDocumentYear,
            "Material Document Year",
            "Рік документа матер.",
            "MJAHR",
            Mb51FieldType.Year,
            true,
            null,
            null,
            []),
        Code(
            Mb51Field.WbsElement,
            "WBS Element",
            "Елемент іерарх.стр.робіт",
            "PS_POSID",
            false,
            "Елемент ієрарх.стр.робіт"),
        Code(Mb51Field.Batch, "Batch", "Партія", "CHARG"),
        Code(Mb51Field.Material, "Material", "Матеріал", "MATNR", true),
        Text(Mb51Field.MaterialDescription, "Material Description", "Опис матеріалу", "MAKTX"),
        Code(Mb51Field.StorageLocation, "Storage Location", "Місце збереження", "LGORT"),
        Code(Mb51Field.MovementType, "Movement Type", "Тип руху", "BWART", true),
        Text(Mb51Field.MovementTypeText, "Movement Type Text", "Текст типу руху", "BTEXT"),
        Amount(Mb51Field.Quantity, "Quantity", "Кількість", "MENGE", true, QuantityScale),
        Code(
            Mb51Field.BaseUnitOfMeasure,
            "Base Unit of Measure",
            "Базис.один.виміру",
            "MEINS",
            true),
        Amount(
            Mb51Field.AmountInLocalCurrency,
            "Amount in Local Currency",
            "Сума у внут.вал.",
            "DMBTR",
            false,
            AmountScale),
        Code(Mb51Field.Currency, "Currency", "Валюта", "WAERS"),
        Code(Mb51Field.Vendor, "Vendor", "Постачальник", "LIFNR"),
        Text(Mb51Field.VendorName, "Vendor Name", "Назва постачальника", "NAME1"),
        Code(Mb51Field.DebitCreditIndicator, "Debit/Credit Indicator", "Індик.деб./кред.", "SHKZG"),
        Code(Mb51Field.ReceiptIndicator, "Receipt Indicator", "Індикат.надходження", "KZZUG"),
        Code(Mb51Field.MovementIndicator, "Movement Indicator", "Індикатор руху", "KZBEW"),
        Code(Mb51Field.SpecialStock, "Special Stock", "Особливий запас", "SOBKZ"),
        Code(Mb51Field.MaterialGroup, "Material Group", "Група матеріалів", "MATKL"),
        Code(Mb51Field.ProductHierarchy, "Product Hierarchy", "Ієрархія продуктів", "PRDHA"),
        Code(Mb51Field.Reservation, "Reservation", "Резервування", "RSNUM"),
        Code(Mb51Field.ReservationItem, "Reservation Item", "Номер позиції", "RSPOS"),
        Code(Mb51Field.OrderNumber, "Order", "Замовлення", "AUFNR"),
        Code(Mb51Field.PurchaseOrder, "Purchase Order", "Замовлення на купів.", "EBELN"),
        Code(Mb51Field.PurchaseOrderItem, "Purchase Order Item", "Позиція", "EBELP"),
        Code(Mb51Field.Contract, "Contract", "Контракт", "KONNR"),
        Code(Mb51Field.ContractItem, "Contract Item", "Поз Контракта", "KTPNR"),
        Code(Mb51Field.PurchaseRequisition, "Purchase Requisition", "Заявка на купівлю", "BANFN"),
        Code(
            Mb51Field.PurchaseRequisitionItem,
            "Purchase Requisition Item",
            "Позиція заявки",
            "BNFPO"),
        Code(Mb51Field.Network, "Network", "Мережевий графік", "NPLNR"),
        Code(Mb51Field.CostCenter, "Cost Center", "Місце виникн.витрат", "KOSTL")
    ];

    public static IEnumerable<Mb51FieldMetadata> Required =>
        All.Where(metadata => metadata.IsRequired);

    public static Mb51FieldMetadata GetMetadata(Mb51Field field)
    {
        return All[(int)field];
    }

    public static bool TryParseFieldKey(string? rawKey, out Mb51Field field)
    {
        if (!string.IsNullOrWhiteSpace(rawKey) &&
            Enum.TryParse(rawKey.Trim(), ignoreCase: true, out field) &&
            Enum.IsDefined(field))
        {
            return true;
        }

        return Mb51HeaderMatcher.TryMatch(rawKey, out field);
    }

    private static Mb51FieldMetadata Date(
        Mb51Field field,
        string english,
        string ukrainian,
        string sap)
    {
        return new(field, english, ukrainian, sap, Mb51FieldType.Date, true, null, null, []);
    }

    private static Mb51FieldMetadata Time(
        Mb51Field field,
        string english,
        string ukrainian,
        string sap)
    {
        return new(field, english, ukrainian, sap, Mb51FieldType.Time, true, null, null, []);
    }

    private static Mb51FieldMetadata Code(
        Mb51Field field,
        string english,
        string ukrainian,
        string sap,
        bool isRequired = false,
        params string[] aliases)
    {
        return new(
            field,
            english,
            ukrainian,
            sap,
            Mb51FieldType.Text,
            isRequired,
            CodeMaxLength,
            null,
            aliases);
    }

    private static Mb51FieldMetadata Text(
        Mb51Field field,
        string english,
        string ukrainian,
        string sap)
    {
        return new(
            field,
            english,
            ukrainian,
            sap,
            Mb51FieldType.Text,
            false,
            TextMaxLength,
            null,
            []);
    }

    private static Mb51FieldMetadata Amount(
        Mb51Field field,
        string english,
        string ukrainian,
        string sap,
        bool isRequired,
        int scale)
    {
        return new(
            field,
            english,
            ukrainian,
            sap,
            Mb51FieldType.Decimal,
            isRequired,
            null,
            scale,
            []);
    }
}
