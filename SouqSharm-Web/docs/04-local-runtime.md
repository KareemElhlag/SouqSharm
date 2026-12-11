# Local runtime: one merged stack, one HTTPS origin

The web and backend run as **one isolated Compose project** (`souqsharm`) defined by the
repository-root `docker-compose.yml`. `SouqSharm-Web/docker-compose.yml` and
`SouqSharm-BackEnd/SouqSharm/docker-compose.yml` only `include` it — there is no second stack.

`https://localhost:8443` serves everything from one origin, because the API's `__Host-` cookies need exactly that:

| Path       | What                                                    | Container         |
| ---------- | ------------------------------------------------------- | ----------------- |
| `/`        | Next onboarding (sign-in)                               | `onboarding`      |
| `/admin/`  | React staff dashboard (built files, deep-link fallback) | `gateway` (Caddy) |
| `/vendor/` | React merchant dashboard                                | `gateway` (Caddy) |
| `/api/`    | the .NET API, path unchanged                            | `api`             |
| `/hubs/`   | SignalR notifications hub (WebSocket)                   | `api`             |

Private network `souqsharm-app` (172.30.77.0/24), named volumes, PostgreSQL with no public
port (127.0.0.1:5434 for local tools), API also on 127.0.0.1:5080 for debugging.
Migrations run in the `migrate` service before the API starts; they are never added by compose.

## Commands (Windows PowerShell, repository root)

```powershell
Copy-Item .env.example .env   # fill ADMIN_* for the first staff admin, remove ADMIN_PASSWORD after
docker compose up -d --build --wait
# open https://localhost:8443  (trust-ca.ps1 optionally installs the Caddy local CA, asks first)
docker compose down           # stop, data kept
docker compose down -v        # stop and delete this project's volumes
```

Or `SouqSharm-Web/dev/compose/up.ps1` (prompts for the admin when `.env` has none) and `down.ps1`.
Fixtures: `seed.ps1`. Contract snapshot: `capture-openapi.ps1`.

Optional: `--profile scale` adds Redis (set `REDIS_CONNECTION=redis:6379` in `.env` for the
SignalR backplane), `--profile observability` adds Seq, `--profile tools` is the .NET SDK
tooling used by `scripts/*.ps1` and `verify-local.ps1`.

## What to check by hand

Sign in as the staff admin → lands on `/admin/stores`; filters survive refresh; a staff member
without `stores.manage` sees "You do not have access"; sign-out then reopening `/admin/stores`
shows signed-out; DevTools cookies show `__Host-ss_at` HttpOnly+Secure and no token in storage.
Notifications appear ~2s after commit (outbox poll), persisted first, then pushed over SignalR.

## Why a mock result is not a result

`dev/mock-api.mjs` checks the web side only. Only the steps above against the real API count.
