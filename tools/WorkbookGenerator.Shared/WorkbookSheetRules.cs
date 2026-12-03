namespace StockReportGenerator;

internal static class WorkbookSheetRules
{
    internal static void EnsureValid(int rowCount, string sheetName)
    {
        if (rowCount < 1)
        {
            throw new ArgumentOutOfRangeException(
                "RowCount",
                rowCount,
                "Row count must be at least 1.");
        }

        if (string.IsNullOrWhiteSpace(sheetName))
        {
            throw new ArgumentException("Sheet name is required.", "SheetName");
        }

        if (sheetName.Length > 31)
        {
            throw new ArgumentException(
                "Sheet name must be at most 31 characters.",
                "SheetName");
        }

        if (sheetName.IndexOfAny(InvalidSheetNameChars) >= 0)
        {
            throw new ArgumentException(
                "Sheet name contains characters Excel does not allow.",
                "SheetName");
        }
    }

    private static readonly char[] InvalidSheetNameChars =
        [':', '\\', '/', '?', '*', '[', ']'];
}
