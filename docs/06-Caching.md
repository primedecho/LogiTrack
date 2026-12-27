# Activity 4: Caching

This stage caches the `GET /api/inventory` response in memory. The cache stores inventory response DTOs for 30 seconds, returns that cached payload on later requests, and reloads from SQLite after the entry expires or is invalidated.

Authorization still runs on the cached route. `[Authorize]` executes before the controller reads the cache, so guests and invalid tokens still receive `401 Unauthorized`.

## What is cached

Only the inventory list is cached. The cache key is `inventory:all`. The stored value is a list of `InventoryItemResponse` DTOs, not tracked Entity Framework entities.

The following are not cached:

- passwords
- JWT access tokens
- order records
- user-specific order ownership data

## Expiration

`IMemoryCache` is registered with dependency injection. Each inventory cache entry uses absolute expiration of 30 seconds, configured as `InventoryCache:DurationSeconds`.

After the entry expires, the next `GET /api/inventory` is a cache miss. The API queries SQLite, maps the rows to DTOs, and stores a new cache entry.

## Invalidation

Successful inventory creates, updates, and deletes remove `inventory:all` immediately. The next inventory list request loads fresh data instead of waiting for the 30-second expiration.

Failed inventory operations, such as deleting an item that orders still reference, leave the existing cache entry in place.

Order create and delete do not change inventory quantities, so they do not invalidate the inventory cache.

## Instrumentation

The inventory service logs:

- `Inventory cache miss.`
- `Inventory cache hit.`
- `Inventory database query executed.`
- `Inventory cache invalidated.`

A cache hit does not execute the inventory list query.

## Limitations

- The cache is in-process memory. It is not shared across multiple API instances.
- Restarting the API clears the cache.
- Absolute expiration can serve data that is up to 30 seconds old if inventory is changed outside the API.
- The cache stores one shared inventory list for all authenticated callers. That is appropriate because inventory is not user-specific.
- Caching does not replace authorization, persistence, or a distributed cache.

## Tests

```powershell
dotnet test LogiTrack.sln
```

Result: **Passed. Failed: 0, Passed: 84, Skipped: 0, Total: 84.**

`LogiTrack.Tests/InventoryCacheTests.cs` verifies that a later request can return cached data after a direct database change, that expired entries reload fresh data, that create and delete invalidate the cache, and that authentication is still required after the cache is primed.

## Performance

Measured before-and-after results are in [benchmarks/01-Caching-Performance.md](../benchmarks/01-Caching-Performance.md).
