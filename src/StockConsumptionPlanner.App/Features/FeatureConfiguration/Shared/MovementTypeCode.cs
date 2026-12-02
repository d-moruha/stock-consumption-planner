using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

public static partial class MovementTypeCode
{
    public const int MaxLength = 3;

    public static bool TryNormalize(string? value, [NotNullWhen(true)] out string? code)
    {
        code = null;
        string candidate = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!CodePattern().IsMatch(candidate))
        {
            return false;
        }

        code = candidate;
        return true;
    }

    [GeneratedRegex(@"\A[A-Z0-9]{1,3}\z", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}
