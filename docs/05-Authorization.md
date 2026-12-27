# Activity 3: Authorization

This stage protects LogiTrack inventory and order routes with ASP.NET Core authorization. Authentication still issues a JWT. Authorization then decides what that authenticated caller may do.

Access control is enforced on the server with `[Authorize]` attributes, role checks, and order ownership checks. Client-side hiding of buttons is not treated as a security control.

## Roles

The API defines two application roles:

| Role | Assigned to |
| --- | --- |
| `User` | Every newly registered account |
| `Manager` | Accounts provisioned through local secure configuration |

Registration always assigns `User`. The register payload cannot choose a role. There is no public endpoint that lets a caller grant `Manager` to themselves or anyone else.

Existing accounts that have no role are assigned `User` on startup.

## Access policy

| Caller | Inventory | Orders |
| --- | --- | --- |
| Guest | No access | No access |
| Authenticated `User` | View inventory | Create orders, and view or delete only their own orders |
| `Manager` | View, create, and delete inventory | View and delete every order |

Inventory creation and deletion require the `Manager` role. Ordinary users receive `403 Forbidden` if they attempt those operations.

Newly created orders store the authenticated user's identity in `Orders.UserId`. Ordinary users who request or delete another user's order, or an unowned seeded sample order, receive `403 Forbidden`. Managers can access those orders.

Unauthenticated requests, invalid tokens, and expired tokens receive `401 Unauthorized`.

## Manager provisioning

A local Manager account is created from configuration that is not stored in source control:

```powershell
dotnet user-secrets set "Manager:Username" "<manager-username>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Email" "<manager-email>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Password" "<manager-password>" --project LogiTrack.Api
```

The same values can be supplied with environment variables `Manager__Username`, `Manager__Email`, and `Manager__Password`. On startup, if all three values are present, the API creates the account if needed and assigns the `Manager` role. The password is not written to application logs.

After provisioning, sign in through `POST /api/auth/login` and send the returned token as `Authorization: Bearer <jwt>`.

## Protected endpoints

| Method | Path | Required access |
| --- | --- | --- |
| `GET` | `/api/inventory` | Authenticated user |
| `POST` | `/api/inventory` | `Manager` |
| `DELETE` | `/api/inventory/{id}` | `Manager` |
| `GET` | `/api/orders` | Authenticated user; managers see all orders |
| `GET` | `/api/orders/{id}` | Owner or `Manager` |
| `POST` | `/api/orders` | Authenticated user; the order is stored with that user's identity |
| `DELETE` | `/api/orders/{id}` | Owner or `Manager` |

`POST /api/auth/register` and `POST /api/auth/login` remain anonymous. `GET /api/auth/me` still requires a valid token.

## Status codes

| Code | When it is used |
| --- | --- |
| `401` | Missing, invalid, or expired authentication |
| `403` | Authenticated caller lacks the required role or does not own the order |
| `404` | The order or inventory item does not exist |

## Actual testing results

Testing was performed on 27 December 2026 against a local HTTPS Development run at `https://localhost:7198`. Startup applied the `AddOrderOwnership` migration and provisioned the local Manager account.

### Automated tests

```powershell
dotnet test LogiTrack.sln
```

Result: **Passed. Failed: 0, Passed: 79, Skipped: 0, Total: 79.**

`LogiTrack.Tests/AuthorizationTests.cs` covers guest requests, invalid and expired tokens, ordinary user access, manager access, attempts to read or delete another user's order, manager-only inventory operations, and attempts to self-assign the `Manager` role. Existing inventory and order controller tests now authenticate with the appropriate role.

### Live HTTP results

| Request | Status | Actual result |
| --- | --- | --- |
| `GET /api/inventory` with no token | 401 | Guest access was rejected. |
| `GET /api/orders` with no token | 401 | Guest access was rejected. |
| `POST /api/inventory` with no token | 401 | Guest access was rejected. |
| `GET /api/inventory` as an ordinary user | 200 | Seeded inventory was returned. |
| `POST /api/inventory` as an ordinary user | 403 | Manager-only create was rejected. |
| `DELETE /api/inventory/5` as an ordinary user | 403 | Manager-only delete was rejected. |
| `POST /api/orders` as an ordinary user | 201 | Created order 7707 owned by that user. |
| `GET /api/orders` as that user | 200 | Returned only the caller's order. |
| `GET /api/orders/7707` as the owner | 200 | The owner could read the order. |
| `GET /api/orders/7707` as another user | 403 | `You do not have access to this order.` |
| `DELETE /api/orders/7707` as another user | 403 | The other user could not delete the order. |
| `GET /api/orders/1001` as an ordinary user | 403 | The unowned seeded order was not visible to ordinary users. |
| `POST /api/inventory` as Manager | 201 | Created a temporary inventory item. |
| `GET /api/orders` as Manager | 200 | Returned seeded orders 1001 and 1002 and the user's order. |
| `GET /api/orders/7707` as Manager | 200 | Manager could read another user's order. |
| `GET /api/orders/1001` as Manager | 200 | Manager could read the seeded order. |
| `DELETE /api/inventory/42` as Manager | 204 | Temporary inventory item was removed. |
| `DELETE /api/orders/7707` as the owner | 204 | The owner could delete the order. |
| `GET /api/inventory` with `not-a-valid-token` | 401 | Invalid token was rejected. |
| `GET /api/orders` with an expired token | 401 | Expired token was rejected. |

Temporary live records were removed after the checks.

## How to run

Set the JWT signing key and Manager secrets, then start the HTTPS profile:

```powershell
dotnet user-secrets set "Jwt:SigningKey" "<at-least-32-character-secret>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Username" "<manager-username>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Email" "<manager-email>" --project LogiTrack.Api
dotnet user-secrets set "Manager:Password" "<manager-password>" --project LogiTrack.Api
dotnet run --project LogiTrack.Api --launch-profile https
```

Then open [https://localhost:7198/swagger](https://localhost:7198/swagger), sign in, and authorize with the returned token.
