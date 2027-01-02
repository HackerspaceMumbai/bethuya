# Local Development with Keycloak (Opt-In)

By default, Bethuya runs in local development with `Authentication:Provider=None`.
Keycloak authentication is **opt-in** in `AppHost` so existing local workflows remain unchanged.

## Enabling Keycloak mode

Provide the two required Aspire secret parameters (via `dotnet user-secrets` in `AppHost/AppHost` or environment variables — never commit them to source control):

```powershell
dotnet user-secrets --project AppHost/AppHost/AppHost.csproj set "Parameters:keycloak-web-client-secret" "<local-random-value>"
dotnet user-secrets --project AppHost/AppHost/AppHost.csproj set "Parameters:keycloak-dev-user-password" "<local-random-password>"
```

Start AppHost with Keycloak auth opted in:

```powershell
$env:Keycloak__Enabled = "true"
aspire start
```

> **Note on `--isolated`:** The committed realm JSON allows only the fixed local callback ports (`https://localhost:7112` and `http://localhost:5095`, because Keycloak 26 does not support port wildcards). Running `aspire start --isolated` randomizes `web` ports and requires registering the assigned redirect URI in Keycloak for that run.

When `Keycloak:Enabled=true`:

- `AppHost` imports `AppHost/AppHost/Realms/bethuya-realm.json` into Keycloak (with `BETHUYA_KEYCLOAK_WEB_CLIENT_SECRET` and `BETHUYA_KEYCLOAK_DEV_USER_PASSWORD` passed from the Aspire secret parameters).
- `backend` exposes an HTTPS endpoint so `web` can forward `Authorization: Bearer <access_token>` over HTTPS (`https://backend`).
- `backend` validates JWTs against `Authentication:Keycloak:Authority` and explicit API audience `Authentication:Keycloak:Audience` (`bethuya-api`), distinct from the Web client ID (`bethuya-web`).
- `web` uses `Authentication:Provider=Keycloak` with Authorization Code + PKCE (`S256`). In `Development` only, `RequireHttpsMetadata` is relaxed for `http://` authorities.
- `X-Bethuya-Dev-Persona` is ignored by `backend` when `Authentication:Provider=Keycloak`.

## Realm roles and dev test users

The committed realm defines the exact case-sensitive platform roles: `Admin`, `Organizer`, `Curator`, and `Attendee`.

| Username | Email | Role |
|---|---|---|
| `admin-dev` | `admin-dev@bethuya.local` | `Admin` |
| `organizer-dev` | `organizer-dev@bethuya.local` | `Organizer` |
| `curator-dev` | `curator-dev@bethuya.local` | `Curator` |
| `attendee-dev` | `attendee-dev@bethuya.local` | `Attendee` |

Direct Access Grants (password grant) are intentionally **disabled** on all clients in the committed realm.

## Picking up realm JSON updates

`AppHost` mounts a persistent Docker volume for Keycloak by default. Keycloak **skips importing a realm** if the database on that volume already contains a realm with the same name (`bethuya`).

You have two options to pick up updated realm definitions safely:

1. **Run with a clean/disposable volume (recommended for verification — leaves your default volume untouched):**
   ```powershell
   $env:Keycloak__Enabled = "true"
   $env:Keycloak__DataVolumeName = "bethuya-keycloak-dev-$(Get-Date -Format yyyyMMddHHmmss)"
   aspire start
   ```
   Or disable the persistent volume completely for a one-off run:
   ```powershell
   $env:Keycloak__Enabled = "true"
   $env:Keycloak__DisableDataVolume = "true"
   aspire start
   ```
2. **Replace your own existing local Keycloak volume** (destructive to your local Keycloak users/state):
   Stop AppHost, identify your project's Keycloak Docker volume with `docker volume ls`, remove only that volume with `docker volume rm <volume-name>`, and restart AppHost with `Keycloak:Enabled=true`.
   Alternatively, import updated mappers/clients/users directly via the Keycloak Admin Console.

## Optional verification overrides

| Setting | Default | Purpose |
|---|---|---|
| `Keycloak:Enabled` | `false` | Opt in to Keycloak auth wiring for `backend` and `web` (local dev only). |
| `Keycloak:Realm` | `bethuya` | Realm name used in the authority URL. |
| `Keycloak:WebClientId` | `bethuya-web` | OIDC client ID for `web`. |
| `Keycloak:ApiAudience` | `bethuya-api` | Explicit API audience validated by `backend`. |
| `Keycloak:DataVolumeName` | *(unset)* | Mount a uniquely named Docker volume instead of the default persistent volume. |
| `Keycloak:DisableDataVolume` | `false` | Run Keycloak without any persistent Docker volume. |
| `Keycloak:RealmImportPath` | `AppHost/AppHost/Realms` | Override the directory mounted for realm import (e.g., for disposable expiry testing). |

## Production token-store requirements

The Web in-memory `KeycloakServerSideTokenStore` is **Development-only** and fails closed (throws on startup) in any non-Development environment when `Authentication:Provider=Keycloak`. Production deployments must provide a **distributed, persistent** `IUserTokenStore` with **bounded token-store lifetime** and **expiration cleanup** (evicting expired and invalidated session records so memory/storage cannot grow unboundedly across sessions or replicas).
