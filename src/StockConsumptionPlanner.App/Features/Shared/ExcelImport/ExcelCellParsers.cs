using System.Globalization;

namespace StockConsumptionPlanner.App.Features.Shared.ExcelImport;

public static class ExcelCellParsers
{
    private const double MaxExcelSerial = 2958466;

    private const int SecondsPerDay = 24 * 60 * 60;

    private static readonly string[] DateFormats =
    [
        "dd.MM.yyyy", "d.M.yyyy", "dd.MM.yy", "dd.MM.yyyy HH:mm:ss", "dd.MM.yyyy H:mm",
        "yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss", "yyyyMMdd", "dd/MM/yyyy", "d/M/yyyy"
    ];

    private static readonly string[] TimeFormats =
    [
        "HH:mm:ss", "H:mm:ss", "HH:mm", "H:mm", "HHmmss"
    ];

    public static bool TryParseFlexibleDecimal(string? rawInput, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return false;
        }

        string cleaned = rawInput
            .Trim()
            .Replace("\u00A0", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("'", string.Empty, StringComparison.Ordinal);

        int lastComma = cleaned.LastIndexOf(',');
        int lastDot = cleaned.LastIndexOf('.');

        if (lastComma >= 0 && lastDot >= 0)
        {
            if (lastComma > lastDot)
            {
                cleaned = cleaned.Replace(".", string.Empty, StringComparison.Ordinal)
                    .Replace(',', '.');
            }
            else
            {
                cleaned = cleaned.Replace(",", string.Empty, StringComparison.Ordinal);
            }
        }
        else if (lastComma >= 0)
        {
            cleaned = cleaned.Replace(',', '.');
        }

        return decimal.TryParse(
            cleaned,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value);
    }

    /// <summary>Parses SAP list numbers, which put the sign after the value (12,500-).</summary>
    public static bool TryParseSapDecimal(string? rawInput, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return false;
        }

        string trimmed = rawInput.Trim();
        bool negative = false;
        if (trimmed.EndsWith('-'))
        {
            negative = true;
            trimmed = trimmed[..^1];
        }
        else if (trimmed.EndsWith('+'))
        {
            trimmed = trimmed[..^1];
        }

        if (negative && (trimmed.StartsWith('-') || trimmed.StartsWith('+')))
        {
            return false;
        }

        if (!TryParseFlexibleDecimal(trimmed, out decimal parsed))
        {
            return false;
        }

        value = negative ? -parsed : parsed;
        return true;
    }

    public static bool TryParseDate(OpenXmlCellData cell, string rawValue, out DateOnly date)
    {
        ArgumentNullException.ThrowIfNull(cell);

        if (cell.NumericValue is double serial && serial is >= 1 and < MaxExcelSerial)
        {
            date = DateOnly.FromDateTime(DateTime.FromOADate(serial));
            return true;
        }

        return TryParseDateText(rawValue, out date);
    }

    public static bool TryParseDateText(string? rawValue, out DateOnly date)
    {
        if (DateTime.TryParseExact(
                rawValue?.Trim(),
                DateFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces,
                out DateTime parsed))
        {
            date = DateOnly.FromDateTime(parsed);
            return true;
        }

        date = default;
        return false;
    }

    /// <summary>
    /// Reads a time from an Excel day fraction (or the fractional part of a date-time serial),
    /// rounded to whole seconds, or from text such as 14:05:09.
    /// </summary>
    public static bool TryParseTime(OpenXmlCellData cell, string rawValue, out TimeOnly time)
    {
        ArgumentNullException.ThrowIfNull(cell);

        if (cell.NumericValue is double serial)
        {
            return TryParseTimeSerial(serial, out time);
        }

        return TryParseTimeText(rawValue, out time);
    }

    public static bool TryParseTimeSerial(double serial, out TimeOnly time)
    {
        if (serial is < 0 or >= MaxExcelSerial || double.IsNaN(serial))
        {
            time = default;
            return false;
        }

        double fraction = serial - Math.Floor(serial);
        int seconds = (int)Math.Round(fraction * SecondsPerDay, MidpointRounding.AwayFromZero);
        time = TimeOnly.FromTimeSpan(TimeSpan.FromSeconds(Math.Min(seconds, SecondsPerDay - 1)));
        return true;
    }

    public static bool TryParseTimeText(string? rawValue, out TimeOnly time)
    {
        return TimeOnly.TryParseExact(
            rawValue?.Trim(),
            TimeFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces,
            out time);
    }

    public static bool IsSapInitialDate(string rawValue)
    {
        return rawValue is "00.00.0000" or "00000000" or "0000-00-00";
    }
}
