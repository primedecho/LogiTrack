# LogiTrack

LogiTrack is an ASP.NET Core order management API for warehouse inventory and customer orders. It stores business data in SQLite, exposes REST endpoints, authenticates callers with ASP.NET Core Identity and JWT access tokens, authorizes requests by role and order ownership, and caches the inventory list in memory for 30 seconds.

Public repository: [https://github.com/primedecho/LogiTrack](https://github.com/primedecho/LogiTrack)

## Project overview

The API lets authenticated users inspect inventory and manage orders, while managers maintain the inventory catalog and can access every order. Orders record requested inventory quantities. They do not reserve or deduct available stock.

The completed capstone includes domain models, Entity Framework Core persistence, REST controllers, registration and login, role-based authorization, inventory caching, query optimization, restart persistence verification, and a final NUnit review.

## Application features

- Create and list inventory items, and delete items that no order still references.
- Create orders with one or more inventory lines, list accessible orders, and delete accessible orders.
- Keep available stock on `InventoryItem` and ordered quantity on `OrderItem`.
- Register accounts, sign in, and inspect the current authenticated user.
- Assign the `User` role at registration and provision a local `Manager` account from secrets.
- Reject guests, invalid tokens, and expired tokens with `401`, and reject unauthorized role or ownership access with `403`.
- Cache inventory response DTOs for 30 seconds and invalidate that cache after inventory changes.
- Persist inventory, orders, relationships, accounts, roles, and order ownership across application restarts.

## Architecture

The solution has two projects: `LogiTrack.Api` and `LogiTrack.Tests`.

`LogiTrack.Api` uses controller-service-data layering:

- Controllers accept DTOs, apply authorization attributes, and return HTTP status codes.
- Services own business rules, persistence, caching, and ownership checks.
- `LogiTrackContext` maps inventory, orders, order lines, and Identity tables to SQLite.
- Request and response DTOs keep entity graphs out of JSON payloads.

On startup the API applies pending migrations, seeds sample inventory and orders when those keys are missing, and provisions the Manager account when Manager configuration is present.

## Technologies

| Area | Technology |
| --- | --- |
| Runtime | .NET 11 (`global.json` pins SDK 11.0.101) |
| API | ASP.NET Core Web API with controllers |
| Persistence | Entity Framework Core 11 with SQLite |
| Authentication | ASP.NET Core Identity and JWT bearer tokens |
| Authorization | Role-based access and order ownership checks |
| Caching | `IMemoryCache` for `GET /api/inventory` |
| Query optimization | `AsNoTracking`, DTO projection, and fewer redundant database calls |
| API documentation | `Microsoft.AspNetCore.OpenApi` and Swagger UI |
| Tests | NUnit and `Microsoft.AspNetCore.Mvc.Testing` |

## Database schema and relationships

SQLite is the durable source of truth. The default database file is `App_Data/logitrack.db`.

| Table | Purpose |
| --- | --- |
| `InventoryItems` | Unique stock records |
| `Orders` | Customer orders and optional owner `UserId` |
| `OrderItems` | Order lines with ordered quantity |
| `AspNetUsers` | Identity accounts and password hashes |
| `AspNetRoles` / `AspNetUserRoles` | `User` and `Manager` role assignments |

```text
InventoryItems 1 ──── * OrderItems * ──── 1 Orders
     stock                 ordered qty         optional UserId
```

One inventory record can appear on many orders. One order can contain many inventory items. Deleting an order cascades to its `OrderItems`. Deleting an inventory item is restricted while order lines still reference it. `Orders.UserId` references `AspNetUsers.Id`.

Migrations applied by the API:

- `InitialCreate`
- `AddIdentity`
- `AddOrderOwnership`

## Business logic

`InventoryItem` requires a positive `ItemId`, a name, a location, and a non-negative quantity. `DisplayInfo()` returns text such as `Item: Pallet Jack | Quantity: 12 | Location: Warehouse A`.

`Order` requires a positive `OrderId`, a customer name, and a placement date. `GetOrderSummary()` returns text such as `Order #1001 for Samir | Items: 2 | Placed: 4/5/2025`. The item count is the number of order lines.

`OrderItem` stores the ordered quantity for one inventory item on one order. Adding an item to an order does not change available stock. Ordered quantity must be greater than 0 and cannot exceed current stock.

Sample seeded data includes Pallet Jack quantity 12 in Warehouse A and orders 1001 and 1002, both of which reference that same Pallet Jack record.

## REST API endpoints

| Method | Path | Access | Purpose |
| --- | --- | --- | --- |
| `POST` | `/api/auth/register` | Anonymous | Register a user account |
| `POST` | `/api/auth/login` | Anonymous | Authenticate and return a JWT |
| `GET` | `/api/auth/me` | Authenticated | Return the current user |
| `GET` | `/api/inventory` | Authenticated | List inventory items |
| `POST` | `/api/inventory` | `Manager` | Create an inventory item |
| `DELETE` | `/api/inventory/{id}` | `Manager` | Delete an unreferenced inventory item |
| `GET` | `/api/orders` | Authenticated | List accessible orders |
| `GET` | `/api/orders/{id}` | Authenticated owner or `Manager` | Get one accessible order |
| `POST` | `/api/orders` | Authenticated | Create an order owned by the caller |
| `DELETE` | `/api/orders/{id}` | Authenticated owner or `Manager` | Delete an accessible order |

Validation failures return `400`. Missing resources return `404`. Duplicate keys or referenced inventory deletes return `409`.

## Registration and authentication

`POST /api/auth/register` creates an account and assigns the `User` role. The register payload cannot choose a privileged role. Passwords are hashed by ASP.NET Core Identity and are not stored in plaintext.

`POST /api/auth/login` verifies the username or email and password. Failed logins return a generic `Invalid username or password.` message. Repeated failures can lock the account.

`GET /api/auth/me` returns the authenticated username and email when a valid bearer token is supplied.

## JWT configuration

The API issues local JWT access tokens. Issuer and audience are configured as `LogiTrack` and `LogiTrack.Api`. Tokens expire after 60 minutes. The signing key is not stored in `appsettings.json`.

Set the signing key with User Secrets or an environment variable before running the API:

```powershell
dotnet user-secrets set "Jwt:SigningKey" "<at-least-32-character-secret>" --project LogiTrack.Api
```

The environment variable form is `Jwt__SigningKey`. The API refuses to start if the signing key is missing or shorter than 32 characters. Protected requests send `Authorization: Bearer <token>`.

This local JWT issuer is an educational example, not a production OAuth or OpenID Connect identity provider.

## Role-based authorization

| Caller | Inventory | Orders |
| --- | --- | --- |
| Guest | No access | No access |
| Authenticated `User` | View inventory | Create orders, and view or delete only their own orders |
| `Manager` | View, create, and delete inventory | View and delete every order |

Authorization is enforced on the server with `[Authorize]`, role checks, and order ownership checks. Newly created orders store the authenticated Identity user id in `Orders.UserId`. Ordinary users receive `403` for another user's order or an unowned seeded sample order.

Provision a local Manager account with secrets that are not committed:

```powershell
dotnet user-secrets set "Manager:Username" "<manager-username>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Email" "<manager-email>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Password" "<manager-password>" --project LogiTrack.Api
```

## Caching strategies

`GET /api/inventory` uses `IMemoryCache`. The cache stores inventory response DTOs, not tracked Entity Framework entities. The cache key is `inventory:all`, and the default absolute expiration is 30 seconds.

The first request after a miss loads the list from SQLite and stores the DTOs. Later requests within the expiration window return the cached list. Successful inventory creates, updates, and deletes invalidate the cache. Authorization still runs on the cached route.

Passwords, JWT tokens, orders, and user-specific order ownership data are not cached. The cache is a temporary copy. SQLite remains the source of truth.

## Query optimization

Inventory and order reads use asynchronous Entity Framework Core operations. Read-only inventory and order queries use `AsNoTracking`. HTTP order reads project response DTOs, including associated inventory values, in one query.

Order create loads all requested inventory items in one query and maps the saved in-memory order instead of reloading it. Order delete loads the order row and relies on SQLite cascade for the order lines. Existing primary-key and foreign-key indexes already covered the frequent filters, so no extra index was added.

## Persistent state management

Inventory, orders, order relationships, user accounts, roles, and order ownership survive application restarts because they are stored in SQLite. The REST API remains stateless between HTTP requests. Each request presents its bearer token and then loads the needed rows from the database.

A documented restart test created inventory item 70 and order 3001 for `persist.user`, stopped the API, and confirmed after restart that the item, order lines, account, `User` role, and ownership were still available. The first inventory request after restart was a cache miss and reloaded from SQLite.

## Project structure

```text
LogiTrack/
├── LogiTrack.sln
├── LogiTrack.Api/
├── LogiTrack.Tests/
├── docs/
├── benchmarks/
├── submission/
├── REFLECTION.md
├── global.json
├── .gitignore
└── README.md
```

## Running instructions

Prerequisites:

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)

