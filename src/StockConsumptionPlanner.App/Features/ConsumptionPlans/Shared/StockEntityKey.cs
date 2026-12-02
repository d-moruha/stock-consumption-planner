namespace StockConsumptionPlanner.App.Features.ConsumptionPlans.Shared;

/// <summary>
/// Groups stock rows that share a material, batch, and WBS element. Empty batch and WBS
/// mean the row has none. Plans are created for this group, not for one document row.
/// </summary>
public readonly record struct StockEntityKey(
    string MaterialNumber,
    string BatchNumber,
    string WbsElement)
{
    public static StockEntityKey From(string? materialNumber, string? batchNumber, string? wbsElement)
    {
        return new StockEntityKey(
            materialNumber?.Trim() ?? string.Empty,
            Normalize(batchNumber),
            Normalize(wbsElement));
    }

    public bool IsComplete => MaterialNumber.Length > 0;

    public override string ToString()
    {
        return $"{MaterialNumber}/{Display(BatchNumber)}/{Display(WbsElement)}";
    }

    public static string Normalize(string? value)
    {
        return value?.Trim() ?? string.Empty;
    }

    private static string Display(string value) => value.Length == 0 ? "—" : value;
}
