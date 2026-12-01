using System.Globalization;
using StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;
using StockConsumptionPlanner.App.Features.Shared.ExcelImport;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.ImportMaterialDocuments;

public sealed class Mb51RowReader(
    OpenXmlWorksheetData worksheet,
    int rowNumber,
    IReadOnlyDictionary<Mb51Field, int> fieldColumnMap)
{
    private readonly List<Mb51RowErrorDto> _errors = new();

    public int RowNumber => rowNumber;

    public IReadOnlyList<Mb51RowErrorDto> Errors => _errors;

    public bool HasError(Mb51Field field)
    {
        string key = field.ToString();
        return _errors.Any(error => error.Field == key);
    }

    public Mb51Record Read()
    {
        return new Mb51Record
        {
            SourceRowNumber = rowNumber,
            EntryDate = ReadDate(Mb51Field.EntryDate) ?? default,
            EntryTime = ReadTime(Mb51Field.EntryTime) ?? default,
            PostingDate = ReadDate(Mb51Field.PostingDate) ?? default,
            DocumentDate = ReadDate(Mb51Field.DocumentDate) ?? default,
            MaterialDocument = ReadText(Mb51Field.MaterialDocument) ?? string.Empty,
            MaterialDocumentItem = ReadItemNumber(Mb51Field.MaterialDocumentItem) ?? string.Empty,
            MaterialDocumentYear = ReadYear(Mb51Field.MaterialDocumentYear) ?? 0,
            WbsElement = ReadText(Mb51Field.WbsElement),
            Batch = ReadText(Mb51Field.Batch),
            Material = ReadText(Mb51Field.Material) ?? string.Empty,
            MaterialDescription = ReadText(Mb51Field.MaterialDescription),
            StorageLocation = ReadText(Mb51Field.StorageLocation),
            MovementType = ReadText(Mb51Field.MovementType) ?? string.Empty,
            MovementTypeText = ReadText(Mb51Field.MovementTypeText),
            Quantity = ReadDecimal(Mb51Field.Quantity) ?? 0m,
            BaseUnitOfMeasure = ReadText(Mb51Field.BaseUnitOfMeasure) ?? string.Empty,
            AmountInLocalCurrency = ReadDecimal(Mb51Field.AmountInLocalCurrency),
            Currency = ReadText(Mb51Field.Currency),
            Vendor = ReadText(Mb51Field.Vendor),
            VendorName = ReadText(Mb51Field.VendorName),
            DebitCreditIndicator = ReadText(Mb51Field.DebitCreditIndicator),
            ReceiptIndicator = ReadText(Mb51Field.ReceiptIndicator),
            MovementIndicator = ReadText(Mb51Field.MovementIndicator),
            SpecialStock = ReadText(Mb51Field.SpecialStock),
            MaterialGroup = ReadText(Mb51Field.MaterialGroup),
            ProductHierarchy = ReadText(Mb51Field.ProductHierarchy),
            Reservation = ReadText(Mb51Field.Reservation),
            ReservationItem = ReadText(Mb51Field.ReservationItem),
            OrderNumber = ReadText(Mb51Field.OrderNumber),
            PurchaseOrder = ReadText(Mb51Field.PurchaseOrder),
            PurchaseOrderItem = ReadText(Mb51Field.PurchaseOrderItem),
            Contract = ReadText(Mb51Field.Contract),
            ContractItem = ReadText(Mb51Field.ContractItem),
            PurchaseRequisition = ReadText(Mb51Field.PurchaseRequisition),
            PurchaseRequisitionItem = ReadText(Mb51Field.PurchaseRequisitionItem),
            Network = ReadText(Mb51Field.Network),
            CostCenter = ReadText(Mb51Field.CostCenter)
        };
    }

    public static string NormalizeText(string? rawValue)
    {
        return (rawValue ?? string.Empty).Replace('\u00A0', ' ').Trim();
    }

    public static string PadItemNumber(string value)
    {
        return value.Length < Mb51FieldCatalog.ItemNumberLength && value.All(char.IsAsciiDigit)
            ? value.PadLeft(Mb51FieldCatalog.ItemNumberLength, '0')
            : value;
    }

    public static bool HasAtMostDecimals(decimal value, int scale)
    {
        return decimal.Round(value, scale) == value;
    }

    private string? ReadText(Mb51Field field)
    {
        string value = NormalizeText(GetCell(field)?.DisplayText);
        return CheckText(field, value);
    }

    private string? ReadItemNumber(Mb51Field field)
    {
        OpenXmlCellData? cell = GetCell(field);
        string value = NormalizeText(cell?.DisplayText);
        if (cell?.NumericValue is double numeric)
        {
            if (numeric < 0 || numeric != Math.Floor(numeric) || numeric > int.MaxValue)
            {
                AddError(
                    field,
                    value,
                    Mb51RowErrorCode.InvalidValue,
                    "Expected a whole item number.");
                return null;
            }

            value = ((int)numeric).ToString(CultureInfo.InvariantCulture);
        }

        return CheckText(field, PadItemNumber(value));
    }

    private string? CheckText(Mb51Field field, string value)
    {
        Mb51FieldMetadata metadata = Mb51FieldCatalog.GetMetadata(field);
        if (value.Length == 0)
        {
            AddRequiredErrorIfNeeded(metadata);
            return null;
        }

        if (metadata.MaxLength is int maxLength && value.Length > maxLength)
        {
            AddError(
                field,
                value,
                Mb51RowErrorCode.TooLong,
                $"{field} must be at most {maxLength} characters.");
            return null;
        }

        return value;
    }

    private int? ReadYear(Mb51Field field)
    {
        OpenXmlCellData? cell = GetCell(field);
        string rawValue = NormalizeText(cell?.DisplayText);
        if (rawValue.Length == 0)
        {
            AddRequiredErrorIfNeeded(Mb51FieldCatalog.GetMetadata(field));
            return null;
        }

        int? year = cell?.NumericValue is double numeric && numeric == Math.Floor(numeric)
            ? (int)numeric
            : int.TryParse(
                rawValue,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out int parsed)
                ? parsed
                : null;
        if (year is >= 1900 and <= 2999)
        {
            return year;
        }

        AddError(field, rawValue, Mb51RowErrorCode.InvalidValue, "Expected a 4-digit year.");
        return null;
    }

    private DateOnly? ReadDate(Mb51Field field)
    {
        OpenXmlCellData? cell = GetCell(field);
        string rawValue = NormalizeText(cell?.DisplayText);
        if (cell is null || rawValue.Length == 0 || ExcelCellParsers.IsSapInitialDate(rawValue))
        {
            AddRequiredErrorIfNeeded(Mb51FieldCatalog.GetMetadata(field));
            return null;
        }

        if (ExcelCellParsers.TryParseDate(cell, rawValue, out DateOnly date))
        {
            return date;
        }

        AddError(
            field,
            rawValue,
            Mb51RowErrorCode.InvalidValue,
            "Expected a date such as 31.12.2026.");
        return null;
    }

    private TimeOnly? ReadTime(Mb51Field field)
    {
        OpenXmlCellData? cell = GetCell(field);
        string rawValue = NormalizeText(cell?.DisplayText);
        if (cell is null || rawValue.Length == 0)
        {
            AddRequiredErrorIfNeeded(Mb51FieldCatalog.GetMetadata(field));
            return null;
        }

        if (ExcelCellParsers.TryParseTime(cell, rawValue, out TimeOnly time))
        {
            return time;
        }

        AddError(
            field,
            rawValue,
            Mb51RowErrorCode.InvalidValue,
            "Expected a time such as 14:05:09.");
        return null;
    }

    private decimal? ReadDecimal(Mb51Field field)
    {
        Mb51FieldMetadata metadata = Mb51FieldCatalog.GetMetadata(field);
        OpenXmlCellData? cell = GetCell(field);
        string rawValue = NormalizeText(cell?.DisplayText);
        if (rawValue.Length == 0)
        {
            AddRequiredErrorIfNeeded(metadata);
            return null;
        }

        decimal value;
        if (cell?.NumericValue is double numeric)
        {
            value = Convert.ToDecimal(numeric, CultureInfo.InvariantCulture);
        }
        else if (!ExcelCellParsers.TryParseSapDecimal(rawValue, out value))
        {
            AddError(
                field,
                rawValue,
                Mb51RowErrorCode.InvalidValue,
                "Expected a number such as 12,500-.");
            return null;
        }

        int scale = metadata.Scale ?? 0;
        if (!HasAtMostDecimals(value, scale))
        {
            AddError(
                field,
                rawValue,
                Mb51RowErrorCode.TooManyDecimals,
                $"{field} allows at most {scale} decimal places.");
            return null;
        }

        return value;
    }

    private void AddRequiredErrorIfNeeded(Mb51FieldMetadata metadata)
    {
        if (metadata.IsRequired)
        {
            AddError(
                metadata.Field,
                null,
                Mb51RowErrorCode.Required,
                $"{metadata.Field} is required.");
        }
    }

    private OpenXmlCellData? GetCell(Mb51Field field)
    {
        return fieldColumnMap.TryGetValue(field, out int columnIndex)
            ? worksheet.GetCell(rowNumber, columnIndex)
            : null;
    }

    private void AddError(Mb51Field field, string? rawValue, Mb51RowErrorCode code, string message)
    {
        _errors.Add(new Mb51RowErrorDto(rowNumber, field.ToString(), rawValue, code, message));
    }
}