Configure local secrets:

```powershell
dotnet user-secrets set "Jwt:SigningKey" "<at-least-32-character-secret>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Username" "<manager-username>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Email" "<manager-email>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Password" "<manager-password>" --project LogiTrack.Api
```

Build and run:

```powershell
dotnet restore LogiTrack.sln
dotnet build LogiTrack.sln
dotnet run --project LogiTrack.Api --launch-profile https
```

The first run creates `LogiTrack.Api/App_Data/logitrack.db`, applies migrations, and seeds sample data. That database file is local and is not committed.

Local URLs:

- API: [https://localhost:7198](https://localhost:7198)
- OpenAPI document: [https://localhost:7198/openapi/v1.json](https://localhost:7198/openapi/v1.json)
- Swagger UI: [https://localhost:7198/swagger](https://localhost:7198/swagger)

Swagger UI is available in Development. Sign in through `POST /api/auth/login`, then use the Authorize button with the returned token.

## Testing instructions

```powershell
dotnet test LogiTrack.sln
```

Persistence and API tests use isolated temporary SQLite databases. The suite covers business logic, API endpoints, authentication, authorization, caching, query reads, and persistence.

## Actual performance and test results

Final automated results recorded on 27 December 2026:

- `dotnet test LogiTrack.sln`: **Passed. Failed: 0, Passed: 94, Skipped: 0, Total: 94.**
- `dotnet test LogiTrack.sln -c Release`: **Passed. Failed: 0, Passed: 94, Skipped: 0, Total: 94.**
- `dotnet build LogiTrack.sln -c Release`: **Build succeeded. 0 Warning(s), 0 Error(s).**

Inventory caching measurements for 200 timed `GET /api/inventory` requests:

| Measurement | Before caching | After caching |
| --- | ---: | ---: |
| Total time | 195.135 ms | 109.801 ms |
| Median | 0.831 ms | 0.462 ms |
| Average | 0.886 ms | 0.491 ms |

Query optimization measurements on a dataset of 55 inventory items and 22 orders:

| Request | Before | After |
| --- | ---: | ---: |
| `GET /api/orders` median | 3.212 ms | 1.027 ms |
| `POST /api/orders` with 3 items | 9 database commands | 6 database commands |
| `DELETE /api/orders/{id}` with 3 items | 5 database commands | 2 database commands |

These figures describe one local sequential run. They are not a production capacity measurement. Full conditions and results are in the benchmark documents.

## Known limitations

- Swagger UI is enabled only in Development.
- `IMemoryCache` is in-process and is cleared when the API restarts.
- Inventory list responses can be up to 30 seconds old if inventory is changed outside the API.
- Orders record requested quantities and do not reserve or deduct stock.
- Seeded sample orders have no owner, so ordinary users receive `403` for those orders.
- SQLite is a local file database for this application.
- Local JWT authentication is educational and is not a production identity provider.
- `POST /api/inventory` returns `Location: /api/inventory/{id}`, and the API does not expose a separate inventory-by-id route.

## Documentation

- [Business logic and data modeling](docs/01-Business-Logic.md)
- [Entity Framework Core and SQLite](docs/02-Database.md)
- [API controllers](docs/03-API-Controllers.md)
- [Authentication](docs/04-Authentication.md)
- [Authorization](docs/05-Authorization.md)
- [Caching](docs/06-Caching.md)
- [Caching performance](benchmarks/01-Caching-Performance.md)
- [Query optimization](docs/07-Query-Optimization.md)
- [Query performance](benchmarks/02-Query-Performance.md)
- [State persistence](docs/08-State-Persistence.md)
- [Final testing](docs/09-Final-Testing.md)
- [Development reflection](REFLECTION.md)
- [Peer review submission mapping](submission/README.md)

## Version control

`.gitignore` excludes build output, local database files, user secrets, and other machine-specific artifacts.
