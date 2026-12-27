# Final testing and capstone review

This review checks LogiTrack business logic, API behavior, authentication, authorization, caching, query efficiency, persistence, and local Swagger operation. The results below were recorded on 27 December 2026.

## Review findings

The existing tests already covered most of the required behavior. This stage added the remaining cases and fixed one genuine duplication issue:

- Inventory `DisplayInfo` text was formatted in both `InventoryItem` and the inventory list query.
- Order summary text was formatted in both `Order` and the order response mapper.

Those formatters now live on the models. Inventory list responses still return the same `displayInfo` text, and order responses still return the same summary text.

No unused package references were removed. JWT bearer authentication still needs the pinned `Microsoft.Bcl.Cryptography` package from the earlier security fix.

## Test coverage added

`LogiTrack.Tests/CapstoneReviewTests.cs` and the service tests now also verify:

- missing inventory names and duplicate inventory ids
- duplicate orders, missing order deletes, quantities above available stock, and duplicate order lines
- database persistence of created inventory and orders
- expired JWT rejection on `GET /api/auth/me`
- guest order-delete rejection and manager order delete
- inventory cache miss, cache hit, and rebuild after invalidation
- order reads returning associated inventory items
- cached inventory responses remaining unchanged after a direct database edit

Existing tests continue to cover inventory and order creation, adding and removing order lines, summary generation, invalid quantities, missing inventory items, registration, valid and invalid login, invalid JWT, roles, ownership, cache expiration, and SQLite persistence.

## Automated results

```powershell
dotnet test LogiTrack.sln
```

Result: **Passed. Failed: 0, Passed: 94, Skipped: 0, Total: 94.**

```powershell
dotnet test LogiTrack.sln -c Release
```

Result: **Passed. Failed: 0, Passed: 94, Skipped: 0, Total: 94.**

## Release build

```powershell
dotnet build LogiTrack.sln -c Release
```

Result: **Build succeeded. 0 Warning(s), 0 Error(s).**

## Swagger verification

The API was started locally in Development at `https://localhost:7198` with an isolated SQLite file. Swagger UI and the OpenAPI document both returned `200`.

Swagger UI listed:

- `POST /api/auth/register`
- `POST /api/auth/login`
- `GET /api/auth/me`
- `GET /api/inventory`
- `POST /api/inventory`
- `DELETE /api/inventory/{id}`
- `GET /api/orders`
- `POST /api/orders`
- `GET /api/orders/{id}`
- `DELETE /api/orders/{id}`

Through Swagger:

| Check | Result |
| --- | --- |
| Manager login | `200` and a bearer token |
| Authorized `GET /api/inventory` | `200` with the five seeded items, including Pallet Jack quantity `12` |
| Authorized `GET /api/orders` | `200` with order `1001` for Samir and its Pallet Jack and Forklift lines |
| Guest `GET /api/inventory` | `401` |

## Known limitations

- Swagger UI is enabled only in Development.
- `IMemoryCache` is in-process and is cleared when the API restarts.
- Inventory list responses can be up to 30 seconds old if inventory is changed outside the API.
- Orders record requested quantities and do not reserve or deduct stock.
- Seeded sample orders have no owner, so ordinary users receive `403` for those orders.
- SQLite is a local file database for this application.
- Local JWT authentication is educational and is not a production identity provider.
- `POST /api/inventory` returns `Location: /api/inventory/{id}`, and the API does not expose a separate inventory-by-id route.
- Performance figures from earlier stages describe one local sequential run, not production capacity.
