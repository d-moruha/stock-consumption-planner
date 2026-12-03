namespace StockReportGenerator;

public static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            ParsedStockReportGeneratorArguments invocation =
                StockReportGeneratorArguments.Parse(args);
            if (invocation.Mb51Options is Mb51GeneratorOptions mb51Options)
            {
                Mb51WorkbookGenerator.WriteFile(invocation.OutputPath, mb51Options);
                Console.WriteLine(
                    $"Wrote {mb51Options.RowCount} MB51 rows to {invocation.OutputPath}.");
                return 0;
            }

            StockReportWorkbookGenerator.WriteFile(invocation.OutputPath, invocation.Options);
            Console.WriteLine(
                $"Wrote {invocation.Options.RowCount} stock rows to {invocation.OutputPath}.");
            return 0;
        }
        catch (ArgumentException exception)
        {
            Console.Error.WriteLine(exception.Message);
            Console.Error.WriteLine(
                "Usage: StockReportGenerator --rows <count> --output <file.xlsx> "
                + "[--seed <int>] [--headers en|uk] [--sheet <name>]");
            Console.Error.WriteLine(
                "--headers defaults to uk. Pass --headers en for English column names.");
            Console.Error.WriteLine(
                "MB51 sample: --format mb51 [--dates text|serial] [--with-errors] "
                + "(adds a duplicate key, an invalid quantity and a missing material).");
            return 1;
        }
        catch (IOException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }
}
