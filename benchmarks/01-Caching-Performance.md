# Inventory caching performance

These measurements compare `GET /api/inventory` before and after in-memory caching. All timings below were recorded on 27 December 2026. No values were estimated.

## Conditions

Both runs used the same protocol:

- Machine: `DESKTOP-CR2F9M3`
- OS: Microsoft Windows NT 10.0.26300.0
- Processor: Intel64 Family 6 Model 183 Stepping 1, GenuineIntel
- API: local Development build, HTTPS at `https://localhost:7198`
- Database: a fresh isolated SQLite file containing the five seeded inventory items
- Caller: authenticated Manager
- Client: .NET `HttpClient` with certificate validation disabled for the local development certificate
- Warmup: 20 sequential `GET /api/inventory` requests
- Timed sample: 200 sequential `GET /api/inventory` requests
- Timer: `Stopwatch`, including response body read

The before run used the API immediately before caching was added. The after run used the same machine, dataset, authentication, warmup, and request count after `IMemoryCache` was enabled with a 30-second expiration.

## Results

| Measurement | Before caching | After caching |
| --- | ---: | ---: |
| Timed requests | 200 | 200 |
| Total time | 195.135 ms | 109.801 ms |
| Minimum | 0.579 ms | 0.389 ms |
| Median | 0.831 ms | 0.462 ms |
| Average | 0.886 ms | 0.491 ms |
| 95th percentile | 1.153 ms | 0.609 ms |
| Maximum | 4.601 ms | 1.902 ms |
| First timed request | 2.717 ms | 1.445 ms |
| Last timed request | 0.833 ms | 0.482 ms |

On this sample, the cached run completed the 200 timed requests in less total time, and the median request time decreased from 0.831 ms to 0.462 ms.

## Cache instrumentation from the after run

During the after measurement, including the initial request, warmup, timed sample, and later create/delete checks, the API logged:

| Event | Count |
| --- | ---: |
| Inventory cache miss | 3 |
| Inventory cache hit | 220 |
| Inventory database query executed | 3 |
| Inventory cache invalidated | 2 |

The 220 hits match the 20 warmup requests plus the 200 timed requests. The three misses were the first inventory read, the read after creating a temporary item, and the read after deleting that item. Create and delete each invalidated the cache. A guest request after the cache was primed still returned `401`.

## Notes

These figures describe one local sequential run. They include HTTPS, JWT authentication, authorization, JSON serialization, and local SQLite or cache access. They are not a production capacity measurement.
