# @souqsharm/auth

Owns: the session store, `SessionProvider`, `PermissionGate`, `AreaGate`, `createAppRuntime`. Guards decide what to show; the API is the authority.
May import: `api-client`, `ui`. Must not import apps.
