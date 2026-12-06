using OrderProcessor.Services;
using System.IO;
using Xunit;

namespace OrderProcessor.Tests;

public class OrderReaderTests
{
    private readonly OrderReader _reader = new();

    [Fact]
    public void ReadFromFile_MissingFile_ReturnsError()
    {
        var result = _reader.ReadFromFile("nonexistent.json");
        Assert.Empty(result.ValidOrders);
        Assert.Single(result.Errors);
        Assert.Contains("File not found", result.Errors[0]);
    }

    [Fact]
    public void ReadFromFile_ValidJson_ParsesOrders()
    {
        var json = """
        [
          {
            "orderId": "X-001",
            "orderDate": "2024-01-01T10:00:00",
            "status": "Completed",
            "customer": { "id": "C-1", "name": "Test", "email": "t@t.com", "isVip": false, "totalPreviousOrders": 0 },
            "items": [{ "productId": "P-1", "productName": "Widget", "quantity": 2, "unitPrice": 10.00 }]
          }
        ]
        """;
        var file = Path.GetTempFileName();
        File.WriteAllText(file, json);
        try
        {
            var result = _reader.ReadFromFile(file);
            Assert.Single(result.ValidOrders);
            Assert.Empty(result.Errors);
            Assert.Equal("X-001", result.ValidOrders[0].OrderId);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void ReadFromFile_MissingOrderId_ReturnsError()
    {
        var json = """
        [
          {
            "orderId": "",
            "orderDate": "2024-01-01T10:00:00",
            "status": "Completed",
            "customer": { "id": "C-1", "name": "Test", "email": "t@t.com", "isVip": false, "totalPreviousOrders": 0 },
            "items": [{ "productId": "P-1", "productName": "Widget", "quantity": 2, "unitPrice": 10.00 }]
          }
        ]
        """;
        var file = Path.GetTempFileName();
        File.WriteAllText(file, json);
        try
        {
            var result = _reader.ReadFromFile(file);
            Assert.Empty(result.ValidOrders);
            Assert.Single(result.Errors);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void ReadFromFile_NullCustomer_ReturnsError()
    {
        var json = """
        [
          {
            "orderId": "X-002",
            "orderDate": "2024-01-01T10:00:00",
            "status": "Completed",
            "customer": null,
            "items": [{ "productId": "P-1", "productName": "Widget", "quantity": 1, "unitPrice": 5.00 }]
          }
        ]
        """;
        var file = Path.GetTempFileName();
        File.WriteAllText(file, json);
        try
        {
            var result = _reader.ReadFromFile(file);
            Assert.Empty(result.ValidOrders);
            Assert.Single(result.Errors);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void ReadFromFile_MixedGoodAndBadOrders_SeparatesCorrectly()
    {
        var json = """
        [
          {
            "orderId": "GOOD-1",
            "orderDate": "2024-01-01T10:00:00",
            "status": "Completed",
            "customer": { "id": "C-1", "name": "Test", "email": "t@t.com", "isVip": false, "totalPreviousOrders": 0 },
            "items": [{ "productId": "P-1", "productName": "Widget", "quantity": 1, "unitPrice": 10.00 }]
          },
          {
            "orderId": "",
            "orderDate": "2024-01-02T10:00:00",
            "status": "Completed",
            "customer": { "id": "C-2", "name": "Bad", "email": "b@b.com", "isVip": false, "totalPreviousOrders": 0 },
            "items": [{ "productId": "P-2", "productName": "Thing", "quantity": 1, "unitPrice": 5.00 }]
          }
        ]
        """;
        var file = Path.GetTempFileName();
        File.WriteAllText(file, json);
        try
        {
            var result = _reader.ReadFromFile(file);
            Assert.Single(result.ValidOrders);
            Assert.Single(result.Errors);
        }
        finally { File.Delete(file); }
    }
}
