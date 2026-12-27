# LogiTrack

LogiTrack is an ASP.NET Core order management API. The current stage stores inventory and orders in SQLite, exposes REST endpoints for those records, protects those routes with ASP.NET Core Identity roles and JWT access tokens, and caches the inventory list in memory.

Public repository: [https://github.com/primedecho/LogiTrack](https://github.com/primedecho/LogiTrack)

## Current status

The solution builds and the API runs locally. Controllers are enabled, OpenAPI is generated, and Swagger UI is available in Development. On startup the API applies migrations, including `AddIdentity` and `AddOrderOwnership`, seeds sample inventory and orders, and provisions a local Manager account when Manager secrets are configured.

Orders record requested inventory. They do not reserve or deduct available stock.

`POST /api/auth/register` creates a `User` account. `POST /api/auth/login` returns a JWT. Guests cannot access inventory or order endpoints. Ordinary users can view inventory and manage their own orders. Managers can manage inventory and access all orders. `GET /api/inventory` caches response DTOs for 30 seconds and still requires authentication. The local JWT issuer is an educational example, not a production OAuth or OpenID Connect identity provider.

## Technologies

| Area | Technology |
| --- | --- |
| Runtime | .NET 11 (`global.json` pins SDK 11.0.101) |
| API | ASP.NET Core Web API with controllers |
| Persistence | Entity Framework Core 11 with SQLite as the durable source of truth |
| Authentication | ASP.NET Core Identity and JWT bearer tokens |
| Authorization | Role-based access and order ownership checks |
| Caching | `IMemoryCache` for `GET /api/inventory` |
| Query optimization | AsNoTracking, DTO projection, and fewer redundant database calls |
| API documentation | `Microsoft.AspNetCore.OpenApi` and Swagger UI |
| Tests | NUnit and `Microsoft.AspNetCore.Mvc.Testing` |

## Project structure

```text
LogiTrack/
├── LogiTrack.sln
├── LogiTrack.Api/                 ASP.NET Core Web API
│   ├── Controllers/               Inventory, order, and auth endpoints
│   ├── Data/                      LogiTrackContext, seeders, migrations
│   ├── Dtos/                      Request and response contracts
│   ├── Exceptions/                API error mapping
│   ├── Models/                    InventoryItem, Order, OrderItem, ApplicationUser
│   ├── Services/                  Inventory, order, and authentication services
│   ├── Properties/
│   ├── Program.cs
│   └── appsettings*.json
├── LogiTrack.Tests/               NUnit test project
├── docs/
│   ├── 01-Business-Logic.md       Models, relationships, and rules
│   ├── 02-Database.md             EF Core, migrations, and relationships
│   ├── 03-API-Controllers.md      Endpoint documentation and test results
│   ├── 04-Authentication.md       Identity, JWT login, and test results
│   ├── 05-Authorization.md        Roles, ownership, and access policy
│   ├── 06-Caching.md              Cache expiration, invalidation, and limits
│   ├── 07-Query-Optimization.md   Query review, changes, and trade-offs
│   ├── 08-State-Persistence.md    Durable SQLite state and restart verification
│   └── 09-Final-Testing.md        Capstone review, test results, and limitations
├── benchmarks/
│   ├── 01-Caching-Performance.md  Measured inventory timings before and after caching
│   └── 02-Query-Performance.md    Measured query counts and timings
├── submission/                    Course submission artifacts
├── global.json
├── .gitignore
└── README.md
```

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)

## Build

```powershell
dotnet restore LogiTrack.sln
dotnet build LogiTrack.sln
```

## Configure local secrets

The JWT signing key and Manager credentials are not stored in `appsettings.json`. Set them with User Secrets before running the API:

```powershell
dotnet user-secrets set "Jwt:SigningKey" "<at-least-32-character-secret>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Username" "<manager-username>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Email" "<manager-email>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Password" "<manager-password>" --project LogiTrack.Api
```

The same values can be supplied with environment variables such as `Jwt__SigningKey` and `Manager__Password`.

## Run the API

```powershell
dotnet run --project LogiTrack.Api --launch-profile https
```

The first run creates `LogiTrack.Api/App_Data/logitrack.db`, applies migrations, and seeds sample data. That database file is local and is not committed.

Local URLs:

- API: [https://localhost:7198](https://localhost:7198)
- OpenAPI document: [https://localhost:7198/openapi/v1.json](https://localhost:7198/openapi/v1.json)
- Swagger UI: [https://localhost:7198/swagger](https://localhost:7198/swagger)

HTTP requests to `http://localhost:5110` redirect to HTTPS when the `https` profile is used. OpenAPI and Swagger UI are enabled in the Development environment for local testing.

## Endpoints

| Method | Path | Purpose |
| --- | --- | --- |
| `POST` | `/api/auth/register` | Register a user account |
| `POST` | `/api/auth/login` | Authenticate and return a JWT access token |
| `GET` | `/api/auth/me` | Return the authenticated user |
| `GET` | `/api/inventory` | List inventory items (cached for 30 seconds) |
| `POST` | `/api/inventory` | Create an inventory item (`Manager`) |
| `DELETE` | `/api/inventory/{id}` | Delete an unreferenced inventory item (`Manager`) |
| `GET` | `/api/orders` | List accessible orders |
| `GET` | `/api/orders/{id}` | Get one accessible order with its items |
| `POST` | `/api/orders` | Create an order owned by the authenticated user |
| `DELETE` | `/api/orders/{id}` | Delete an accessible order |

## Tests

```powershell
dotnet test LogiTrack.sln
```

Persistence and API tests use isolated temporary SQLite databases.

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

## Version control

`.gitignore` excludes build output, local database files, user secrets, and other machine-specific artifacts.
