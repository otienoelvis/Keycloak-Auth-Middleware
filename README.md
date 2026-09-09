# AuthMan API 

AuthMan API is the **authentication middleware / gateway for Keycloak** - a .NET 10 API that sits between your apps and a Keycloak realm. Applications never talk to the Keycloak Admin API directly; they go through AuthMan API.

**Keycloak is the source of truth** for identity, tenancy, and organization membership. AuthMan API adds a thin, local Postgres mirror (ASP.NET Core Identity + EF Core) so services can look up user profiles quickly without hammering Keycloak.

## What it does

- **Register users in Keycloak** (with optional organization assignment) and mirror them locally
- **Validate incoming JWTs** issued by the Keycloak realm (`Keycloak.AuthServices`) - this API is a resource server
- **Manage Keycloak Organizations** - used as the multi-tenancy model; one Keycloak organization = one tenant
- **Front the Keycloak Admin REST API** - users, passwords, realm roles, identity providers, organization membership - with a cached client-credentials admin token
- **Expose a server-to-server admin surface** protected by an `azp` (client) claim policy

## How the pieces fit

```
Your app ──(JWT)──► AuthMan API API ──(admin REST, cached token)──► Keycloak
                       │
                       └──(mirror)──► PostgreSQL (users, organizations)
```

- **Keycloak** holds accounts, credentials, sessions, realm roles, identity providers, and organizations. No passwords are ever stored by AuthMan API.
- **AuthMan API** validates bearer tokens against the realm, wraps admin operations (register, reset, verify, disable, org CRUD, membership), and keeps a read mirror in Postgres.
- **Tenancy** is resolved from Keycloak organization membership (`ResolveTenantFromKeycloakAsync`). The `TenantResolutionMiddleware` cross-checks the JWT `tenant_id` claim against the `X-Tenant-ID` header and logs mismatches (spoofing detection).

## Endpoints

### `/api/auth`
| Endpoint | Description |
|---|---|
| `POST /api/auth/register` | Create the user in Keycloak, set password, mirror locally, optionally join an organization |
| `GET /api/auth/me` | Current user profile, syncing the local mirror on first call |
| `POST /api/auth/change-password` | Reset password via Keycloak Admin |
| `POST /api/auth/forgot-password` | Trigger Keycloak's password-reset email (enumeration-safe response) |
| `POST /api/auth/verify-email` | Trigger Keycloak's email-verification email |
| `GET /api/auth/identity-providers` | Public list of identity providers shown on the Keycloak login page |
| `PUT /api/auth/profile` | Update first/last name in Keycloak + local mirror |
| `DELETE /api/auth/account` | Soft-delete: disable in Keycloak, mark deleted in the mirror |

### `/api/orgs` (authenticated)
Organization CRUD backed by the Keycloak Organizations API, with members, member counts, and a local mirror. Members can only manage the organization they belong to (`CallerOwnsOrg`).

### `/api/admin/orgs` (server-to-server)
Same organization management for internal services. Requires the `ServerOnly` authorization policy - only tokens whose `azp` claim is `myapi-admin-client` / `api-beta-client` are accepted.

### Health & docs
- `GET /health` - status, environment, version
- `GET /healthz` - liveness probe
- Scalar API reference (OpenAPI) served by default at `/scalar/v1`

## Notable design choices

- **Cached admin token** - client-credentials token is cached in memory until just before expiry, so Keycloak isn't hit for a token on every request.
- **Cached org membership** - `GET /api/auth/me` resolves the user's organizations on every call; membership lists are cached 60s and invalidated on member add/remove.
- **Dual-write mirror** - Keycloak is written first, then the local row (`OrganizationService`, `UserSyncService`).
- **Enumeration protection** - forgot-password returns the same response whether or not the email exists.
- **Soft-deletes** - account deletion disables the Keycloak user (reversible) and soft-deletes the local row.

## Tech stack

- .NET 10 (ASP.NET Core), C# - solution `AuthMan.slnx`
- Keycloak (`Keycloak.AuthServices.Authentication` for JWT validation, raw Admin REST calls via `IHttpClientFactory`)
- EF Core 10 + Npgsql (PostgreSQL, pooled connections, auto-migrates on startup)
- ASP.NET Core Identity (local mirror only)
- Serilog, FluentValidation, AutoMapper, MediatR, CAP (RabbitMQ / Azure Service Bus / in-memory), Scalar for API docs

## Configuration

Configuration lives in `appsettings.json` (defaults) and `appsettings.local.json` (local overrides):

```json
{
  "Keycloak": {
    "realm": "my-local",
    "auth-server-url": "https://auth.example.com/",
    "resource": "my-api",
    "credentials": { "secret": "<client-secret>" },
    "verify-token-audience": true
  },
  "KeycloakAdmin": {
    "BaseUrl": "https://auth.example.com/",
    "Realm": "myapi-local",
    "ClientId": "myapi-admin-client",
    "ClientSecret": "<admin-client-secret>"
  },
  "ConnectionStrings": {
    "PoolSize": 20,
    "DefaultConnection": "<postgres-connection-string>"
  }
}
```

- `Keycloak` - realm used to **validate incoming JWTs** (resource-server side)
- `KeycloakAdmin` - realm + client used for **admin operations** (service account with `client_credentials` grant)
- Keycloak emails (reset/verify) require SMTP configured in the realm: Realm Settings → Email

## Running locally

```bash
# Build and run (http profile listens on http://localhost:5200)
dotnet run --project src/AuthMan.Api --launch-profile http

# API docs: https://localhost:5200/scalar/v1
# Health:   https://localhost:5200/health
```

The `http` profile sets `ASPNETCORE_ENVIRONMENT=staging`; use `https` for `Development`. The database is migrated automatically at startup.

Docker: `docker build -f src/AuthMan.Api/Dockerfile -t AuthMan API .` (runs as non-root, .NET 10 base image).

## Project structure

```
src/
  AuthMan.Api/            Web API - controllers, middleware, filters, DI
  AuthMan.Application/    Application logic (CQRS-ready)
  AuthMan.Domain/         Entities (ApplicationUser, Organization), interfaces
  AuthMan.Infrastructure/ EF Core DbContext, KeycloakAdminService, OrganizationService,
                          UserSyncService, claims transformer, DI wiring
  AuthMan.Contract/       DTOs, ApiResponse<T>, options
  AuthMan.Events/         Integration events (CAP event bus)
```
