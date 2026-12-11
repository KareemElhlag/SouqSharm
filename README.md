# SouqSharm

Backend (.NET modular monolith) + Web (pnpm monorepo: Next onboarding, React admin/vendor)
+ PostgreSQL, merged into **one isolated Docker Compose stack**.

## Run everything (one command)

```powershell
Copy-Item .env.example .env   # then fill ADMIN_* in .env for the first staff admin
docker compose up -d --build --wait
```

Open **https://localhost:8443** (Caddy local CA: the browser warns until you run
`SouqSharm-Web/dev/compose/trust-ca.ps1`, which asks first).

| Path | What | Container |
|---|---|---|
| `/` | Next onboarding / sign-in | `onboarding` |
| `/admin/` | React staff dashboard | `gateway` (built files) |
| `/vendor/` | React merchant dashboard | `gateway` (built files) |
| `/api/` | .NET API | `api` |
| `/hubs/` | SignalR notifications hub | `api` |

One HTTPS origin is deliberate: the API auth cookies are `__Host-` cookies, so the browser
apps call the API same-origin (`/api`) and no CORS/token-in-storage is involved.

## Isolation & ports

Project `souqsharm`, private network `souqsharm-app` (172.30.77.0/24), named volumes
(`pgdata`, `apidata`, `caddydata`, `nuget`, plus `redisdata`/`seqdata` for the profiles).
Published on **127.0.0.1 only**: gateway 8443, API 5080 (direct, for debugging), PostgreSQL 5434.
Migrations run in the `migrate` service; the API starts only after they succeed.

Stop: `docker compose down` (data kept) · `docker compose down -v` (this project's data deleted).

## Optional profiles

```powershell
docker compose --profile scale up -d          # + Redis; set REDIS_CONNECTION=redis:6379 in .env, restart api
docker compose --profile observability up -d  # + Seq UI http://127.0.0.1:8081; set SEQ_URL=http://seq:5341
docker compose --profile tools run --rm tools test   # .NET SDK tooling (migrations/test/verify)
```

## Development scripts

`scripts/verify-local.ps1` is the full backend gate (migrations → tests → format/vuln).
`scripts/docker-app.ps1` runs backend-only. Web: `pnpm check` inside `SouqSharm-Web`.
Deploy ordering and limits: see the deploy checklist / `SouqSharm-Web/docs/04-local-runtime.md`.
