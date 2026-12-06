using OrderProcessor.Reports;
using System.Text;

namespace OrderProcessor.Services;

public class ReportWriter
{
    public void WriteToFile(OrderReport report, string outputPath)
    {
        var sb = new StringBuilder();

        sb.AppendLine("====================================================");
        sb.AppendLine("         ORDER PROCESSING REPORT");
        sb.AppendLine("====================================================");
        sb.AppendLine($"Generated At : {report.GeneratedAt:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine();

        sb.AppendLine("── SUMMARY ─────────────────────────────────────────");
        sb.AppendLine($"Orders Processed : {report.TotalOrdersProcessed}");
        sb.AppendLine($"Orders Skipped   : {report.SkippedOrders}");
        sb.AppendLine($"Gross Revenue    : {report.GrossRevenue,10:C}");
        sb.AppendLine($"Total Discounts  : {report.TotalDiscounts,10:C}");
        sb.AppendLine($"Net Revenue      : {report.NetRevenue,10:C}");
        sb.AppendLine();

        sb.AppendLine("── TOP 5 CUSTOMERS BY REVENUE ───────────────────────");
        sb.AppendLine($"{"#",-3} {"Customer",-25} {"Orders",7} {"Revenue",12}");
        sb.AppendLine(new string('-', 50));
        int rank = 1;
        foreach (var c in report.TopCustomers)
        {
            sb.AppendLine($"{rank++,-3} {c.CustomerName,-25} {c.OrderCount,7} {c.TotalRevenue,12:C}");
        }
        sb.AppendLine();

        sb.AppendLine("── SALES PER DAY ────────────────────────────────────");
        sb.AppendLine($"{"Date",-12} {"Orders",7} {"Revenue",12}");
        sb.AppendLine(new string('-', 35));
        foreach (var d in report.SalesPerDay)
        {
            sb.AppendLine($"{d.Date.ToString("yyyy-MM-dd"),-12} {d.OrderCount,7} {d.TotalRevenue,12:C}");
        }
        sb.AppendLine();

        if (report.ProcessingErrors.Any())
        {
            sb.AppendLine("── PROCESSING ERRORS ────────────────────────────────");
            foreach (var err in report.ProcessingErrors)
                sb.AppendLine($"  • {err}");
            sb.AppendLine();
        }

        sb.AppendLine("====================================================");

        File.WriteAllText(outputPath, sb.ToString());
    }
}
