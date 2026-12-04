# Read-only AI observations

Status: initial Codex and Claude aggregate projection; automated and browser testing required for each change. Physical iPad validation is pending.

When the user opens AI Agents, the client requests `GET /legacy/api/v1/state?includeAi=1`. The authenticated response adds `ai` with `source: "session-monitor"`, `semantics: "recent-observed"`, `coverage: "unverified"` and two provider entries (`codex`, `claude`). Each entry has aggregate counts `recentSessions`, `reportedBusy`, `reportedWaiting`, `reportedIdle` and `other`. Without the query, `ai` is omitted. The query is an opt-in request for data, not a separate device permission; all paired read-only sessions can request it.

The projection reads the existing `SessionMonitor.Snapshot()`; it does not install hooks, trigger new provider queries or enable an integration. Counts mean records present in that snapshot, not installed providers or confirmed active processes. The monitor may be starting, unable to read a source or use inferred states. Zero means zero records observed in that snapshot, not proof of no session or available quota. The interface states this limitation.

No session IDs, titles, projects, paths, prompts, conversations, models, tokens or credentials cross this boundary. Quota values, spend and reset times are omitted because upstream providers do not expose equivalent, reliably attributed values and some fallback values can be inferred. Gemini CLI and Copilot availability is not inferred. No remote commands or approval controls are included.
