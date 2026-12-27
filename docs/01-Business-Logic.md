# Activity 1: Business Logic and Data Modeling

This stage introduces the LogiTrack domain models and the business rules that keep inventory stock separate from ordered quantities. HTTP endpoints are deferred to later stages. Activity 2 stores the same models in SQLite; the model rules below still apply.

## Models

### InventoryItem

`InventoryItem` is the unique stock record for a warehouse item.

| Property | Type | Meaning |
| --- | --- | --- |
| `ItemId` | `int` | Positive identifier for the inventory record |
| `Name` | `string` | Required item name |
| `Quantity` | `int` | Available stock. Zero is allowed. Negative values are rejected. |
| `Location` | `string` | Required warehouse or bin location |

`DisplayInfo()` returns a single-line description of the stock record:

```text
Item: Pallet Jack | Quantity: 12 | Location: Warehouse A
```

`Quantity` on this model is never treated as an ordered amount.

### Order

`Order` stores the customer request.

| Property | Type | Meaning |
| --- | --- | --- |
| `OrderId` | `int` | Positive identifier for the order |
| `CustomerName` | `string` | Required customer name |
| `DatePlaced` | `DateTime` | Required placement date |
| `OrderItems` | collection of `OrderItem` | Lines that belong to this order |
| `Items` | collection of `InventoryItem` | Inventory records referenced by those lines |

`GetOrderSummary()` returns:

```text
Order #1001 for Samir | Items: 2 | Placed: 4/5/2025
```

The date uses the invariant `M/d/yyyy` format so the summary stays stable across machine locales. `Items` in the summary is the number of order lines, not the sum of ordered quantities.

### OrderItem

`OrderItem` is the explicit relationship between one order and one inventory item.

| Property | Type | Meaning |
| --- | --- | --- |
| `OrderId` | `int` | Order that owns the line |
| `ItemId` | `int` | Referenced inventory record |
| `Quantity` | `int` | Amount ordered on this line |
| `Order` | `Order` | Navigation to the order |
| `InventoryItem` | `InventoryItem` | Navigation to the shared stock record |

Ordered quantity lives on `OrderItem`. Available stock lives on `InventoryItem`. Those two numbers are independent.

## Relationships

```text
InventoryItem 1 ──── * OrderItem * ──── 1 Order
     stock                 ordered qty
```

An inventory item is stored once. Many orders can point at that same `InventoryItem` instance through their own `OrderItem` rows. Adding a pallet jack to Samir's order and Alex's order does not copy the inventory record.

```text
Inventory catalog
  Item 1: Pallet Jack, stock 12, Warehouse A

Order 1001 (Samir)
  OrderItem: Item 1, ordered 2  ──► same InventoryItem instance

Order 1002 (Alex)
  OrderItem: Item 1, ordered 3  ──► same InventoryItem instance
```

## Business rules

### InventoryItem

- `ItemId` must be greater than 0.
- `Name` and `Location` are required and are trimmed.
- `Quantity` cannot be negative.

### Order

- `OrderId` must be greater than 0.
- `CustomerName` is required and is trimmed.
- `DatePlaced` cannot be the default `DateTime` value.
- `AddItem(InventoryItem item)` rejects a null item.
- `AddItem` with no quantity orders 1 unit.
- `AddItem(InventoryItem item, int quantity)` requires a positive ordered quantity.
- Adding an item already on the order increases that line's ordered quantity.
- The combined ordered quantity cannot exceed the item's current stock.
- Adding an item to an order does not change available stock. Stock updates belong to a later fulfillment stage.
- `RemoveItem(int itemId)` requires a positive identifier and removes the matching order line.
- Removing an item that is not on the order is rejected.

### OrderItem

- The order and inventory item references are required.
- Ordered quantity must be greater than 0.

### Services

`InventoryService` stores each `InventoryItem` once, keyed by `ItemId`, and rejects duplicate identifiers.

`OrderService` creates orders and looks up catalog items before calling the order model. Because both orders receive the catalog instance, two orders share one inventory record.

Later stages persist those services through Entity Framework Core and expose them through REST controllers. Orders record requested inventory and do not reserve or deduct available stock.

## Validation and null checks

Model constructors and property setters reject invalid identifiers, blank names, blank locations, negative stock, missing dates, and non-positive ordered quantities. `AddItem`, `RemoveItem`, and the services reject null arguments with `ArgumentNullException`. Missing catalog or order records raise `InvalidOperationException`.

## Tests

NUnit tests in `LogiTrack.Tests` cover:

- `DisplayInfo()` and `GetOrderSummary()` sample output
- constructor and property validation
- `AddItem` and `RemoveItem`
- shared inventory references across orders
- ordered quantity remaining separate from stock
- service catalog behavior

Run them with:

```powershell
dotnet test LogiTrack.sln
```
