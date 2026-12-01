using Microsoft.Extensions.Localization;

namespace StockConsumptionPlanner.App.Features.Shared.ExcelImport;

public static class ExcelColumnText
{
    public static string GetHeaderText(DetectedExcelColumnDto column, IStringLocalizer localizer)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(localizer);

        return column.HeaderText == $"Column {column.ColumnLetter}"
            ? localizer["UnnamedColumn", column.ColumnLetter]
            : column.HeaderText;
    }
}
