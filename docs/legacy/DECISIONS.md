# Architecture decisions

The initial implementation follows these decisions; independent security reviews were completed with documented limitations, and physical-device acceptance remains pending.

1. **Independent web client:** isolate Safari 12 adaptations from Android and iOS assets while evaluating reuse of contracts and identifiers.
2. **Integrated agent:** host Legacy in the existing agent to avoid another service; default off.
3. **Minimum browser:** Safari/iOS 12; verify on real hardware.
4. **Authentication:** owner-authorized one-time pairing and separate revocable browser sessions; do not expose native tokens.
5. **TLS:** trusted local CA first, with owner-supplied certificates evaluated; no HTTP fallback or disabled verification.
6. **API:** versioned, minimized read-only DTO based on real monitor snapshots, independent of privileged endpoints.
7. **Polling:** start with bounded, non-overlapping polling and backoff; measure before changing transport.
8. **Upstream:** retain original components and attribution, isolate Legacy changes and synchronize only with explicit authorization.
9. **P1 dashboard:** adapt registry concepts rather than loading native widget code or accepting arbitrary markup. Share one bounded polling loop; persist only non-sensitive local presentation preferences. The fixed views do not implement the proposed dashboard editor.
10. **P1 readings:** expose a limited versioned projection of the existing monitor. A network rate is unavailable unless consecutive counter sets are complete and comparable; the upstream native rate calculation is retained. Sensor and AI source timestamps are not guaranteed by the system sample timestamp.
11. **P1 AI:** expose only counts from the existing session monitor, on request from an authenticated Legacy session. The monitor cannot establish provider coverage or freshness, so counts must not be presented as verified active processes, quotas or costs. Individual session data stays local.
