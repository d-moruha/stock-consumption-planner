using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

/// <summary>
/// A WBS element in the template <c>TTT-XXXX-00-XXXXX.00</c>, where the <c>.00</c> detail block
/// repeats 1 to <see cref="MaxDetailBlocks"/> times. <see cref="Detail"/> holds every block,
/// for example <c>02.01.03</c>.
/// </summary>
public sealed partial record WbsElementCode(
    string TypeCode,
    string Factory,
    string Year,
    string WorkObject,
    string Detail)
{
    public const int MaxDetailBlocks = 10;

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
        if (value is null)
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
            + @"\.(?<detail>[0-9]{2}(?:\.[0-9]{2}){0,9})\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex TemplatePattern();
}
