namespace OrderProcessor.Reports;

public class CustomerRevenueSummary
{
    public string CustomerId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public int OrderCount { get; set; }
    public decimal TotalRevenue { get; set; }
}

public class DailySalesSummary
{
    public DateTime Date { get; set; }
    public int OrderCount { get; set; }
    public decimal TotalRevenue { get; set; }
}

public class OrderReport
{
    public DateTime GeneratedAt { get; set; }
    public int TotalOrdersProcessed { get; set; }
    public int SkippedOrders { get; set; }
    public decimal GrossRevenue { get; set; }
    public decimal TotalDiscounts { get; set; }
    public decimal NetRevenue { get; set; }
    public List<CustomerRevenueSummary> TopCustomers { get; set; } = new();
    public List<DailySalesSummary> SalesPerDay { get; set; } = new();
    public List<string> ProcessingErrors { get; set; } = new();
}
