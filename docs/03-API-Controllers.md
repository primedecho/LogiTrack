# Activity 2: Building the LogiTrack Web API

This stage exposes inventory and order management through REST controllers. Controllers stay thin: they accept DTOs, call services, and return HTTP status codes. Services own persistence, validation beyond model binding, and business rules.

There is no authentication in this stage. `GET /api/orders` therefore returns every stored order.

## Stock behavior

Orders **record requested inventory**. They do **not** reserve or deduct available stock.

When an order is created:

1. Each requested `itemId` must already exist in inventory.
2. Each ordered quantity must be greater than 0.
3. The ordered quantity cannot exceed the item's current available stock.
4. Available stock on `InventoryItem.Quantity` stays unchanged.

Deleting an order also leaves inventory quantities unchanged. This matches the Activity 1 rule that ordered quantity lives on `OrderItem` and available stock lives on `InventoryItem`.

## Controllers and dependency injection

| Controller | Route prefix | Service |
| --- | --- | --- |
| `InventoryController` | `/api/inventory` | `InventoryService` |
| `OrderController` | `/api/orders` | `OrderService` |

Both controllers receive their services through constructor injection. Services use asynchronous EF Core methods such as `ToListAsync`, `FindAsync`, and `SaveChangesAsync`.

Requests and responses use DTOs. Entity graphs are not serialized, which avoids circular JSON from `Order` ↔ `OrderItem` ↔ `InventoryItem`. `ReferenceHandler.IgnoreCycles` is also enabled as a safeguard.

## Endpoints

| Method | Path | Success | Purpose |
| --- | --- | --- | --- |
| `GET` | `/api/inventory` | `200 OK` | Return all inventory items |
| `POST` | `/api/inventory` | `201 Created` | Create an inventory item |
| `DELETE` | `/api/inventory/{id}` | `204 No Content` | Delete an inventory item when no order references it |
| `GET` | `/api/orders` | `200 OK` | Return all accessible orders |
| `GET` | `/api/orders/{id}` | `200 OK` | Return one order with its inventory items |
| `POST` | `/api/orders` | `201 Created` | Create an order containing one or more inventory items |
| `DELETE` | `/api/orders/{id}` | `204 No Content` | Delete an order and its order lines |

### Status codes

| Code | When it is used |
| --- | --- |
| `200` | Successful reads |
| `201` | Successful creates, with a `Location` header |
| `204` | Successful deletes |
| `400` | Invalid IDs, missing required fields, negative stock, or non-positive ordered quantities |
| `404` | Missing inventory items or orders, including order lines that reference unknown items |
| `409` | Duplicate IDs, or deletion of an inventory item that existing orders still reference |

Error bodies use `ProblemDetails` or `ValidationProblemDetails`.

## Request and response examples

### Create inventory

```http
POST /api/inventory
Content-Type: application/json

{
  "itemId": 90,
  "name": "Dock Plate",
  "quantity": 3,
  "location": "Warehouse A"
}
```

`itemId` is optional. When it is omitted, the API assigns the next unused identifier.

Successful response:

```json
{
  "itemId": 90,
  "name": "Dock Plate",
  "quantity": 3,
  "location": "Warehouse A",
  "displayInfo": "Item: Dock Plate | Quantity: 3 | Location: Warehouse A"
}
```

### Create order

```http
POST /api/orders
Content-Type: application/json

{
  "orderId": 2001,
  "customerName": "Jordan Lee",
  "datePlaced": "2025-04-07T00:00:00",
  "items": [
    { "itemId": 3, "quantity": 2 },
    { "itemId": 5, "quantity": 1 }
  ]
}
```

`orderId` and `datePlaced` are optional. An order must contain at least one item. Duplicate `itemId` values in the same request are rejected.

Successful response includes the order summary and associated inventory items:

