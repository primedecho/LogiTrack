# Activity 4: Query optimization

This stage reviews inventory and order queries and applies only the changes that reduce tracking, repeated lookups, or unnecessary reloads. Endpoint JSON, status codes, authentication, authorization, and inventory caching stay the same.

`Include` was already used for order reads, so those endpoints were not N+1 queries. The measurements confirmed that `GET /api/orders` and `GET /api/orders/{id}` already executed one database command before this stage. Include was kept for internal write and test paths that still need tracked order graphs. HTTP reads now project DTOs instead.

## Review findings

| Area | Finding |
| --- | --- |
| Order reads | `Include` / `ThenInclude` already loaded order items and inventory in one joined query. The queries were tracked even though the API only returned DTOs. |
| Order create | Each requested inventory item was loaded with a separate `FindAsync` call. After `SaveChangesAsync`, the service reloaded the order graph. |
| Order delete | Delete loaded the order, its items, and the related inventory rows even though only the order row and ownership were required. |
| Inventory list | The list query already used `AsNoTracking`, then mapped entities to DTOs in memory. |
| Inventory writes | Create, update, and delete still need tracked entities. Those paths were left tracked. |
| Indexes | Primary keys already cover `ItemId` and `OrderId`. `Orders.UserId` and `OrderItems.ItemId` were already indexed. No extra index was added. |
| Async | Inventory and order persistence already used asynchronous EF Core methods. |
| Repeated calculation | Order summaries and inventory display text are derived values. They are still produced once per response. |

## Changes applied

- Read-only order list and detail queries now use `AsNoTracking` and project `OrderResponse` / `OrderItemResponse` values.
- Inventory cache misses now project `InventoryItemResponse` values in the query, including `DisplayInfo`.
- Order create loads every requested inventory item in one `WHERE ItemId IN (...)` query.
- Order create maps the in-memory order to the response instead of reloading it from SQLite.
- Order delete loads only the tracked `Order` row, checks ownership, and deletes that row. SQLite cascade removes the order lines.
- Write paths that mutate inventory or order items still load tracked entities.

## Why these choices

Projection was used for HTTP reads because the endpoints return DTOs and do not need tracked entities. That is a better fit here than adding more `Include` calls.

`Include` remains appropriate for `GetByIdAsync`, `AddItemAsync`, and `RemoveItemAsync`, which still work with order graphs.

No new index was added. The frequent filters already have primary-key or foreign-key indexes, and an unused index would add write cost without helping the measured reads.

## Trade-offs

- Projection queries are more specific to the current response shape. A later response change may require the projection to change as well.
- Delete now relies on the existing cascade from `Orders` to `OrderItems`. That matches the current schema.
- Batch inventory loading improves creates with several lines. A one-line order still needs the inventory lookup.
- Skipping the post-create reload assumes the in-memory order already has the inventory values needed by the response. That is true because create does not change stock.
- Query counts for `GET` endpoints stayed at one command. The measured improvement on those routes comes from less tracking and a smaller materialization path, not from fewer round trips.

## Security and output

Guests still receive `401`. Ordinary users still receive `403` for another user's order or an unowned seeded order. Managers still see every order. Inventory list responses still include the same `displayInfo` text. Order summaries still use the existing format.

## Tests

```powershell
dotnet test LogiTrack.sln
```

Result: **Passed. Failed: 0, Passed: 84, Skipped: 0, Total: 84.**

## Measurements

Verified query counts and timings are in [benchmarks/02-Query-Performance.md](../benchmarks/02-Query-Performance.md).
