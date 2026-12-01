using System.Text.Json;

namespace StockConsumptionPlanner.App.Features.Shared.ExcelImport;

public delegate bool ImportFieldKeyParser<TField>(string? rawKey, out TField field)
    where TField : struct, Enum;

public sealed record ParsedColumnMapping<TField>(
    string? SheetName,
    int HeaderRowNumber,
    int DataStartRowNumber,
    Dictionary<TField, int> FieldColumnMap)
    where TField : struct, Enum;

public static class ColumnMappingJson
{
    public static bool TryParse<TField>(
        string? rawJson,
        ImportFieldKeyParser<TField> parseFieldKey,
        string fieldLabel,
        out ParsedColumnMapping<TField>? mapping,
        out string? error)
        where TField : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(parseFieldKey);

        mapping = null;
        error = null;

        if (string.IsNullOrWhiteSpace(rawJson))
        {
            error = "Column mapping JSON payload is required.";
            return false;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(rawJson);
            JsonElement root = document.RootElement;

            string? sheetName = null;
            int headerRowNumber = 1;
            if (TryGetPropertyIgnoreCase(root, "sheetName", out JsonElement sheetEl) &&
                sheetEl.ValueKind == JsonValueKind.String)
            {
                sheetName = sheetEl.GetString();
            }

            if (TryGetPropertyIgnoreCase(root, "headerRowNumber", out JsonElement headerEl) &&
                headerEl.TryGetInt32(out int headerRow))
            {
                headerRowNumber = headerRow;
            }

            int dataStartRowNumber = headerRowNumber + 1;
            if (TryGetPropertyIgnoreCase(root, "dataStartRowNumber", out JsonElement dataStartEl) &&
                dataStartEl.TryGetInt32(out int dataStartRow))
            {
                dataStartRowNumber = dataStartRow;
            }

            Dictionary<TField, int> fieldColumnMap = new();
            if (TryGetPropertyIgnoreCase(root, "fieldColumnMap", out JsonElement mapEl) &&
                mapEl.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in mapEl.EnumerateObject())
                {
                    if (!parseFieldKey(prop.Name, out TField field))
                    {
                        error = $"Unknown {fieldLabel} field key '{prop.Name}'.";
                        return false;
                    }

                    if (!TryParseColumnIndex(prop.Value, out int colIndex))
                    {
                        error = $"Invalid column index for field '{prop.Name}'.";
                        return false;
                    }

                    fieldColumnMap[field] = colIndex;
                }
            }

            mapping = new ParsedColumnMapping<TField>(
                sheetName,
                headerRowNumber,
                dataStartRowNumber,
                fieldColumnMap);
            return true;
        }
        catch (JsonException ex)
        {
            error = $"Invalid mapping JSON: {ex.Message}";
            return false;
        }
    }

    public static bool TryParseColumnIndex(JsonElement element, out int colIndex)
    {
        if (element.ValueKind == JsonValueKind.Number &&
            element.TryGetInt32(out colIndex) &&
            colIndex > 0)
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            string? text = element.GetString()?.Trim();
            if (!string.IsNullOrEmpty(text))
            {
                if (int.TryParse(text, out colIndex) && colIndex > 0)
                {
                    return true;
                }

                if (text.All(char.IsLetter))
                {
                    int result = 0;
                    foreach (char ch in text.ToUpperInvariant())
                    {
                        result = (result * 26) + (ch - 'A' + 1);
                    }

                    colIndex = result;
                    return colIndex > 0;
                }
            }
        }

        colIndex = 0;
        return false;
    }

    private static bool TryGetPropertyIgnoreCase(
        JsonElement element,
        string propertyName,
        out JsonElement value)
    {
        foreach (JsonProperty prop in element.EnumerateObject())
        {
            if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
