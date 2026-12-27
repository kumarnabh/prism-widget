# Troubleshooting

Use **⋯ → Diagnostics** first. For issues, include Prism/Windows versions, display scale, reproduction and the diagnostics report.

| Symptom | Check |
| --- | --- |
| Finish setup window | Run Setup from this window or double-click Setup.cmd in the extracted folder. A missing/stale readiness receipt or local Python environment requires setup; copying a virtual environment is unsupported. |
| Python not found | Use Prism 2.4.2 or later: Setup adds a private Python when none is compatible. In 2.4.1 and earlier, install 64-bit Python 3.14 with launcher; 3.15 and later are not supported. |
| Python could not be downloaded | Allow `api.nuget.org` through your proxy or firewall and rerun Setup, or install 64-bit Python 3.14 with launcher. |
| Terminal dependency error, or Claude says terminal libraries are missing | Run Setup.cmd in the Prism folder, then refresh. Never copy `.venv` or `vendor` from another machine/Python version. |
| Access denied | Extract into a writable folder; close Prism before replacing binaries. Avoid Program Files/read-only shares. |
| Missing .NET | Release ZIP includes .NET. Source builds need the .NET 8 SDK. |
| GPU/disk rate is a dash | Wait for two sensor captures (about six seconds). Drivers/counters may not expose data; unsupported is never zero. See docs/SYSTEM-METRICS.md. |
| GPU metric missing | Enable GPU in Settings → Metrics or load System capacity profile. Existing visibility settings are preserved. |
| AI card disappeared | Active-AI filtering needs valid quota windows; turn it off in Settings → Metrics to see disconnected sources. It does not verify paid entitlement. |
| Empty widget | Choose metrics in Settings (Ctrl+,); Hide all is supported and does not remove controls. |
| Want taskbar instead of tray | Use ⋯ → Minimize to taskbar, or turn off Minimize to tray in General. Hover the taskbar button for live bars. Taskbar ribbon stays visible above the work-area edge. |
| Unknown publisher | Binaries are unsigned. Review source/checksum before running; do not disable Windows security globally. |
| Quota is a dash | No valid window returned. Check sign-in, tooltip and Connections. Unknown means neither zero nor full. |
| Codex stale | Active-account verification failed; historical data is unverified and cannot trigger alerts. Check CLI sign-in. |
| Cursor unavailable | Use an individual plan, sign in again, enable reuse and refresh. Prism does not renew credentials. |
| Go 403/unavailable with a working Console sign-in | Run Setup.cmd and accept OpenCode support; enable existing-sign-in reuse and refresh. Your global v1 CLI is preserved. |
| OpenCode Console needs sign-in | Use `.\data\tools\opencode-v2\2.2.2\opencode.exe auth login opencode`, then refresh. Do not paste credentials into Prism. |
| Console connected, Go quota unknown | Go allowance requires entitlement. Free-model limits and Console spending budgets are not Go quota; Prism leaves them unknown. |
| Claude needs setup | Finish first-run setup and subscription login through Connect Claude CLI.cmd. API-key auth is not a subscription. |
| Claude numbers, no reminder | CLI lacks reset timestamps. Browser/feed readings can qualify if they provide a current reset. |
| Browser account selection stuck | Select a current account explicitly in the popup, including after a saved account was removed. |
| Native host unavailable | Run Setup and Install Claude Browser Sync.cmd in the current folder, then reload the unpacked extension. |
| No reset alert | Needs running widget (visible or in tray), enabled reminders, fresh data, known reset in range, >10% left and a not-yet-notified reset. Preview only tests appearance. |
| No tray notification | Check Windows notifications/Do Not Disturb and Settings → General → Enable system tray. The widget must remain running. |
| Startup conflict | Disable Start with Windows in the old Prism installation first; registrations for another installation are preserved. |
| No capacity estimate | Enable local history and estimates, then collect at least six fresh scoped samples over 30 minutes. Account/token changes, gaps, corrections and rolling replenishment restart or suppress the estimate. Browser/feed sources have no verified account scope. |
| No predictive alert | Off by default; requires stable estimates on two captures five minutes apart, known reset, projected exhaustion at least 15 minutes early, and available notification delivery. Existing cooldown/deduplication may suppress it. |
| Empty history | Fresh provider readings are needed while recording is enabled. Data is not backfilled. |
| Update failed | Check connectivity to GitHub. Transfers time out after three minutes. A conflicting existing ZIP is preserved; move it before retrying. Never run a checksum-mismatched download. |
| Hidden metric still alerts | Visibility controls the layout, not collection or alerts. Configure alerts separately. |
| Clock one hour different | Regional Eastern/Pacific follow daylight saving, unlike fixed EST/PST. Verify selected zone and Windows timezone data. |
| RAM rises again | Normal when apps reload trimmed pages. This does not fix leaks. |
| Window off-screen | Close Prism and rename `data/window.json` to a backup, then reopen. |

Provider interface changes may require adapter updates. Describe failures with synthetic structures, never live tokens, databases, transcripts or data folders. Physical mixed-DPI transitions and Windows ARM64 are not validated; the release targets x64.

## 2.1 connections and rendering

If selecting GPU removed the full glass view in 2.0, upgrade and choose More → restore details (or Ctrl+M); expanded mode now keeps hardware metrics. Very short layouts still use the compact grid. Fit height removes unused vertical space.

Connections shows disabled, waiting, current and stale states per provider, with source, refresh schedule and last successful capture. Disable stops collection; hiding a metric alone does not. A slow source no longer suppresses other results.

OpenRouter requires both provider enablement and separate environment-key consent. It never asks for pasted keys. Restart Prism after changing the inherited environment. An unlimited key has no finite percentage; an unknown reset is expected because the endpoint reports cadence, not an exact timestamp. Check the provider key settings if the quota is unknown. No live-account OpenRouter qualification is required for CI; adapter tests use documented synthetic fixtures.
