# LogiTrack

LogiTrack is an ASP.NET Core order management API. The current stage stores inventory and orders in SQLite and exposes REST endpoints for listing, creating, and deleting those records.

Public repository: [https://github.com/primedecho/LogiTrack](https://github.com/primedecho/LogiTrack)

## Current status

The solution builds and the API runs locally. Controllers are enabled, OpenAPI is generated, and Swagger UI is available in Development. On startup the API applies the `InitialCreate` migration and seeds sample inventory and orders into a local SQLite database.

Orders record requested inventory. They do not reserve or deduct available stock.

## Technologies

| Area | Technology |
| --- | --- |
| Runtime | .NET 11 (`global.json` pins SDK 11.0.101) |
| API | ASP.NET Core Web API with controllers |
| Persistence | Entity Framework Core 11 with SQLite |
| API documentation | `Microsoft.AspNetCore.OpenApi` and Swagger UI |
| Tests | NUnit and `Microsoft.AspNetCore.Mvc.Testing` |

## Project structure

```text
LogiTrack/
├── LogiTrack.sln
├── LogiTrack.Api/                 ASP.NET Core Web API
│   ├── Controllers/               Inventory and order endpoints
│   ├── Data/                      LogiTrackContext, seeder, migrations
│   ├── Dtos/                      Request and response contracts
│   ├── Exceptions/                API error mapping
│   ├── Models/                    InventoryItem, Order, OrderItem
│   ├── Services/                  Inventory and order services
│   ├── Properties/
│   ├── Program.cs
│   └── appsettings*.json
├── LogiTrack.Tests/               NUnit test project
├── docs/
│   ├── 01-Business-Logic.md       Models, relationships, and rules
│   ├── 02-Database.md             EF Core, migrations, and relationships
│   └── 03-API-Controllers.md      Endpoint documentation and test results
├── benchmarks/                    Performance measurements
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

## Run the API

```powershell
dotnet run --project LogiTrack.Api --launch-profile http
```

The first run creates `LogiTrack.Api/App_Data/logitrack.db`, applies migrations, and seeds sample data. That database file is local and is not committed.

Local URLs:

- API: [http://localhost:5110](http://localhost:5110)
- OpenAPI document: [http://localhost:5110/openapi/v1.json](http://localhost:5110/openapi/v1.json)
- Swagger UI: [http://localhost:5110/swagger](http://localhost:5110/swagger)

OpenAPI and Swagger UI are enabled in the Development environment for local testing.

## Endpoints

| Method | Path | Purpose |
| --- | --- | --- |
| `GET` | `/api/inventory` | List inventory items |
| `POST` | `/api/inventory` | Create an inventory item |
| `DELETE` | `/api/inventory/{id}` | Delete an unreferenced inventory item |
| `GET` | `/api/orders` | List orders |
| `GET` | `/api/orders/{id}` | Get one order with its items |
| `POST` | `/api/orders` | Create an order with multiple items |
| `DELETE` | `/api/orders/{id}` | Delete an order |

## Tests

```powershell
dotnet test LogiTrack.sln
```

Persistence and API tests use isolated temporary SQLite databases.

## Documentation

- [Business logic and data modeling](docs/01-Business-Logic.md)
- [Entity Framework Core and SQLite](docs/02-Database.md)
- [API controllers](docs/03-API-Controllers.md)

## Version control

`.gitignore` excludes build output, local database files, user secrets, and other machine-specific artifacts.
