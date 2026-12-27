# Query performance

These measurements compare inventory and order endpoints before and after the query optimizations. All values below were recorded on 27 December 2026. No values were estimated.

## Conditions

Both runs used the same protocol:

- Machine: `DESKTOP-CR2F9M3`
- OS: Microsoft Windows NT 10.0.26300.0
- Processor: Intel64 Family 6 Model 183 Stepping 1, GenuineIntel
- API: local Development build, HTTPS at `https://localhost:7198`
- Database: a fresh isolated SQLite file
- Dataset: 55 inventory items and 22 orders after setup. The 20 added orders each contained 3 lines.
- Caller for read timings: authenticated Manager
- Client: .NET `HttpClient` with certificate validation disabled for the local development certificate
- Read warmup: 10 sequential requests
- Timed sample: 100 sequential requests
- Timer: `Stopwatch`, including response body read
- Query counts: EF Core `Executed DbCommand` log entries for one isolated request

Inventory cache-miss timings invalidated the cache before each of 20 measured `GET /api/inventory` requests.

The before run used the API immediately before the query changes. The after run rebuilt the same dataset and repeated the same requests.

## Query counts

| Request | Before | After |
| --- | ---: | ---: |
| `GET /api/orders` | 1 | 1 |
| `GET /api/orders/1001` | 1 | 1 |
| `GET /api/inventory` cache miss | 1 | 1 |
| `GET /api/inventory` cache hit | 0 | 0 |
| `POST /api/orders` with 3 items | 9 | 6 |
| `DELETE /api/orders/{id}` with 3 items | 5 | 2 |

`GET` query counts did not change because those reads already used one joined query. `POST /api/orders` dropped from 9 commands to 6 by loading the three inventory items in one query and skipping the post-save reload. `DELETE /api/orders/{id}` dropped from 5 commands to 2 by deleting the order row and letting SQLite cascade the order lines.

## Response times

### `GET /api/orders`

| Measurement | Before | After |
| --- | ---: | ---: |
| Timed requests | 100 | 100 |
| Total time | 352.195 ms | 115.522 ms |
| Minimum | 2.648 ms | 0.880 ms |
| Median | 3.212 ms | 1.027 ms |
| Average | 3.362 ms | 1.079 ms |
| 95th percentile | 3.795 ms | 1.356 ms |
| Maximum | 14.142 ms | 2.317 ms |

### `GET /api/orders/1001`

| Measurement | Before | After |
| --- | ---: | ---: |
| Timed requests | 100 | 100 |
| Total time | 114.268 ms | 85.412 ms |
| Minimum | 0.940 ms | 0.614 ms |
| Median | 1.057 ms | 0.763 ms |
| Average | 1.104 ms | 0.821 ms |
| 95th percentile | 1.372 ms | 1.088 ms |
| Maximum | 1.475 ms | 3.055 ms |

### `GET /api/inventory` cache miss

| Measurement | Before | After |
| --- | ---: | ---: |
| Timed requests | 20 | 20 |
| Minimum | 0.966 ms | 0.620 ms |
| Median | 1.100 ms | 0.759 ms |
| Average | 1.797 ms | 0.773 ms |
| Maximum | 14.579 ms | 0.972 ms |

On this sample, the optimized run completed the timed order-list requests in less total time, and the order-list median decreased from 3.212 ms to 1.027 ms. The single-order median decreased from 1.057 ms to 0.763 ms. The inventory cache-miss median decreased from 1.100 ms to 0.759 ms.

## Behavior checks from the after run

| Check | Result |
| --- | --- |
| Seeded Pallet Jack `displayInfo` | `Item: Pallet Jack \| Quantity: 12 \| Location: Warehouse A` |
| `GET /api/orders/1001` summary | `Order #1001 for Samir \| Items: 2 \| Placed: 4/5/2025` |
| Created order 2098 summary | `Order #2098 for Query Count \| Items: 3 \| Placed: 12/27/2026` |
| Guest `GET /api/orders` | `401` |
| Ordinary user `GET /api/orders/1001` | `403` |
| Ordinary user `GET /api/orders/2001` | `200` |

## Notes

These figures describe one local sequential run. They include HTTPS, JWT authentication, authorization, JSON serialization, and SQLite access. They are not a production capacity measurement. The after single-order maximum of 3.055 ms was higher than the before maximum of 1.475 ms even though the median and average were lower.
