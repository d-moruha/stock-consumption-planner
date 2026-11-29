using System.Globalization;

namespace StockReportGenerator;

public static class WbsElementGenerator
{
    public const string PlaceholderNoYear = "00";

    public const string MainFactory = "UA10";

    public static readonly IReadOnlyList<string> PlaceholderTypeCodes = ["INV", "REP", "SRV"];

    public static readonly IReadOnlyList<string> OtherFactories = ["UA20", "UA3K", "PL01"];

    public static readonly IReadOnlyList<string> MainFactoryDepartments =
        ["D0100", "D0200", "D03K1", "EN001"];

    public static readonly IReadOnlyList<string> OtherFactoryObjects =
        ["10A01", "10A02", "20B05", "K0007", "PUMP1"];

    public static string Next(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);

        string type = Pick(random, PlaceholderTypeCodes);
        int kind = random.Next(5);
        string factory = kind < 2 ? MainFactory : Pick(random, OtherFactories);
        string workObject = kind < 3
            ? Pick(random, MainFactoryDepartments)
            : Pick(random, OtherFactoryObjects);
        string year = random.Next(5) == 0
            ? PlaceholderNoYear
            : random.Next(20, 27).ToString("D2", CultureInfo.InvariantCulture);
        int clarification = random.Next(1, 4);
        string subClarification = random.Next(3) == 0
            ? string.Empty
            : "." + random.Next(0, 3).ToString("D2", CultureInfo.InvariantCulture);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{type}-{factory}-{year}-{workObject}.{clarification:D2}{subClarification}");
    }

    private static string Pick(Random random, IReadOnlyList<string> values)
    {
        return values[random.Next(values.Count)];
    }
}
