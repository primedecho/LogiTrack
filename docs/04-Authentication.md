# Activity 3: Authentication

This stage adds user accounts and JWT access tokens to the LogiTrack API. ASP.NET Core Identity stores accounts in the existing SQLite database. `POST /api/auth/register` creates an account. `POST /api/auth/login` authenticates the account and returns a locally issued JWT.

The locally issued JWT implementation is an educational example. It is not a replacement for a production OAuth or OpenID Connect identity provider.

Inventory and order endpoints remain public in this stage so existing catalog workflows can still be exercised. `GET /api/auth/me` is the protected probe used to verify bearer tokens.

## Identity and the database context

`ApplicationUser` inherits from `IdentityUser`. `LogiTrackContext` now inherits from `IdentityDbContext<ApplicationUser>` and still maps `InventoryItem`, `Order`, and `OrderItem`.

Identity is registered with Entity Framework stores:

- passwords are hashed by ASP.NET Core Identity
- usernames are unique and limited to letters, digits, `.`, `_`, and `-`
- email addresses must be unique
- passwords must be at least 12 characters and include uppercase, lowercase, a digit, and a non-alphanumeric character
- new accounts have lockout enabled

The `AddIdentity` migration creates the Identity tables and leaves the inventory and order tables in place. Startup still applies pending migrations and seeds the sample catalog.

## Endpoints

| Method | Path | Auth | Success | Purpose |
| --- | --- | --- | --- | --- |
| `POST` | `/api/auth/register` | Anonymous | `201 Created` | Create a user account |
| `POST` | `/api/auth/login` | Anonymous | `200 OK` | Authenticate and return a JWT access token |
| `GET` | `/api/auth/me` | Bearer token | `200 OK` | Return the authenticated username and email |

`AuthController` uses `UserManager<ApplicationUser>` through `AuthService` to create accounts and look up users. Login uses `SignInManager<ApplicationUser>.CheckPasswordSignInAsync` with lockout on failure.

### Register

```http
POST /api/auth/register
Content-Type: application/json

{
  "username": "samir.ops",
  "email": "samir.ops@example.com",
  "password": "Warehouse!2026"
}
```

Successful response:

```json
{
  "username": "samir.ops",
  "email": "samir.ops@example.com"
}
```

Duplicate usernames or emails return `409 Conflict`. Invalid usernames, emails, or passwords return `400 Bad Request`. The password is never returned.

### Login

```http
POST /api/auth/login
Content-Type: application/json

{
  "username": "samir.ops",
  "password": "Warehouse!2026"
}
```

Successful response:

```json
{
  "accessToken": "<jwt>",
  "tokenType": "Bearer",
  "expiresAt": "2026-12-27T16:42:42Z"
}
```

Unknown users, wrong passwords, and locked accounts all return `401 Unauthorized` with the same detail: `Invalid username or password.`

Send the token on protected requests:

```http
GET /api/auth/me
Authorization: Bearer <jwt>
```

Missing, malformed, or tampered tokens return `401 Unauthorized`.

## JWT validation and configuration

Issued tokens are signed with HMAC-SHA256. Incoming tokens are validated for:

- signature
- issuer
- audience
- expiration

Issuer, audience, and lifetime are configured in `appsettings.json`. The signing key is not stored in source control. For local development, set it with User Secrets:

```powershell
dotnet user-secrets set "Jwt:SigningKey" "<at-least-32-character-secret>" --project LogiTrack.Api
```

The same value can be supplied with the environment variable `Jwt__SigningKey`. The API refuses to start if the signing key is missing or shorter than 32 characters.

Passwords and access tokens are not written to application logs.

## HTTPS

The `https` launch profile serves the API at `https://localhost:7198` and redirects HTTP requests to HTTPS. Non-development environments also enable HSTS. JWT bearer metadata requires HTTPS outside Development.

```powershell
dotnet run --project LogiTrack.Api --launch-profile https
```

## Swagger UI

Swagger UI includes an **Authorize** button for the JWT bearer scheme. After logging in, paste the access token and call `GET /api/auth/me`. OpenAPI marks that operation as requiring `Bearer` authentication. Register and login remain anonymous.

## Actual testing results

Testing was performed on 27 December 2026 against a local HTTPS Development run at `https://localhost:7198`. Startup applied the `AddIdentity` migration first.

### Automated tests

```powershell
dotnet test LogiTrack.sln
```

Result: **Passed. Failed: 0, Passed: 72, Skipped: 0, Total: 72.**

`LogiTrack.Tests/AuthControllerTests.cs` covers successful registration, duplicate accounts, invalid email and weak passwords, hashed password storage, successful login, generic invalid-credential failures, lockout after repeated failures, a valid bearer token, and missing, invalid, or tampered tokens. Auth tests use an isolated temporary SQLite database and a test-only signing key.

### Live HTTP results

| Request | Status | Actual result |
| --- | --- | --- |
| `POST /api/auth/register` | 201 | Created `auth.tester.164241` and returned the username and email only. |
| `POST /api/auth/register` with the same username | 409 | Duplicate account was rejected. |
| `POST /api/auth/login` with valid credentials | 200 | Returned a Bearer access token. |
| `GET /api/auth/me` with that token | 200 | Returned the registered username and email. |
| `POST /api/auth/login` with a wrong password | 401 | `Invalid username or password.` |
| `GET /api/auth/me` with no token | 401 | Unauthorized. |
| `GET /api/auth/me` with `not-a-valid-token` | 401 | Unauthorized. |
| `GET /api/auth/me` with a tampered token | 401 | Unauthorized. |
| `GET /api/inventory` | 200 | Seeded inventory remained available. |
| `GET http://localhost:5110/api/inventory` | 307 | Redirected to `https://localhost:7198/api/inventory`. |

### Swagger UI

Swagger UI at `https://localhost:7198/swagger` showed the Authorize button and a lock icon on `GET /api/auth/me`. Executing the operations from Swagger produced:

- `POST /api/auth/register` for `swagger.ops`: `201`
- `POST /api/auth/login` with valid credentials: `200` and a Bearer token
- `GET /api/auth/me` after Authorize: `200` with `swagger.ops`
- `POST /api/auth/login` with a wrong password: `401` and `Invalid username or password.`
- `GET /api/auth/me` with `not-a-valid-token`: `401` and `WWW-Authenticate: Bearer error="invalid_token"`

## How to run

Set the local signing key, then start the HTTPS profile:

```powershell
dotnet user-secrets set "Jwt:SigningKey" "<at-least-32-character-secret>" --project LogiTrack.Api
dotnet run --project LogiTrack.Api --launch-profile https
```

Then open [https://localhost:7198/swagger](https://localhost:7198/swagger).
