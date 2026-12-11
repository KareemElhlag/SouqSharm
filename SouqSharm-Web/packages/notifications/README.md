# @souqsharm/notifications

Owns: the realtime notifications client shared by the Admin and Vendor dashboards — the SignalR
connection to `/hubs/notifications`, reconnect with backoff, REST resync, the live unread count and
the new-notification banner. Authentication is the existing HttpOnly cookie session; no token is
read, stored, or put in a URL by the frontend.
May import: `api-client`, `ui`. Must not import apps.
