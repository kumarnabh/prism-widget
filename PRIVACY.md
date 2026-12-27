# Privacy

Prism runs locally. There is no Prism server, analytics, crash upload or automatic update check.

| Component | Reads | Destination |
| --- | --- | --- |
| System metrics | Windows CPU, memory, GPU/VRAM, battery, frequency, drive and network counters | Widget memory and cached taskbar preview; local self-tests include sensor values |
| Optional resource consumers | Process names, PID/start time, current CPU and RAM | Secondary view only, in memory; no command lines, persistence or upload |
| Codex | Current CLI quota; local credential-file bytes only for an opaque history scope; historical quota events as stale fallback | Provider through its own CLI; no credential bytes persisted or sent by history code |
| Cursor / legacy Go | Existing local sign-in after opt-in | Credential to its own fixed HTTPS usage endpoint; quota cache and credential fingerprint locally |
| OpenCode Console | Existing Console integration after opt-in, exported in memory through the v2 CLI | Credentials transferred via stdin into a temporary private CLI database; provider-owned quota request; normalized quota and opaque fingerprint cached locally |
| Claude CLI | Authentication status and built-in usage panel | Claude manages its connection; normalized quota/account fingerprint cached locally |
| Optional GitHub | Explicit CLI reuse or an OS-stored credential; selected organization/repositories | Fixed GitHub REST API; typed values and validated repository names in private cache/details; opaque history scopes |
| Optional browser bridge | Claude organization list and quota | Organization choice in extension storage; only quota values to local native host |
| Optional status-line feed | Recognized numeric quota fields | Local quota cache; unknown fields/conversation contents discarded |
| History / estimates | Provider, opaque scope, window ID, capture/reset timestamps and remaining percentage | Local `data/usage-history-v2.json`, at most 30 days / 40,000 window samples; forecasts stay in memory |
| Update checker | Public GitHub release metadata and ZIP/checksum, on request | GitHub receives ordinary network metadata; verified downloads stay in `data/downloads` |
| Startup | Explicit opt-in per Windows user | Quoted local executable path under HKCU Run; no service or scheduled task |
| Diagnostics | Runtime versions, architecture, OS family, dependency/CLI availability | Screen; clipboard only when you choose Copy |

`data/` contains a dependency-readiness receipt (schema, requirements checksum and verification flag), consent, caches, fingerprints, clocks, reminder history, window/metric/language preferences, layout profiles, numeric usage history, downloaded updates and a dedicated Claude CLI workspace. Treat it as private. OpenCode Console checks temporarily import credentials into a private database under `data/` and remove that workspace on normal completion; abrupt termination may leave private temporary files. No credentials enter the quota cache or history. Claude may create files according to its own behavior. Self-tests create local screenshots and sensor reports; live-account tests may include quota in screenshots. Prism error logs contain exception class names rather than raw responses.

Prism submits no model prompts. Provider apps/CLIs retain responsibility for their own authentication/network policies. Cursor and Go reject redirects; the browser bridge is restricted to claude.ai. Setup contacts the configured Python package index and, only when no compatible Python is installed, downloads a pinned, SHA-256-verified Python package from nuget.org into `data/tools/python`; source builds contact NuGet. Interactive Setup offers OpenCode support; choosing it does not enable credential reuse. The optional OpenCode runtime installer downloads a pinned official GitHub release and verifies its SHA-256 before extraction; the runtime is not bundled in Prism releases.

## Control and removal

Disable Cursor/Go reuse in Connections to stop those adapters. Revoke sign-ins through the original provider app. Close/Exit Prism to stop its collection; hiding to the tray keeps it running. History recording can be disabled in Settings → Alerts; clear prior records in Usage history. History is pruned on load and while recording, so a closed or disabled installation can retain its existing file until reopened or cleared. Remove the optional extension to stop browser polling.

The browser installer registers `com.prism.widget` under these **current-user** keys:

```text
HKCU\Software\Google\Chrome\NativeMessagingHosts\com.prism.widget
HKCU\Software\Microsoft\Edge\NativeMessagingHosts\com.prism.widget
```

