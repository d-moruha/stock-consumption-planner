using System.Text;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

public static class Mb51HeaderMatcher
{
    private static readonly Dictionary<string, Mb51Field> FieldsByHeader = BuildIndex();

    public static string Normalize(string? header)
    {
        if (string.IsNullOrWhiteSpace(header))
        {
            return string.Empty;
        }

        StringBuilder builder = new(header.Length);
        bool pendingSpace = false;
        foreach (char ch in header.Trim())
        {
            if (char.IsWhiteSpace(ch))
            {
                pendingSpace = true;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }

    public static bool TryMatch(string? header, out Mb51Field field)
    {
        return FieldsByHeader.TryGetValue(Normalize(header), out field);
    }

    public static Dictionary<Mb51Field, int> SuggestMapping(
        IReadOnlyList<(int ColumnIndex, string HeaderText)> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);

        Dictionary<Mb51Field, int> result = new();
        foreach ((int columnIndex, string headerText) in
            columns.OrderBy(column => column.ColumnIndex))
        {
            if (TryMatch(headerText, out Mb51Field field) && !result.ContainsKey(field))
            {
                result[field] = columnIndex;
            }
        }

        return result;
    }

    private static Dictionary<string, Mb51Field> BuildIndex()
    {
        Dictionary<string, Mb51Field> index = new(StringComparer.OrdinalIgnoreCase);
        foreach (Mb51FieldMetadata metadata in Mb51FieldCatalog.All)
        {
            foreach (string form in metadata.HeaderForms)
            {
                string normalized = Normalize(form);
                if (index.TryGetValue(normalized, out Mb51Field existing) &&
                    existing != metadata.Field)
                {
                    throw new InvalidOperationException(
                        $"MB51 header '{form}' is used by both {existing} and {metadata.Field}.");
                }

                index[normalized] = metadata.Field;
            }
        }

        return index;
    }
}
