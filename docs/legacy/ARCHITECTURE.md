# Legacy architecture

Status: initial implementation reviewed independently; physical-device acceptance remains pending.

The agent will host an independent browser client and a restricted, versioned API beneath `/legacy/`. The existing native transport and administrative editor remain separate. Legacy must be disabled by default. The service reads the existing SystemMonitor snapshot and returns a minimal DTO, not the aggregate native `/api/state` response.

The dedicated Kestrel HTTPS listener serves `/legacy/`, `POST /legacy/pair`, `GET /legacy/api/v1/state`, `GET /legacy/api/v1/health`, `GET /legacy/api/v1/session` and `POST /legacy/api/v1/session/revoke`. It handles all requests on that port itself and never forwards them to the native APIs. The local administrative port provides `GET /api/legacy/status`, `POST /api/legacy/pair/start`, `GET /api/legacy/sessions`, `POST /api/legacy/sessions/{id}/revoke` and `POST /api/legacy/sessions/revoke` (all). The listed ID is independent of the secret cookie. Configuration is read at startup; restart after changing it.

`state` returns `machine`, `os`, nullable `cpuPercent`, `ramUsedGiB`, `ramTotalGiB`, `ramPercent`, `uptimeSeconds` and `capturedAt` (UTC ISO 8601). It also includes nullable `cpuModel`, `cpuTemperatureC`, `ramAvailableGiB`, `networkDownBytesPerSecond`, `networkUpBytesPerSecond`, and bounded arrays `gpus` and `disks`. GPU entries contain model, utilization percent, temperature C, VRAM GiB, clock MHz and power W where available; volume entries contain used, total and available GiB without volume names. Arrays are limited to 8 GPUs and 26 volumes. Memory uses GiB, CPU and RAM percentages are 0–100, uptime is seconds. Missing readings are null. RAM and disk available values are differences of upstream rounded values. Network values are null without comparable counters on the current tick; their values are not connectivity status. Unauthenticated requests return 401, forbidden origin/host or rate violations return 403, unsupported methods 405 and unknown authenticated paths 404. Pair failures return 403 and a full session store returns 429.

The frontend uses centralized polling without overlapping requests, backs off on failure and suspends work while hidden.

The P1 client uses a local widget registry and fixed Overview, System and AI Agents views. It updates existing nodes with one polling loop; it requests the aggregate-only AI extension only in the AI view. Widget visibility and theme are non-sensitive local preferences. See WIDGETS.md and AI_INTEGRATIONS.md for scope and limitations.
