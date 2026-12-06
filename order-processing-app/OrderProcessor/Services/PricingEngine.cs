using OrderProcessor.Models;

namespace OrderProcessor.Services;

public enum DiscountType
{
    None,
    Bulk,
    Loyalty,
    Vip
}

public class PricingResult
{
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal Total { get; set; }
    public DiscountType AppliedDiscount { get; set; }
    public decimal DiscountRate { get; set; }
}

public class PricingEngine
{
    private const decimal BulkThreshold = 100m;
    private const decimal BulkDiscountRate = 0.10m;
    private const int LoyaltyOrderThreshold = 3;
    private const decimal LoyaltyDiscountRate = 0.05m;
    private const decimal VipDiscountRate = 0.15m;

    public PricingResult Calculate(Order order)
    {
        var subtotal = order.Subtotal;
        var (discountType, rate) = DetermineDiscount(order, subtotal);
        var discountAmount = Math.Round(subtotal * rate, 2);

        return new PricingResult
        {
            Subtotal = subtotal,
            DiscountAmount = discountAmount,
            Total = subtotal - discountAmount,
            AppliedDiscount = discountType,
            DiscountRate = rate
        };
    }

    private static (DiscountType, decimal) DetermineDiscount(Order order, decimal subtotal)
    {
        if (order.Customer?.IsVip == true)
            return (DiscountType.Vip, VipDiscountRate);

        if (order.Customer?.TotalPreviousOrders >= LoyaltyOrderThreshold)
            return (DiscountType.Loyalty, LoyaltyDiscountRate);

        if (subtotal >= BulkThreshold)
            return (DiscountType.Bulk, BulkDiscountRate);

        return (DiscountType.None, 0m);
    }
}