```json
{
  "orderId": 2001,
  "customerName": "Jordan Lee",
  "datePlaced": "2025-04-07T00:00:00",
  "summary": "Order #2001 for Jordan Lee | Items: 2 | Placed: 4/7/2025",
  "items": [
    {
      "itemId": 3,
      "name": "Hand Truck",
      "orderedQuantity": 2,
      "availableQuantity": 8,
      "location": "Warehouse A"
    },
    {
      "itemId": 5,
      "name": "Barcode Scanner",
      "orderedQuantity": 1,
      "availableQuantity": 6,
      "location": "Warehouse B"
    }
  ]
}
```

## Validation rules

Inventory create:

- `Name` and `Location` are required.
- `Quantity` cannot be negative.
- A supplied `ItemId` must be greater than 0 and unique.

Order create:

- `CustomerName` is required.
- At least one item is required.
- `ItemId` must be greater than 0 and must exist.
- Ordered `Quantity` must be greater than 0 and cannot exceed current stock.
- The same inventory item cannot appear twice in one request.

Inventory delete:

- The item must exist.
- Deletion is refused with `409 Conflict` when any `OrderItem` still references the item.

## Actual testing results

Testing was performed on 27 December 2026 against a local Development run at `http://localhost:5110`. The API applied migrations and loaded the seed data first.

### Automated tests

```powershell
dotnet test LogiTrack.sln
```

Result: **Passed. Failed: 0, Passed: 63, Skipped: 0, Total: 63.**

`LogiTrack.Tests/ApiControllerTests.cs` covers every controller endpoint, plus validation, missing resources, referenced-inventory deletion, and unchanged stock after order creation. Those tests use an isolated temporary SQLite database.

### Swagger UI

Swagger UI at `http://localhost:5110/swagger` listed all seven operations. Executing `GET /api/inventory` from Swagger returned `200` and the five seeded inventory items, including:

```text
Item: Pallet Jack | Quantity: 12 | Location: Warehouse A
```

### Live HTTP results

| Request | Status | Actual result |
| --- | --- | --- |
| `GET /api/inventory` | 200 | Returned 5 seeded items. Pallet Jack quantity remained 12. |
| `POST /api/inventory` with Dock Plate, quantity 3 | 201 | Created item 90 with `displayInfo` `Item: Dock Plate \| Quantity: 3 \| Location: Warehouse A`. |
| `POST /api/inventory` with quantity -1 | 400 | `Quantity cannot be negative.` |
| `DELETE /api/inventory/1` | 409 | `Inventory item 1 cannot be deleted because existing orders still reference it.` |
| `GET /api/orders` | 200 | Returned orders 1001 and 1002 with their inventory items. |
| `GET /api/orders/1001` | 200 | Summary `Order #1001 for Samir \| Items: 2 \| Placed: 4/5/2025`. Pallet Jack ordered quantity 2, available quantity 12. |
| `GET /api/orders/9999` | 404 | `Order 9999 was not found.` |
| `POST /api/orders` with Hand Truck x2 and Barcode Scanner x1 | 201 | Created order 2001. Summary `Order #2001 for Jordan Lee \| Items: 2 \| Placed: 4/7/2025`. |
| `POST /api/orders` with item 99 | 404 | `Inventory item 99 was not found.` |
| `POST /api/orders` with quantity 0 | 400 | `Ordered quantity must be greater than 0.` |
| `GET /api/inventory` after creating order 2001 | 200 | Hand Truck remained 8 and Barcode Scanner remained 6. Stock was not deducted. |
| `DELETE /api/orders/2001` | 204 | Empty body. |
| `GET /api/orders/2001` after delete | 404 | `Order 2001 was not found.` |
| `DELETE /api/inventory/90` | 204 | Unreferenced Dock Plate was deleted. |
| `DELETE /api/inventory/90` again | 404 | `Inventory item 90 was not found.` |

The live create and delete calls used temporary records and removed them afterwards, so the seeded catalog was left unchanged.

## How to run

```powershell
dotnet run --project LogiTrack.Api --launch-profile http
```

Then open [http://localhost:5110/swagger](http://localhost:5110/swagger) or send the requests in `LogiTrack.Api/LogiTrack.Api.http`.