To uninstall the bridge, remove its extension and these two Prism-specific keys after checking they point to your installation's `native-host.json`. Do not remove other native hosts. Remove any Prism status-line command from Claude settings or restore your prior command. Removing the extracted installation, including `.venv` and `data`, erases Prism's local state. Prism installs no system service or scheduled task. Optional startup writes only the `PrismWidget` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Disable Start with Windows before removing/moving the installation. Prism will not overwrite another installation's startup value.

## Sharing

Diagnostics is designed to be shareable; review screenshots yourself. Never upload credential files, databases, environment files, browser cookies, CLI transcripts, `native-host.json` or `data/`. The manifest RSA key is public identity material. See SECURITY.md for private reporting.

## Capacity history (1.9)

`history-scope.keydata` is a random installation-local HMAC salt, not a provider credential. History stores only its derived opaque scopes. Codex credential-file changes and Cursor/Go credential fingerprint changes split histories; Claude uses its existing authentication-status fingerprint and verifies it again after collection. No account emails or organization IDs are added to history. Sources without a verified scope (including browser/status-line quota feeds) cannot produce burn forecasts. Credential renewal may conservatively split one account into multiple series. These hashes are pseudonymous, not anonymous; keep all `data/` private.

The original `usage-history.json` is retained during migration for rollback and legacy viewing; it may contain mixed-account service-level percentages. Clear history clears both files. Files with a newer history schema are left untouched. Forecasts and notification delivery state remain local; no prompts, identities or history are uploaded. The new notification-state file stores timestamps and opaque provider/window/reset keys. Normal per-user folder permissions apply; Prism does not promise protection against other software running as your Windows account.

## Provider ecosystem (2.1)

OpenRouter reuse is separately opt-in and disabled by default. After consent, Prism reads an existing OPENROUTER_API_KEY environment value and sends it only to `https://openrouter.ai/api/v1/key`, with redirects refused. No model requests, key creation, refresh or account mutations occur. Only numeric key credit allowance, capture time and opaque local scope are retained; key labels and account identities are discarded. This is not total account credit or token capacity.

The reviewed manifest is embedded package data, not an online plugin catalog. Every provider passes a bounded field allowlist. Availability diagnostics contain no credential value. Disabling collection cancels pending work; existing local quota history is retained. No new dependency, telemetry, remote control, startup registration or Prism service is added.

## Optional GitHub (2.3)

GitHub collection and credential reuse require explicit consent and are disabled by default. CLI reuse captures the active github.com token privately in a bounded child-process pipe; it is never forwarded to Prism stdout, process arguments, logs or diagnostics. Environment-token overrides are ignored. An optional fine-grained token can instead be entered through a masked control and stored only in Windows Credential Manager, under an installation-specific target. No raw token enters plaintext preferences or caches. Normal Windows account protections apply; another process running as you can access your Credential Manager entries.

Requests use only fixed, reviewed GET paths on `https://api.github.com`, with TLS and redirects refused. GitHub receives the credential and ordinary network metadata. Authenticated account metadata is read in memory to scope/verify collection; authenticated account metadata is discarded from readings. Validated repository names are shown only in private details and retained in the private cache; they never enter diagnostics or logs. The optional organization and explicit repository selections remain private in `data/github-connection.json`; do not share this file. `github-cache.json` stores normalized typed values, opaque scopes, original capture month/time and bounded retry state. `github-history.json` stores typed values and opaque scopes for up to 30 days / 40,000 samples. Local preferences include metric visibility/order/detail-only placement, targets and alert choices. Billing values and repository billing summaries are private, including their names and charges.

Disconnect removes Prism consent, the cached reading and this installation's saved token. It leaves provider-owned CLI sign-in and local history intact. Disconnect before moving or deleting an installation that uses a saved token: deleting its folder does not remove the separate Windows Credential Manager entry. Clear GitHub history separately in Details. Account/token/source changes split history conservatively. Shareable diagnostics contain no GitHub identity, repository names, tokens or billing values. GitHub details and history screenshots can reveal billing: review them before sharing. The offline test-only failure trace under `build/` can include local source paths and is never packaged. See [GitHub guide](docs/GITHUB.md).
