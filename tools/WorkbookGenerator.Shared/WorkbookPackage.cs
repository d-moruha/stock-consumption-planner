using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using StockConsumptionPlanner.App.Features.Shared.ExcelImport;

namespace StockReportGenerator;

internal static class WorkbookPackage
{
    internal static void AppendTextCell(Row row, int columnIndex, int rowNumber, string text)
    {
        row.Append(new Cell
        {
            CellReference = CellReference(columnIndex, rowNumber),
            DataType = CellValues.InlineString,
            InlineString = new InlineString(new Text(text))
        });
    }

    internal static void AppendNumberCell(
        Row row,
        int columnIndex,
        int rowNumber,
        string invariantNumber)
    {
        row.Append(new Cell
        {
            CellReference = CellReference(columnIndex, rowNumber),
            DataType = CellValues.Number,
            CellValue = new CellValue(invariantNumber)
        });
    }

    internal static byte[] NormalizePackage(byte[] packageBytes)
    {
        Dictionary<string, byte[]> entries = ReadPackageEntries(packageBytes);
        RenameCorePropertiesPart(entries);

        Dictionary<string, string> relationshipIds = new(StringComparer.Ordinal);
        int nextRelationshipId = 1;
        foreach (string name in entries.Keys.OrderBy(name => name, StringComparer.Ordinal))
        {
            string xml = DecodeXml(entries[name]);
            xml = CorePropertiesPart.Replace(xml, FixedCorePropertiesPart);
            if (name.Contains("core-properties", StringComparison.Ordinal))
            {
                xml = DocumentTimestamp.Replace(xml, "2020-01-01T00:00:00Z");
            }

            xml = RelationshipId.Replace(xml, match =>
            {
                string oldId = match.Groups["id"].Value;
                if (!relationshipIds.TryGetValue(oldId, out string? stableId))
                {
                    stableId = "rId" + nextRelationshipId.ToString(CultureInfo.InvariantCulture);
                    nextRelationshipId++;
                    relationshipIds[oldId] = stableId;
                }

                return string.Concat(
                    match.Groups["prefix"].Value,
                    stableId,
                    match.Groups["suffix"].Value);
            });

            entries[name] = Encoding.UTF8.GetBytes(xml);
        }

        using MemoryStream output = new();
        using (ZipArchive destination = new(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (string name in entries.Keys.OrderBy(item => item, StringComparer.Ordinal))
            {
                ZipArchiveEntry created = destination.CreateEntry(name, CompressionLevel.Optimal);
                created.LastWriteTime = PackageTimestamp;
                using Stream written = created.Open();
                written.Write(entries[name]);
            }
        }

        return output.ToArray();
    }

    private static string CellReference(int columnIndex, int rowNumber)
    {
        return $"{ExcelWorksheetHelper.GetColumnLetterFromNumber(columnIndex)}{rowNumber}";
    }

    private static Dictionary<string, byte[]> ReadPackageEntries(byte[] packageBytes)
    {
        Dictionary<string, byte[]> entries = new(StringComparer.Ordinal);
        using MemoryStream sourceStream = new(packageBytes);
        using ZipArchive source = new(sourceStream, ZipArchiveMode.Read);
        foreach (ZipArchiveEntry entry in source.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            using Stream input = entry.Open();
            using MemoryStream copy = new();
            input.CopyTo(copy);
            entries[entry.FullName] = copy.ToArray();
        }

        return entries;
    }

    private static void RenameCorePropertiesPart(Dictionary<string, byte[]> entries)
    {
        string? coreKey = entries.Keys.FirstOrDefault(CorePropertiesPart.IsMatch);
        if (coreKey is null
            || string.Equals(coreKey, FixedCorePropertiesPart, StringComparison.Ordinal))
        {
            return;
        }

        entries[FixedCorePropertiesPart] = entries[coreKey];
        entries.Remove(coreKey);
    }

    private static string DecodeXml(byte[] bytes)
    {
        string xml = Encoding.UTF8.GetString(bytes);
        if (xml.Length > 0 && xml[0] == '\uFEFF')
        {
            return xml[1..];
        }

        return xml;
    }

    private static readonly DateTimeOffset PackageTimestamp =
        new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Regex DocumentTimestamp = new(
        @"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+\-]\d{2}:\d{2})",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex CorePropertiesPart = new(
        @"package/services/metadata/core-properties/[0-9A-Fa-f]+\.psmdcp",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex RelationshipId = new(
        @"(?<prefix>(?:r:)?[Ii]d="")(?<id>R[0-9A-Fa-f]{8,})(?<suffix>"")",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private const string FixedCorePropertiesPart =
        "package/services/metadata/core-properties/core.psmdcp";
}
