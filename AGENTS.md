# PhoneBox Legacy development instructions

- Preserve upstream functionality, licensing, attribution and existing user changes. Keep Legacy separate from native clients.
- Target Safari and iOS 12 initially; do not claim device compatibility without physical testing.
- Legacy is opt-in, read-only by default, and must never expose native client credentials or privileged agent APIs.
- Require trusted TLS, explicit pairing, revocable sessions, input validation and independent CSRF protection. Never add an HTTP fallback for protected data.
- Use real agent data; represent unavailable metrics honestly. Avoid unnecessary dependencies and background work.
- Write source, technical comments and repository documentation in English; communicate with the owner in Spanish.
- Make small reversible changes and run relevant security and regression tests. Do not commit, push, merge, rebase or publish without owner authorization.
