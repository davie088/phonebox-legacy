# Architecture decisions

The initial implementation follows these decisions; independent security review and physical-device validation are pending.

1. **Independent web client:** isolate Safari 12 adaptations from Android and iOS assets while evaluating reuse of contracts and identifiers.
2. **Integrated agent:** host Legacy in the existing agent to avoid another service; default off.
3. **Minimum browser:** Safari/iOS 12; verify on real hardware.
4. **Authentication:** owner-authorized one-time pairing and separate revocable browser sessions; do not expose native tokens.
5. **TLS:** trusted local CA first, with owner-supplied certificates evaluated; no HTTP fallback or disabled verification.
6. **API:** versioned, minimized read-only DTO based on real monitor snapshots, independent of privileged endpoints.
7. **Polling:** start with bounded, non-overlapping polling and backoff; measure before changing transport.
8. **Upstream:** retain original components and attribution, isolate Legacy changes and synchronize only with explicit authorization.
