namespace StockReportGenerator;

internal static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            ParsedGeneratorArguments parsed = GeneratorArguments.Parse(args);
            if (parsed.FormatSpecified && parsed.Format != GeneratorFormat.Mb51)
            {
                throw new ArgumentException("--format must be 'mb51'.");
            }

            Mb51GeneratorOptions options = Mb51GeneratorOptions.Create(
                parsed.RowCount,
                parsed.Seed,
                parsed.HeaderLanguage,
                parsed.SheetName,
                parsed.DateStyle,
                parsed.IncludeErrorRows);
            Mb51WorkbookGenerator.WriteFile(parsed.OutputPath, options);
            Console.WriteLine($"Wrote {options.RowCount} MB51 rows to {parsed.OutputPath}.");
            return 0;
        }
        catch (ArgumentException exception)
        {
            Console.Error.WriteLine(exception.Message);
            Console.Error.WriteLine(
                "Usage: Mb51WorkbookGenerator --rows <count> --output <file.xlsx> "
                + "[--seed <int>] [--headers en|uk] [--sheet <name>]");
            Console.Error.WriteLine(
                "[--format mb51] [--dates text|serial] [--with-errors]");
            Console.Error.WriteLine(
                "--headers defaults to uk. Pass --headers en for English column names.");
            Console.Error.WriteLine(
                "--with-errors adds a duplicate key, an invalid quantity and a missing material.");
            return 1;
        }
        catch (IOException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }
}
