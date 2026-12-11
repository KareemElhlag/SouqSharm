# @souqsharm/api-client

Owns: the transport (CSRF, refresh, errors). The generated client from the pinned OpenAPI snapshot will be added beside it in `src/generated/` and never edited by hand.
Must not import: apps, `ui` or `auth`. Only this package calls `fetch`.
