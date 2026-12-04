# Roadmap

1. **In Progress:** Define the security boundary, TLS provisioning and API contract.
2. **In Progress:** Prepare documentation, toolchain and baseline tests.
3. **In Progress:** Opt-in backend, pairing, sessions, read-only metrics and bootstrap page implemented. Trusted HTTPS smoke and Chromium flow tested; remaining regression, independent security limitations and physical-device checks are tracked in TESTING.md and SECURITY.md.
4. **Pending:** Build the tablet dashboard after the backend is stable.
5. **Pending:** Validate on iPad mini 2, measure performance and address defects before declaring support.

Stabilization status: **Tested** on desktop Chromium and trusted loopback HTTPS; **In Progress** for regression follow-up and extended security/performance validation; **Pending** for Playwright WebKit and physical-device validation. The full suite has three Windows symlink privilege failures. See TESTING.md for counts and limitations.

GPU, AI integrations, remote controls and other P1/P2 features are outside the current stage.
