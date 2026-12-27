# LogiTrack

LogiTrack is an ASP.NET Core order management API. Activity 1 added inventory and order models. Activity 2 stores those models in SQLite through Entity Framework Core, with migrations, seeding, and isolated persistence tests. HTTP controllers for inventory and orders are not added yet.

Public repository: [https://github.com/primedecho/LogiTrack](https://github.com/primedecho/LogiTrack)

## Current status

The solution builds and the API runs locally. Controllers are enabled, OpenAPI is generated, and Swagger UI is available in Development. On startup the API applies the `InitialCreate` migration and seeds sample inventory and orders into a local SQLite database.

## Technologies

| Area | Technology |
| --- | --- |
| Runtime | .NET 11 (`global.json` pins SDK 11.0.101) |
| API | ASP.NET Core Web API with controllers |
| Persistence | Entity Framework Core 11 with SQLite |
| API documentation | `Microsoft.AspNetCore.OpenApi` and Swagger UI |
| Tests | NUnit |

## Project structure

```text
LogiTrack/
├── LogiTrack.sln
├── LogiTrack.Api/                 ASP.NET Core Web API
│   ├── Controllers/               Controller endpoints (empty until later stages)
│   ├── Data/                      LogiTrackContext, seeder, migrations
│   ├── Models/                    InventoryItem, Order, OrderItem
│   ├── Services/                  Inventory and order services
│   ├── Properties/
│   ├── Program.cs
│   └── appsettings*.json
├── LogiTrack.Tests/               NUnit test project
├── docs/
│   ├── 01-Business-Logic.md       Activity 1 models, relationships, and rules
│   └── 02-Database.md             EF Core, migrations, and relationships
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

## Tests

```powershell
dotnet test LogiTrack.sln
```

Persistence tests use isolated temporary SQLite databases.

## Documentation

- [Activity 1: Business Logic and Data Modeling](docs/01-Business-Logic.md)
- [Activity 2: Entity Framework Core and SQLite](docs/02-Database.md)

## Version control

`.gitignore` excludes build output, local database files, user secrets, and other machine-specific artifacts.
