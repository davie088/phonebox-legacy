# First iPad mini 2 test (iOS 12.5.x)

This is a test procedure, not a claim of iOS 12 support. The certificate trust and screen-home steps must be checked on the physical device. Use a trusted private network, not the public Internet. Legacy is read-only and disabled by default. The agent and the tablet must stay powered on.

## 1. Build and identify the address

From the repository root in PowerShell:

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' build agent\PhoneBox.Agent -f net10.0-windows10.0.19041.0
Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notlike '127.*' } | Select-Object InterfaceAlias,IPAddress
```

Choose the computer's Wi-Fi/LAN address, not a VPN or virtual adapter. Reserve that address in the router or otherwise use a stable address. The same address must be used for the certificate SAN, `host`, `bindAddress` and browser URL. For example, the following uses `192.168.1.100`; replace every occurrence with the actual address. The current listener accepts an IPv4 bind address; changes require an agent restart.

## 2. Create a local CA and configuration

Use a new directory under a private local profile folder, outside OneDrive, the repository and shared directories. The command refuses an existing target. The private PFX files are unencrypted and accessible to the current Windows user; administrators or other processes with equivalent rights are also within the trust boundary. The generated Windows directory and files have protected owner-only ACLs. Do not back up or synchronize private keys to a shared service.

```powershell
$legacyIp = '192.168.1.100'
$legacyCertDir = Join-Path $env:LOCALAPPDATA 'PhoneBoxLegacy-certs'
$legacyConfig = Join-Path $env:LOCALAPPDATA 'PhoneBoxLegacy-test-config.json'
& 'C:\Program Files\dotnet\dotnet.exe' agent\PhoneBox.Agent\bin\Debug\net10.0-windows10.0.19041.0\PhoneBoxAgent.dll --legacy-create-cert $legacyIp $legacyCertDir
$legacyJson = @{ legacy = @{ enabled = $true; host = $legacyIp; bindAddress = $legacyIp; port = 8767; certificatePath = (Join-Path $legacyCertDir 'legacy-server.pfx') }; updates = @{ auto = $false }; deviceSerial = 'legacy-test-no-device' } } | ConvertTo-Json -Depth 5
New-Item -ItemType File -Path $legacyConfig -Value $legacyJson
Get-FileHash -Algorithm SHA256 (Join-Path $legacyCertDir 'legacy-ca.cer')
```

`New-Item` refuses an existing file unless forced: preserve an existing config instead of overwriting it. Verify errors before continuing. `legacy-ca.cer` is the **only** file to transfer; the CA and server PFX files contain private keys and must remain on the host. A pre-existing owner-supplied unencrypted PFX must also have a protected owner-only ACL and an appropriate SAN.

## 3. Trust the public CA on the iPad

Transfer `legacy-ca.cer` through a trusted channel and verify its SHA-256 fingerprint by an independent channel. Open the certificate on the iPad and follow the iOS profile installation prompts. Then manually enable full trust in **Settings > General > About > Certificate Trust Settings** for the matching CA. Apple explains the trust step in [Trust manually installed certificate profiles](https://support.apple.com/en-us/102390). Do not accept an unexpected fingerprint or bypass a TLS warning. Names and menus may differ on iOS 12; verify on the device.

## 4. Start and pair

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' run --project agent\PhoneBox.Agent -f net10.0-windows10.0.19041.0 -- --config $legacyConfig --port 18765
```

Keep that window open. From another local PowerShell window:

```powershell
$admin = 'http://127.0.0.1:18765'
$headers = @{ 'X-PhoneBox-Legacy-Admin' = '1' }
Invoke-RestMethod "$admin/api/legacy/status"
Invoke-RestMethod -Method Post -Headers $headers "$admin/api/legacy/pair/start"
```

Read `url` from status. For the example it is `https://192.168.1.100:8767/legacy/`. Open it in Safari on the iPad and enter the one-time code. CPU and memory should appear after a sample is available. Never put the code or either private PFX into a URL or a screenshot. If status reports an error, check the address, port, private PFX ACL and certificate expiry, then restart.

If the host firewall blocks the connection, ask the owner/administrator to approve a narrowly scoped inbound rule first. An example, only after approval, is `New-NetFirewallRule -DisplayName 'PhoneBox Legacy private' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 8767 -Profile Private -RemoteAddress LocalSubnet`. Restrict the remote address more tightly where practical. No rule is created automatically. Remove that exact rule when no longer required.

## 5. Exercise and clean up

Rotate the iPad in both directions, check that the numbers update, disconnect and restore Wi-Fi, and check reconnection. Use Safari's Share > Add to Home Screen if desired; appearance and standalone behavior must be verified on iOS 12. Guided Access is optional: enable it in Accessibility settings and use the Home-button shortcut to start/end it; consult [Apple's Guided Access instructions](https://support.apple.com/en-us/111795) and verify the older-device steps.

Sign out on the panel. To inspect or revoke sessions locally:

```powershell
Invoke-RestMethod "$admin/api/legacy/sessions"
Invoke-RestMethod -Method Post -Headers $headers "$admin/api/legacy/sessions/revoke"
```

To disable Legacy, set `legacy.enabled` to `false` in the test configuration and restart. Restarting also revokes all in-memory sessions. Remove the installed certificate/profile from the iPad in Settings > General > Profiles (the exact label may vary), and remove any approved firewall rule. Remove the test CA trust from every other device where it was installed. Protect or securely dispose of the private CA and server files after the test according to your backup policy.

For renewal or a suspected key exposure, stop Legacy, provision a new directory and CA with the same host SAN, update `certificatePath`, restart, and manually replace the trust anchor on each client. Remove the old trusted CA and revoke all browser sessions. There is no automatic certificate renewal or CA revocation list. A stolen CA private key can impersonate any server trusted through that CA until its trust is removed.
