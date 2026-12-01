using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace StockConsumptionPlanner.App.Features.MaterialDocuments.Shared;

public static class Mb51RowHash
{
    public const string FormatPrefix = "mb51:v1\n";

    public const char Separator = '\u001F';

    public const string NullToken = "\u2400";

    public static string Compute(Mb51Record record)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(BuildCanonicalString(record));
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    public static string BuildCanonicalString(Mb51Record record)
    {
        ArgumentNullException.ThrowIfNull(record);

        StringBuilder builder = new(FormatPrefix);
        for (int index = 0; index < Mb51FieldCatalog.All.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(Separator);
            }

            builder.Append(Format(record.GetValue(Mb51FieldCatalog.All[index].Field)));
        }

        return builder.ToString();
    }

    public static string Format(object? value)
    {
        return value switch
        {
            null => NullToken,
            string text => text,
            DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TimeOnly time => time.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            int number => number.ToString(CultureInfo.InvariantCulture),
            decimal number => FormatDecimal(number),
            _ => throw new ArgumentException($"Unsupported MB51 value type {value.GetType()}.")
        };
    }

    public static string FormatDecimal(decimal value)
    {
        return value == 0m
            ? "0"
            : value.ToString("0.############################", CultureInfo.InvariantCulture);
    }
}
