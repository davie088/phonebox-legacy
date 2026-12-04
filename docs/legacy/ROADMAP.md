# Roadmap

1. **Implemented, acceptance pending:** Opt-in backend, pairing, sessions and a restricted read-only API. Security and physical-device limitations are tracked in TESTING.md and SECURITY.md.
2. **P1-A/P1-B implemented, acceptance pending:** Widget registry, centralized polling and tablet dashboard with Overview, System, AI Agents and Widgets views. Physical validation of these changes is pending.
3. **P1-C partially implemented:** Real available system metrics are exposed through the reduced API. Per-core usage, processor frequency, storage I/O and power/battery details need suitable upstream sources; missing readings are not invented.
4. **P1-D partially implemented:** Codex and Claude session aggregates reuse the existing session monitor. Coverage and source freshness are unverified; provider quotas, costs and other integrations are unavailable without suitable authorized sources.
5. **Pending:** Complete regression follow-up, long-running performance measurements and physical validation before declaring support or stability.

Stabilization status: **Tested** on desktop Chromium and trusted loopback HTTPS; **In Progress** for regression follow-up and extended security/performance validation; **Pending** for Playwright WebKit and physical-device validation. The full suite has three Windows symlink privilege failures. See TESTING.md for counts and limitations.

The owner reports observing pairing, CPU/RAM display and rotation on the iPad mini 2 with the earlier MVP. Reconnection, session expiry, long-running operation, new dashboard views and expanded metrics remain unverified physically; the MVP is not declared stable on that evidence alone.

P2 and later remain proposals; no remote controls are authorized. Proposed release milestones are v0.1.0-alpha (MVP), v0.2.0-alpha (dashboard and system monitoring), v0.3.0-alpha (AI), v0.4.0-alpha (developer and streaming), v0.5.0-beta (studio and administration), and v1.0.0 after acceptance; these are not published releases. Preserve the existing uncommitted work before creating isolated feature branches; no branch changes or Git mutations are authorized implicitly.
