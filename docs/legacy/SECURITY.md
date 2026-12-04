# Security design

Status: initial implementation with automated component and loopback checks; independent security review and physical-device validation remain pending.

Use HTTPS with a trusted certificate, including appropriate subject alternative names. A locally trusted CA is the first approved option; protect its private key and distribute only its public certificate. Owner-provided certificates should be evaluated. Never install a trust anchor automatically or bypass TLS validation. Certificate issuance, renewal, revocation and iOS 12 trust must be validated on the target device.

Pairing requires owner authorization and a cryptographically random, expiring, single-use code with attempt limits. Browser sessions must be independent of native bearer tokens, revocable and expiring. Use Secure and HttpOnly cookies scoped to `/legacy/`, validate host and origin, restrict methods and rates, deny cross-origin access and protect state-changing requests against CSRF independently of SameSite. Review Safari 12 cookie behavior before selecting the attribute. Do not put credentials in JavaScript storage or persistent URLs.

The current implementation uses Strict on modern clients and omits SameSite for identified iOS 12 user agents due to a WebKit local-domain issue; exact Origin plus a non-simple request header protect POST independently. It uses a 12-hour in-memory session limit of 16 and 120 requests per IP per minute. Restart revokes all sessions. It uses no CORS headers. Session IDs are not sent to the original endpoints. SameSite behavior on the target device is not yet validated. The owner-only administration relies on the existing loopback RequestGate; local processes with the user's permissions are in its trust boundary.

Generated private PFX files are not password-protected. Provisioning requires a new owner-controlled directory, creates explicit protected owner-only Windows ACLs or Unix 0700/0600 modes, rejects known OneDrive/Git ancestors and refuses existing filenames. Windows startup checks the owner and protected ACL of the configured PFX. These checks cannot identify every synchronized or remote folder, do not prevent a same-user synchronization client from copying a key, and do not eliminate a path replacement race if the parent directory is writable by an attacker. Use a private local parent and do not sync or share either PFX. On Unix the file-mode check does not establish file ownership. No CA revocation list or automatic renewal exists; replace the CA and server certificate and remove the old trust anchor from every client if compromised.

Independent reviews found the initial permissive inherited ACL/overwrite and administrative blind-POST risks; the implementation was hardened and reviewed again. A second OS account was not available to verify effective access. The bounded per-IP rate table can still be filled by distributed LAN clients, causing temporary denial of service.

Legacy's port is probed before Kestrel starts; another process could still claim it between that probe and the bind. An invalid or already-occupied Legacy port is otherwise reported on local status without intentionally opening the Legacy listener. Settings and listener changes require restart.

Treat iOS 12 as a legacy platform with residual security risk. Keep the service off the public Internet and expose only a minimized read-only contract.
