using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

/// <summary>
/// A WBS element in the coding mask <c>TTT-XXXX-00-XXXXX.00</c>. SAP stores the external id
/// in at most <see cref="MaxLength"/> characters; the mask is configured in OPSK. This mask is
/// <see cref="CodingMaskLength"/> characters, and each <c>.00</c> block adds
/// <see cref="DetailBlockWidth"/>, so at most <see cref="MaxDetailBlocks"/> blocks fit.
/// </summary>
public sealed partial record WbsElementCode(
    string TypeCode,
    string Factory,
    string Year,
    string WorkObject,
    string Detail)
{
    public const int MaxLength = 24;

    public const int CodingMaskLength = 17;

    public const int DetailBlockWidth = 3;

    public const int MaxDetailBlocks = (MaxLength - CodingMaskLength) / DetailBlockWidth;

    public string Clarification => Detail[..2];

    public string? SubClarification => Detail.Length >= 5 ? Detail.Substring(3, 2) : null;

    public string? DetailBlock(int index)
    {
        if (index < 0)
        {
            return null;
        }

        string[] blocks = Detail.Split('.');
        return index < blocks.Length ? blocks[index] : null;
    }

    public static bool TryParse(string? value, [NotNullWhen(true)] out WbsElementCode? code)
    {
        code = null;
        if (value is null || value.Length > MaxLength)
        {
            return false;
        }

        Match match = TemplatePattern().Match(value);
        if (!match.Success)
        {
            return false;
        }

        code = new WbsElementCode(
            match.Groups["type"].Value,
            match.Groups["factory"].Value,
            match.Groups["year"].Value,
            match.Groups["object"].Value,
            match.Groups["detail"].Value);
        return true;
    }

    public bool IsNoYear(string? noYearValue)
    {
        return !string.IsNullOrEmpty(noYearValue)
            && string.Equals(Year, noYearValue, StringComparison.Ordinal);
    }

    [GeneratedRegex(
        @"\A(?<type>[A-Z]{3})-(?<factory>[A-Z0-9]{4})-(?<year>[0-9]{2})-(?<object>[A-Z0-9]{5})"
            + @"\.(?<detail>[0-9]{2}(?:\.[0-9]{2}){0,1})\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex TemplatePattern();
}
