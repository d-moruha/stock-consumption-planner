using System.Globalization;
using Microsoft.Extensions.Localization;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

public static class Mb51FieldLocalization
{
    public static string GetLocalizedName(this Mb51FieldMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        return metadata.GetDisplayName(CultureInfo.CurrentUICulture);
    }

    public static string GetLocalizedName(this Mb51Field field)
    {
        return Mb51FieldCatalog.GetMetadata(field).GetLocalizedName();
    }

    public static string GetLocalizedFieldName(string fieldKey)
    {
        return Mb51FieldCatalog.TryParseFieldKey(fieldKey, out Mb51Field field)
            ? field.GetLocalizedName()
            : fieldKey;
    }

    public static string GetLocalizedDescription(
        this Mb51FieldMetadata metadata,
        IStringLocalizer localizer)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(localizer);

        LocalizedString description = localizer[$"FieldDescription_{metadata.Key}"];
        return description.ResourceNotFound ? metadata.EnglishName : description.Value;
    }

    public static string GetLocalizedTypeName(
        this Mb51FieldMetadata metadata,
        IStringLocalizer localizer)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(localizer);

        LocalizedString typeName = localizer[$"FieldType_{metadata.DataType}"];
        return typeName.ResourceNotFound ? metadata.DataType.ToString() : typeName.Value;
    }
}
