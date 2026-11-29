using System.Globalization;
using System.Text;

namespace StockReportGenerator;

public static class WbsElementGenerator
{
    public const string PlaceholderNoYear = "00";

    public const int MaxDetailBlocks = 10;

    public const string MainFactory = "UA10";

    public const string ServiceTypeCode = "PMO";

    public static readonly IReadOnlyList<string> MainFactoryTypeCodes = ["ITI", "PRI", "PSO"];

    public static readonly IReadOnlyList<string> PlaceholderOtherFactoryTypeCodes = ["OFA", "OFB"];

    public static readonly IReadOnlyList<string> OtherFactories = ["UA20", "UA3K", "PL01"];

    public static readonly IReadOnlyList<string> MainFactoryDepartments =
        ["D0100", "D0200", "D03K1", "EN001"];

    public static readonly IReadOnlyList<string> OtherFactoryObjects =
        ["10A01", "10A02", "20B05", "K0007", "PUMP1"];

    public static string Next(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);

        (string type, string factory, string workObject) = random.Next(10) switch
        {
            < 4 => (
                Pick(random, MainFactoryTypeCodes),
                MainFactory,
                Pick(random, MainFactoryDepartments)),
            < 6 => (
                ServiceTypeCode,
                Pick(random, OtherFactories),
                Pick(random, MainFactoryDepartments)),
            _ => (
                Pick(random, PlaceholderOtherFactoryTypeCodes),
                Pick(random, OtherFactories),
                Pick(random, OtherFactoryObjects))
        };
        string year = random.Next(5) == 0
            ? PlaceholderNoYear
            : random.Next(20, 27).ToString("D2", CultureInfo.InvariantCulture);
        int blockCount = random.Next(10) switch
        {
            < 3 => 1,
            < 8 => 2,
            _ => random.Next(3, MaxDetailBlocks + 1)
        };
        StringBuilder detailBlocks = new();
        detailBlocks.Append(CultureInfo.InvariantCulture, $".{random.Next(1, 4):D2}");
        for (int block = 1; block < blockCount; block++)
        {
            detailBlocks.Append(CultureInfo.InvariantCulture, $".{random.Next(0, 3):D2}");
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{type}-{factory}-{year}-{workObject}{detailBlocks}");
    }

    private static string Pick(Random random, IReadOnlyList<string> values)
    {
        return values[random.Next(values.Count)];
    }
}
