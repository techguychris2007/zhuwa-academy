# Order Processing Application

A C# (.NET 8) console application that reads orders from a JSON file, applies pricing rules, generates LINQ-based reports, and saves them to a text file.

## Features

- **JSON ingestion** — reads an array of orders from any JSON file
- **Data validation** — skips and reports malformed entries (missing ID, null customer, bad quantities/prices)
- **Pricing rules** — applied in priority order:

  | Rule | Condition | Discount |
  |------|-----------|----------|
  | VIP | `customer.isVip = true` | 15 % |
  | Loyalty | `totalPreviousOrders ≥ 3` | 5 % |
  | Bulk | `order subtotal ≥ $100` | 10 % |
  | None | everything else | 0 % |

- **LINQ reports** — top 5 customers by revenue, sales per day
- **Report file** — plain-text summary saved to disk

## Setup

```bash
cd order-processing-app
dotnet restore
```

## Running

```bash
# Uses data/orders.json and writes report.txt by default
dotnet run --project OrderProcessor

# Custom paths
dotnet run --project OrderProcessor -- path/to/orders.json output/report.txt
```

## Tests

```bash
dotnet test OrderProcessor.Tests
```

16 xUnit tests covering:
- `OrderReader` — missing file, valid JSON, missing OrderId, null customer, mixed good/bad
- `PricingEngine` — no discount, bulk, loyalty, VIP, priority ordering
- `ReportGenerator` — empty input, top-customer ranking, daily grouping, error propagation

## Project Structure

```
order-processing-app/
├── OrderProcessingApp.sln
├── OrderProcessor/
│   ├── Models/          Order, OrderItem, Customer
│   ├── Services/        OrderReader, PricingEngine, ReportGenerator, ReportWriter
│   ├── Reports/         OrderReport (data classes)
│   └── Program.cs
├── OrderProcessor.Tests/
│   ├── OrderReaderTests.cs
│   ├── PricingEngineTests.cs
│   └── ReportGeneratorTests.cs
├── data/
│   └── orders.json      Sample input (10 entries, 2 intentionally bad)
└── report.txt           Generated sample report
```

## Sample Output

```
====================================================
         ORDER PROCESSING REPORT
====================================================
Generated At : 2024-11-06 09:00:00 UTC

── SUMMARY ─────────────────────────────────────────
Orders Processed : 8
Orders Skipped   : 2
Gross Revenue    :    $813.96
Total Discounts  :     $68.25
Net Revenue      :    $745.71

── TOP 5 CUSTOMERS BY REVENUE ───────────────────────
#   Customer                   Orders      Revenue
1   Alice Johnson                   3      $327.22
2   Bob Smith                       2      $199.50
3   Carol White                     2      $148.00
4   David Lee                       1       $70.99

── SALES PER DAY ────────────────────────────────────
Date           Orders      Revenue
2024-11-01          2      $221.69
2024-11-02          2      $118.75
2024-11-03          2      $150.79
2024-11-04          1       $93.00
2024-11-05          1      $161.48

── PROCESSING ERRORS ────────────────────────────────
  • Order missing OrderId.
  • Order ORD-008 has no customer.
====================================================
```

## Assumptions & Known Limitations

- `orderDate` must be a valid ISO-8601 string; unparseable dates cause the entry to be skipped.
- All prices are assumed USD. No multi-currency conversion.
- Only one discount rule applies per order (VIP > Loyalty > Bulk); discounts do not stack.
- Top customers capped at 5; ties broken by LINQ's default stable sort.
- Report output is plain text only — no CSV or JSON export.

## Architecture

```
Program.cs
   │
   ├── OrderReader        reads JSON, validates each entry → ValidOrders + Errors
   ├── PricingEngine      pure function: Order → PricingResult
   ├── ReportGenerator    LINQ aggregation → OrderReport DTO
   └── ReportWriter       serialises OrderReport → plain-text file
```

Data flows in one direction (read → price → aggregate → write) with no shared mutable state.
