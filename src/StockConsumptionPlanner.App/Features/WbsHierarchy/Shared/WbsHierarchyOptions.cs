namespace StockConsumptionPlanner.App.Features.WbsHierarchy.Shared;

public sealed class WbsHierarchyOptions
{
    public const string SectionName = "WbsHierarchy";

    /// <summary>The two-digit year that means "no year"; empty until it is confirmed.</summary>
    public string? NoYearValue { get; set; }

    public void Validate()
    {
        if (string.IsNullOrEmpty(NoYearValue))
        {
            return;
        }

        if (NoYearValue.Length != 2 || !NoYearValue.All(char.IsAsciiDigit))
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(NoYearValue)} must be empty or 2 digits.");
        }
    }
}
