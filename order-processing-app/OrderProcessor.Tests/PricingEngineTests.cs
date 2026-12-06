using OrderProcessor.Models;
using OrderProcessor.Services;
using Xunit;

namespace OrderProcessor.Tests;

public class PricingEngineTests
{
    private readonly PricingEngine _engine = new();

    private static Order MakeOrder(decimal unitPrice, int qty = 1, bool isVip = false, int prevOrders = 0)
    {
        return new Order
        {
            OrderId = "TEST",
            OrderDate = DateTime.UtcNow,
            Customer = new Customer { Id = "C-1", Name = "Tester", IsVip = isVip, TotalPreviousOrders = prevOrders },
            Items = new List<OrderItem>
            {
                new() { ProductId = "P-1", ProductName = "Item", Quantity = qty, UnitPrice = unitPrice }
            }
        };
    }

    [Fact]
    public void Calculate_SmallOrderNewCustomer_NoDiscount()
    {
        var order = MakeOrder(50m);
        var result = _engine.Calculate(order);
        Assert.Equal(DiscountType.None, result.AppliedDiscount);
        Assert.Equal(0m, result.DiscountAmount);
        Assert.Equal(50m, result.Total);
    }

    [Fact]
    public void Calculate_OrderOver100_AppliesBulkDiscount()
    {
        var order = MakeOrder(60m, 2); // subtotal = 120
        var result = _engine.Calculate(order);
        Assert.Equal(DiscountType.Bulk, result.AppliedDiscount);
        Assert.Equal(12m, result.DiscountAmount);
        Assert.Equal(108m, result.Total);
    }

    [Fact]
    public void Calculate_LoyaltyCustomer_AppliesLoyaltyDiscount()
    {
        var order = MakeOrder(50m, prevOrders: 4); // subtotal < 100, but loyalty applies
        var result = _engine.Calculate(order);
        Assert.Equal(DiscountType.Loyalty, result.AppliedDiscount);
        Assert.Equal(2.50m, result.DiscountAmount);
        Assert.Equal(47.50m, result.Total);
    }

    [Fact]
    public void Calculate_VipCustomer_AppliesVipDiscount()
    {
        var order = MakeOrder(80m, isVip: true, prevOrders: 10);
        var result = _engine.Calculate(order);
        Assert.Equal(DiscountType.Vip, result.AppliedDiscount);
        Assert.Equal(12m, result.DiscountAmount);
        Assert.Equal(68m, result.Total);
    }

    [Fact]
    public void Calculate_VipTakesPriorityOverLoyaltyAndBulk()
    {
        var order = MakeOrder(200m, isVip: true, prevOrders: 5);
        var result = _engine.Calculate(order);
        Assert.Equal(DiscountType.Vip, result.AppliedDiscount);
    }

    [Fact]
    public void Calculate_LoyaltyTakesPriorityOverBulk()
    {
        var order = MakeOrder(60m, qty: 2, prevOrders: 4); // subtotal=120, loyalty customer
        var result = _engine.Calculate(order);
        Assert.Equal(DiscountType.Loyalty, result.AppliedDiscount);
    }
}
