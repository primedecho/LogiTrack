# Activity 5: Persistent state management

LogiTrack keeps business data in SQLite. The REST API does not keep inventory, orders, users, or roles in request memory between HTTP calls. `IMemoryCache` is only a short-lived copy of the inventory list.

## Durable source of truth

`LogiTrackContext` stores application data in a SQLite file. The default path is `App_Data/logitrack.db`. The tables that survive an application restart are:

| Data | Table | Survives restart |
| --- | --- | --- |
| Inventory items | `InventoryItems` | Yes |
| Orders | `Orders` | Yes |
| Order lines and inventory relationships | `OrderItems` | Yes |
| User accounts | `AspNetUsers` | Yes |
| Roles and role assignments | `AspNetRoles`, `AspNetUserRoles` | Yes |
| Order ownership | `Orders.UserId` | Yes |

On startup the API applies pending migrations and then runs the seeders. Seeding inserts a sample row only when that key is missing, so a restart does not replace previously created inventory or orders.

## Stateless HTTP requests

Each HTTP request is independent. The API reads identity from the bearer token on that request and then loads the needed rows from SQLite.

- Inventory and order endpoints do not store server-side login sessions.
- `Orders.UserId` stores the ASP.NET Identity user identifier, not a raw JWT.
- Passwords are stored as Identity password hashes in `AspNetUsers.PasswordHash`.
- JWT access tokens are issued at login and are not written to the database.

A later request must send the token again. If the process stops, in-memory request state disappears and the next request rebuilds its result from SQLite.

## Temporary caching

`IMemoryCache` holds the inventory list DTO for 30 seconds. That cache is not the source of truth.

- Inventory creates, updates, and deletes write to SQLite first, then invalidate the cache.
- Restarting the API clears the in-process cache.
- The first `GET /api/inventory` after a restart is a cache miss and reloads from SQLite.
- Orders, users, roles, passwords, and JWT tokens are not cached.

## Persistence test

This test was run on 27 December 2026 against a local Development API at `https://localhost:7198` and an isolated SQLite file. The same database file was reused after the process stopped.

1. Start the application.
2. Register `persist.user`.
3. Sign in as the Manager and create inventory item `70`, `Restart Pallet`, quantity `9`, location `Warehouse D`.
4. Sign in as `persist.user` and create order `3001` with Pallet Jack x1 and Restart Pallet x2.
5. Request `GET /api/inventory` twice and confirm the second request is a cache hit.
6. Stop the application.
7. Confirm the SQLite file still contains the created rows.
8. Restart the application against the same database.
9. Verify the previously created data remains available.

### Results before stop

| Check | Result |
| --- | --- |
| Register `persist.user` | `201` |
| Create inventory item `70` | `201` |
| Create order `3001` | `201` |
| Order summary | `Order #3001 for Persist Customer \| Items: 2 \| Placed: 12/27/2026` |
| Inventory list after create | 6 items, including item `70` |
| Second inventory request | cache hit |

### SQLite contents after stop

| Check | Result |
| --- | --- |
| Inventory item `70` | `Restart Pallet`, quantity `9`, `Warehouse D` |
| Inventory count | `6` |
| Order `3001` | `Persist Customer`, placed `2026-12-27` |
| Order `3001` lines | item `1` quantity `1`, item `70` quantity `2` |
| `persist.user` | present, email `persist.user@example.com` |
| `persist.user` role | `User` |
| `manager.ops` role | `Manager` |
| Order `3001` `UserId` | matched the Identity id for `persist.user` |
| Password storage | Identity hash, not the plaintext password |
| Order `UserId` | Identity user id, not a JWT |

### Results after restart

| Check | Result |
| --- | --- |
| Guest `GET /api/orders` | `401` |
| Login as `persist.user` | `200` |
| `GET /api/auth/me` | `persist.user` |
| First inventory request | cache miss, then database query |
| Inventory item `70` | still present with quantity `9` |
| `GET /api/orders/3001` as owner | `200`, both order lines intact |
| `GET /api/orders` as owner | order `3001` only |
| Ordinary user `GET /api/orders/1001` | `403` |
| Other user `GET /api/orders/3001` | `403` |
| Manager `GET /api/orders/3001` | `200` |
| Manager create inventory item `71` | `201` |
| Ordinary user create inventory | `403` |

These results show that inventory, orders, relationships, accounts, roles, and order ownership survived the restart. The inventory cache was empty after restart and was rebuilt from SQLite on the first list request.

## Limitations

- SQLite is a local file. It is durable for this application process and machine, and it is not a shared server database.
- `IMemoryCache` is per process. Multiple API instances would not share cached inventory.
- JWT tokens issued before a restart remain valid until they expire, as long as the signing key is unchanged. The token is still presented on each request; the API does not look up a stored token record.
