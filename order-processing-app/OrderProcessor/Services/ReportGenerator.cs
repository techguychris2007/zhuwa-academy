using OrderProcessor.Models;
using OrderProcessor.Reports;

namespace OrderProcessor.Services;

public class ReportGenerator
{
    private readonly PricingEngine _pricing;

    public ReportGenerator(PricingEngine pricing)
    {
        _pricing = pricing;
    }

    public OrderReport Generate(List<Order> orders, List<string> errors)
    {
        var priced = orders.Select(o => (Order: o, Pricing: _pricing.Calculate(o))).ToList();

        var topCustomers = priced
            .GroupBy(x => x.Order.Customer!.Id)
            .Select(g => new CustomerRevenueSummary
            {
                CustomerId = g.Key,
                CustomerName = g.First().Order.Customer!.Name,
                OrderCount = g.Count(),
                TotalRevenue = g.Sum(x => x.Pricing.Total)
            })
            .OrderByDescending(c => c.TotalRevenue)
            .Take(5)
            .ToList();

        var salesPerDay = priced
            .GroupBy(x => x.Order.OrderDate.Date)
            .Select(g => new DailySalesSummary
            {
                Date = g.Key,
                OrderCount = g.Count(),
                TotalRevenue = g.Sum(x => x.Pricing.Total)
            })
            .OrderBy(d => d.Date)
            .ToList();

        return new OrderReport
        {
            GeneratedAt = DateTime.UtcNow,
            TotalOrdersProcessed = orders.Count,
            SkippedOrders = errors.Count,
            GrossRevenue = priced.Sum(x => x.Pricing.Subtotal),
            TotalDiscounts = priced.Sum(x => x.Pricing.DiscountAmount),
            NetRevenue = priced.Sum(x => x.Pricing.Total),
            TopCustomers = topCustomers,
            SalesPerDay = salesPerDay,
            ProcessingErrors = errors
        };
    }
}
