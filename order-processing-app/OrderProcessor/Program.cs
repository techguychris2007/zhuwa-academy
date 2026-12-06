using OrderProcessor.Services;

var inputFile = args.Length > 0 ? args[0] : Path.Combine("data", "orders.json");
var outputFile = args.Length > 1 ? args[1] : "report.txt";

Console.WriteLine("Order Processing Application");
Console.WriteLine("============================");
Console.WriteLine($"Input  : {inputFile}");
Console.WriteLine($"Output : {outputFile}");
Console.WriteLine();

var reader = new OrderReader();
var readResult = reader.ReadFromFile(inputFile);

Console.WriteLine($"Loaded  : {readResult.ValidOrders.Count} valid orders");
if (readResult.Errors.Any())
{
    Console.WriteLine($"Skipped : {readResult.Errors.Count} entries with errors");
    foreach (var e in readResult.Errors)
        Console.WriteLine($"  ! {e}");
}

var engine = new PricingEngine();
var generator = new ReportGenerator(engine);
var report = generator.Generate(readResult.ValidOrders, readResult.Errors);

var writer = new ReportWriter();
writer.WriteToFile(report, outputFile);

Console.WriteLine();
Console.WriteLine($"Net Revenue : {report.NetRevenue:C}");
Console.WriteLine($"Report saved to: {outputFile}");
