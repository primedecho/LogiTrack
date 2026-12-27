# Reflection

I built LogiTrack as an independent ASP.NET Core capstone, adding one verified stage at a time: domain models, SQLite persistence, REST controllers, authentication, authorization, caching, query optimization, restart persistence, and a final review. Each stage was committed separately so the history shows the actual sequence of work.

## Development process

I started with inventory and order models that keep available stock separate from ordered quantity. After that I added Entity Framework Core and SQLite, then controllers and DTOs, then Identity and JWT login, then roles and order ownership. Later stages added a 30-second inventory cache, query cleanup, a documented restart test, and a final NUnit and Swagger review.

I kept the API local, used isolated SQLite files for tests and measurements, and recorded only timings and query counts that I actually ran. Secrets such as the JWT signing key and Manager password stayed in User Secrets and were not committed.

## Challenges

The first persistence challenge was keeping one inventory record reusable across orders. I modeled that with `OrderItem` so Pallet Jack could appear on both sample orders without copying the stock row.

Authentication introduced a package warning from an older cryptography dependency pulled in by JWT bearer authentication. I pinned `Microsoft.Bcl.Cryptography` 11.0.1 and continued using Identity password hashing rather than storing plaintext passwords.

Authorization required a clear split between `401` and `403`. Guests and bad tokens had to fail authentication, while ordinary users who requested another user's order had to fail authorization. I stored the Identity user id on the order instead of the JWT itself.

Caching had to stay behind authorization. A cached inventory list could not become a way for guests to read inventory. I also had to invalidate the cache after inventory changes so the 30-second window would not hide a successful create or delete.

Query optimization was easy to over-claim. The order list was already one joined query, so the useful work was removing tracking from reads, projecting DTOs, loading order-create inventory items in one query, and deleting orders without loading unused inventory rows. I measured query counts from EF Core logs and discarded an early count that had been polluted by later requests.

During the query work, a DTO projection returned the correct order lines but an order summary that said `Items: 0`. The summary had been generated from an empty `Order` object. I fixed the mapper so the summary used the projected line count, then re-ran the tests.

Performance measurement also needed a fair protocol. I measured before and after on the same machine, dataset, authentication, warmup, and request count, and I did not invent missing numbers.

## AI assistance

I used AI assistance throughout the project to draft models, controllers, tests, documentation, and measurement scripts. That help was useful for scaffolding and for spotting missing cases, but I treated generated code as a draft. I verified behavior with `dotnet test`, live API requests, Swagger UI, SQLite inspection after a restart, and before-and-after timing runs.

AI assistance was especially useful while debugging. It helped me trace the empty order summary after projection, separate real query counts from leftover log lines, and check that cache hits did not skip authorization. I still required the tests and live checks to pass before committing.

## Debugging and optimization decisions

I kept controllers thin and put rules in services so NUnit tests could cover both model behavior and HTTP results. API tests used `WebApplicationFactory` and a fresh SQLite file so one test would not leak data into another.

I cached only inventory response DTOs. Orders, passwords, and tokens stayed out of the cache because they are user-specific or sensitive. Read queries used `AsNoTracking` or DTO projection because those endpoints return data and do not update the loaded entities.

I did not add extra indexes after reviewing the actual filters. Primary keys and the existing `Orders.UserId` and `OrderItems.ItemId` indexes already matched the queries in use. I also kept `Include` for internal write and test paths that still needed tracked order graphs, and used projection for HTTP reads.

The final suite passed 94 tests with 0 failures and 0 skipped tests. The Release build succeeded with no warnings. Those results, together with the recorded cache and query measurements, are the basis for the claims in the README and submission files.
