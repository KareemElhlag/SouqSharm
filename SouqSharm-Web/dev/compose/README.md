# Local runtime (merged root stack)

One HTTPS origin, `https://localhost:8443`, from the repository-root `docker-compose.yml`
(project `souqsharm`): Next onboarding at `/`, staff dashboard at `/admin/`, merchant dashboard
at `/vendor/`, the .NET API at `/api/`, SignalR at `/hubs/`. Guide: `../../docs/04-local-runtime.md`.

One command from the repository root: `docker compose up -d --build --wait`
(after copying `.env.example` to `.env` and filling `ADMIN_*`).

Helpers here: `up.ps1` (prompts for the first admin when `.env` has none), `down.ps1`,
`check-ports.ps1`, `seed.ps1`, `capture-openapi.ps1`, `trust-ca.ps1` (optional, asks first),
`common.ps1`, and the gateway `Caddyfile`.
