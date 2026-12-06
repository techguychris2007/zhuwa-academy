using System.Text.Json;
using System.Text.Json.Serialization;
using OrderProcessor.Models;

namespace OrderProcessor.Services;

public class OrderReadResult
{
    public List<Order> ValidOrders { get; set; } = new();
    public List<string> Errors { get; set; } = new();
}

public class OrderReader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public OrderReadResult ReadFromFile(string filePath)
    {
        var result = new OrderReadResult();

        if (!File.Exists(filePath))
        {
            result.Errors.Add($"File not found: {filePath}");
            return result;
        }

        string json;
        try
        {
            json = File.ReadAllText(filePath);
        }
        catch (Exception ex)
        {
            result.Errors.Add($"Failed to read file: {ex.Message}");
            return result;
        }

        List<JsonElement>? rawOrders;
        try
        {
            rawOrders = JsonSerializer.Deserialize<List<JsonElement>>(json, Options);
        }
        catch (JsonException ex)
        {
            result.Errors.Add($"Invalid JSON format: {ex.Message}");
            return result;
        }

        if (rawOrders is null)
        {
            result.Errors.Add("JSON file is empty or null.");
            return result;
        }

        foreach (var element in rawOrders)
        {
            try
            {
                var order = JsonSerializer.Deserialize<Order>(element.GetRawText(), Options);
                var validationError = Validate(order);
                if (validationError is not null)
                {
                    result.Errors.Add(validationError);
                }
                else
                {
                    result.ValidOrders.Add(order!);
                }
            }
            catch (Exception ex)
            {
                result.Errors.Add($"Skipped malformed order entry: {ex.Message}");
            }
        }

        return result;
    }

    private static string? Validate(Order? order)
    {
        if (order is null)
            return "Order is null.";
        if (string.IsNullOrWhiteSpace(order.OrderId))
            return "Order missing OrderId.";
        if (order.Customer is null)
            return $"Order {order.OrderId} has no customer.";
        if (string.IsNullOrWhiteSpace(order.Customer.Id))
            return $"Order {order.OrderId} has customer with no Id.";
        if (order.Items is null || order.Items.Count == 0)
            return $"Order {order.OrderId} has no items.";
        foreach (var item in order.Items)
        {
            if (item.Quantity <= 0)
                return $"Order {order.OrderId}, item '{item.ProductId}' has invalid quantity {item.Quantity}.";
            if (item.UnitPrice < 0)
                return $"Order {order.OrderId}, item '{item.ProductId}' has negative unit price.";
        }
        return null;
    }
}
