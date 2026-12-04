# Widget reuse and dashboard engine

| Upstream component | Legacy decision | Reason |
| --- | --- | --- |
| `assets/www/registry.js` registry lifecycle | Adapt metadata and `update` pattern | Existing modules use newer JS and native shell APIs |
| `widgets.json` and `templates.json` | Reference identifiers and concepts | Native layout/editor schema is not automatically safe to import |
| `SystemMonitor.Snapshot()` | Reuse through a minimized DTO | Already samples real platform data |
| Android/iOS bridge and native widget actions | Do not expose | Legacy is read-only and browser-only |
| `SessionMonitor.Snapshot()` | Evaluate aggregate-only projection | Session records may contain paths, names and other private data |
| Quota providers | Defer until provenance is trustworthy | Some fallback zeros are inferred rather than observed |

The initial registry is local to `LegacyWeb/app.js`; entries carry an ID, name, description, category, data source, size, enabled flag, view membership and update function. The existing centralized connection/polling controller owns the only recurring request; a widget does not create a timer or fetch. Each widget updates existing DOM nodes. CPU, RAM and reported download histories are bounded to 24 received samples and cleared when the session is lost. Overview and System are fixed views; Widgets lets the user enable or disable available cards locally. The preference contains only widget IDs and booleans, not credentials or session identifiers. A visual layout editor and imports are not implemented.

The System view displays the first reported GPU and up to 26 anonymized fixed volumes. CPU per-core usage and frequency, disk I/O and host power/battery are not supplied by the current safe projection and are not fabricated. RAM available and disk free are derived from rounded upstream values. Network rates are omitted when this tick lacks complete, comparable counters from successive readings; they are not used as a connectivity diagnostic. The monitor's existing native rate behavior remains unchanged. AI Agents offers only aggregate Codex and Claude observations, described in AI_INTEGRATIONS.md.

No custom HTML or executable widget payloads are supported. Widgets expose availability and error states; visibility is the only user configuration currently supported. This is an initial implementation, not a claim that the full requested engine or editor is complete.
