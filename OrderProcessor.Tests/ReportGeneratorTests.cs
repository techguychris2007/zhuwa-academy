using OrderProcessor.Models;
using OrderProcessor.Services;
using Xunit;

namespace OrderProcessor.Tests;

public class ReportGeneratorTests
{
    private readonly ReportGenerator _generator = new(new PricingEngine());

    private static Order MakeOrder(string id, string custId, string custName, decimal unitPrice, DateTime date)
    {
        return new Order
        {
            OrderId = id,
            OrderDate = date,
            Customer = new Customer { Id = custId, Name = custName, IsVip = false, TotalPreviousOrders = 0 },
            Items = new List<OrderItem>
            {
                new() { ProductId = "P-1", ProductName = "Item", Quantity = 1, UnitPrice = unitPrice }
            }
        };
    }

    [Fact]
    public void Generate_EmptyOrders_ReturnsZeroRevenue()
    {
        var report = _generator.Generate(new List<Order>(), new List<string>());
        Assert.Equal(0, report.TotalOrdersProcessed);
        Assert.Equal(0m, report.NetRevenue);
        Assert.Empty(report.TopCustomers);
        Assert.Empty(report.SalesPerDay);
    }

    [Fact]
    public void Generate_TopCustomers_SortedByRevenue()
    {
        var date = new DateTime(2024, 1, 1);
        var orders = new List<Order>
        {
            MakeOrder("O-1", "C-1", "Alpha", 200m, date),
            MakeOrder("O-2", "C-2", "Beta",  50m, date),
            MakeOrder("O-3", "C-1", "Alpha", 100m, date)
        };

        var report = _generator.Generate(orders, new List<string>());

        Assert.Equal(2, report.TopCustomers.Count);
        Assert.Equal("C-1", report.TopCustomers[0].CustomerId);
        Assert.Equal(2, report.TopCustomers[0].OrderCount);
    }

    [Fact]
    public void Generate_SalesPerDay_GroupedCorrectly()
    {
        var day1 = new DateTime(2024, 1, 1);
        var day2 = new DateTime(2024, 1, 2);
        var orders = new List<Order>
        {
            MakeOrder("O-1", "C-1", "Alpha", 50m, day1),
            MakeOrder("O-2", "C-2", "Beta",  60m, day1),
            MakeOrder("O-3", "C-1", "Alpha", 70m, day2)
        };

        var report = _generator.Generate(orders, new List<string>());

        Assert.Equal(2, report.SalesPerDay.Count);
        Assert.Equal(day1, report.SalesPerDay[0].Date);
        Assert.Equal(2, report.SalesPerDay[0].OrderCount);
        Assert.Equal(day2, report.SalesPerDay[1].Date);
        Assert.Equal(1, report.SalesPerDay[1].OrderCount);
    }

    [Fact]
    public void Generate_ErrorsCarriedToReport()
    {
        var errors = new List<string> { "Bad order 1", "Bad order 2" };
        var report = _generator.Generate(new List<Order>(), errors);
        Assert.Equal(2, report.SkippedOrders);
        Assert.Equal(2, report.ProcessingErrors.Count);
    }
}
