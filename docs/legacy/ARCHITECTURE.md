# Legacy architecture

Status: initial implementation; security review and physical-device validation pending.

The agent will host an independent browser client and a restricted, versioned API beneath `/legacy/`. The existing native transport and administrative editor remain separate. Legacy must be disabled by default. The service reads the existing SystemMonitor snapshot and returns a minimal DTO, not the aggregate native `/api/state` response.

The dedicated Kestrel HTTPS listener serves `/legacy/`, `POST /legacy/pair`, `GET /legacy/api/v1/state`, `GET /legacy/api/v1/health`, `GET /legacy/api/v1/session` and `POST /legacy/api/v1/session/revoke`. It handles all requests on that port itself and never forwards them to the native APIs. The local administrative port provides `GET /api/legacy/status`, `POST /api/legacy/pair/start`, `GET /api/legacy/sessions`, `POST /api/legacy/sessions/{id}/revoke` and `POST /api/legacy/sessions/revoke` (all). The listed ID is independent of the secret cookie. Configuration is read at startup; restart after changing it.

`state` returns `machine`, `os`, nullable `cpuPercent`, `ramUsedGiB`, `ramTotalGiB`, `ramPercent`, `uptimeSeconds` and `capturedAt` (UTC ISO 8601). Memory uses GiB, CPU and RAM percentages are 0–100, uptime is seconds. Missing readings are null. The monitor rounds memory to 0.1 GiB before this API computes the percentage. Unauthenticated requests return 401, forbidden origin/host or rate violations return 403, unsupported methods 405 and unknown authenticated paths 404. Pair failures return 403 and a full session store returns 429.

The initial frontend is a local, lightweight bootstrap page. Polling is preferred for the first release; avoid overlapping requests, back off on failure and suspend or reduce work while hidden. The full dashboard is a later phase.
