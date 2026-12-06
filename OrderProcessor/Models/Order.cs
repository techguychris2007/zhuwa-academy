namespace OrderProcessor.Models;

public class Order
{
    public string OrderId { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }
    public Customer? Customer { get; set; }
    public List<OrderItem> Items { get; set; } = new();
    public string Status { get; set; } = string.Empty;

    public decimal Subtotal => Items.Sum(i => i.LineTotal);
}
