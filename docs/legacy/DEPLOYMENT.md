# Deployment

The initial service is opt-in and requires a restart after changing settings. Generate material in a new directory below an owner-controlled private parent, outside the repository and synchronized folders. On Windows the generated PFX files have explicit protected owner-only ACLs. Use a stable LAN IPv4 address in place of the example and reserve it on the network; `127.0.0.1` is suitable only for a test on the host. See [IPAD_MINI_2_SETUP.md](IPAD_MINI_2_SETUP.md) for a detailed procedure.

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' build agent\PhoneBox.Agent -f net10.0-windows10.0.19041.0
& 'C:\Program Files\dotnet\dotnet.exe' agent\PhoneBox.Agent\bin\Debug\net10.0-windows10.0.19041.0\PhoneBoxAgent.dll --legacy-create-cert 127.0.0.1 "$env:LOCALAPPDATA\PhoneBoxLegacy-certs"
```

The command creates `legacy-ca.pfx` and `legacy-server.pfx` (private) and `legacy-ca.cer` (public). Manually add this `legacy` object to an isolated agent configuration, with the actual absolute server PFX path, host, bind address and port:

```json
{"legacy":{"enabled":true,"host":"127.0.0.1","bindAddress":"127.0.0.1","port":8767,"certificatePath":"C:\\Users\\YOUR_USER\\AppData\\Local\\PhoneBoxLegacy-certs\\legacy-server.pfx"}}
```

Start with `dotnet run --project agent/PhoneBox.Agent -f net10.0-windows10.0.19041.0 -- --config C:\path\to\config.json --port 18765` (use the absolute dotnet path if it is not in the current PATH). Do not run alongside an agent using the same devices or settings. In a local PowerShell window, query `Invoke-RestMethod http://127.0.0.1:18765/api/legacy/status` and generate a code with `Invoke-RestMethod -Method Post -Headers @{'X-PhoneBox-Legacy-Admin'='1'} http://127.0.0.1:18765/api/legacy/pair/start`. Open the returned HTTPS URL and enter the code. `GET /api/legacy/sessions` lists non-secret session IDs and expiry; `POST /api/legacy/sessions/{id}/revoke` revokes one, and `POST /api/legacy/sessions/revoke` revokes all. Both POST operations require the same administrative header. Keep the local administrative port private.

Install only `legacy-ca.cer` in the Windows current user's trusted root store using the certificate import UI after verifying its fingerprint. On iOS 12 transfer only that public certificate through a trusted channel, install its profile in Settings, then enable full trust for it under Settings > General > About > Certificate Trust Settings. Verify the exact flow on the device. Never install a root automatically or share either PFX. Replace certificates in a new directory and remove old trust anchors when rotating; automatic renewal and revocation are not implemented. Owner-provided unencrypted PFX certificates may be configured; the certificate must contain a private key and match the host SAN. Trust and hostname validation remain the browser's responsibility.

For development, follow `docs/DEVELOPMENT.md` and install the .NET 10 SDK using Microsoft's official Windows instructions. Do not expose the existing loopback editor to the network.

## Updating an existing test installation

Stop the existing agent using its original console or service manager, then build and start it using the same configuration and port as before. Preserve the existing certificate directory and public CA trust; there is no need to issue a new CA if the address and certificate remain valid. Restarting clears in-memory Legacy sessions, so generate a new pairing code locally and pair again. Check local status before opening the returned HTTPS URL. A build in a separate output directory does not update a running agent.
