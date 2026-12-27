# Change log

## 2.4.2 - Setup without a Python install

- Setup no longer stops when Windows has no compatible Python. It downloads the Python Software Foundation's x64 Python 3.14.11 package from nuget.org, verifies its SHA-256, and keeps it inside the Prism folder. There is no installer, administrator prompt, PATH or registry change.
- An installed 64-bit Python 3.11–3.14 is still used first. Setup now finds it even when a newer, unsupported version such as 3.15 is also installed.
- Running Setup again repairs a local environment whose original Python was removed.

## 2.4.1 - Visual polish, snooze and steadier history

Visual polish
- The tray view shows each provider as a tile with a status dot, its value in the provider's colour, and its state and reset time. Capacity & resets and Show Prism now sit side by side.
- The history chart has evenly spaced time labels that adapt to width, labels reset lines, marks the latest reading, highlights the hovered point, and labels the projected value at reset.
- Checkable menu items, such as Keep on top in the tray menu, now show a check mark.
- In Settings → General, the two taskbar buttons share one row, with spacing before the next field.

Features
- Reset reminders have a **Snooze 10 min** button. A snoozed reminder returns once and never at or after the reset itself.
- An opt-in **Check for updates daily** setting in Settings → Updates asks GitHub for the latest release at most once a day, or retries after three hours if a check fails. It shows a notice that opens the release notes. Nothing is downloaded or installed automatically. It is off by default.

Fixes
- Codex and OpenCode history no longer splits when tokens refresh. The history scope now comes from stable account fields: account and user IDs, or JWT subject claims. Different accounts still get separate series. A token refresh during collection is no longer mistaken for a sign-in change. If no stable field exists, the previous whole-credential behaviour remains. Existing Codex and OpenCode histories start one new series after upgrading.
- Reset-reminder state is saved with the same flushed, atomic writer as settings.

## 2.4.0 - Faster access, steadier data

Features and UI
- Global hotkey **Ctrl+Alt+P** shows or hides Prism from anywhere. If another app owns it, Settings says so.
- Richer tray: the tooltip shows provider percentages and CPU/RAM. Middle-click refreshes. The right-click menu lists every provider with value and reset, plus Show/Hide, Refresh, Keep on top, Capacity, System capacity, History, Free RAM, Connections, Settings and Exit. Tray views open next to the cursor, and the icon is sized for the current DPI.
- Right-click any provider card or tile for Refresh, Connection, Usage history, Copy details or Hide from dashboard.
- Usage history: hover a point to read its exact value and time, export CSV (formula-safe, UTF-8), honor the 12/24-hour setting, and browse the last known account while a provider is offline.
- Reset reminders pause while hovered and open Capacity & resets when clicked.
- Updates tab: download progress bar, release notes link, SHA-256 of the downloaded file, Show downloaded file, and separate messages for a timed-out check and a stalled download.
- Cards show "Checking…" while a refresh runs. "Not connected", "Last reported" and the new strings are translated into Hindi, Spanish and French.

Reliability fixes
- A failed refresh no longer blanks a card that already has data. The last reading stays, marked as failed, and cancelled refreshes stay silent.
- Changing one provider's connection or interval reschedules only that provider. Before, it restarted every collector.
- History writes are debounced off the UI thread and flushed on exit. History is now tiered: 5-minute detail for 48 hours, hourly to 30 days, capped at 40,000 entries.
- A corrupt settings or history file is kept as `.corrupt` instead of being silently overwritten. JSON saves are flushed to disk before the atomic move.
- Window position is saved when closing, not after the window is gone.
- Time-zone and clock changes refresh the clocks and countdowns immediately.
- GitHub: a network failure on the identity call keeps the last reading as Stale instead of Error. The credential target is now always the same in Python and C#, so a stored token is found reliably. Broken HTTP responses are treated as network errors.
- GitHub forecasts tolerate one delayed refresh, but still need regular sampling and the latest unbroken stretch.
- Capacity forecasts accept whole-percent steps on slowly used windows instead of calling them irregular.
- Claude feed: a payload without limits no longer replaces the last good reading. Paths are matched case-insensitively.
- Codex: the CLI process tree is killed on timeout, so `node` children no longer leak.
- OpenCode: stale private sign-in folders are cleaned up, and cache writes leave no temp files behind.
- Claude CLI output is decoded as UTF-8, and worker stderr is drained without failing past 16 KB.
- An empty history salt left by an interrupted write is repaired. The salt is published atomically.
- Validate a GitHub token's length and characters before storing it.
- The release ZIP now stores standard `/` folder paths, so every unzip tool keeps the folder layout. Package verification rejects backslash paths.

## 2.3.3 - Easier provider setup

- Connect OpenCode installs or verifies the private runtime and opens one-time standalone sign-in; no persistent command window is required.
- Personal GitHub billing setup opens a prefilled read-only token form without requiring GitHub CLI.
- Add an account usage metric preset and direct billing settings link; clarify storage units and local budget alerts.


## 2.3.2 — Visible provider connection states

- Compact and expanded cards show Connect, No access, Waiting or Retry when no reading exists.
- Restore the Claude status-line connection button, recognize its pending first response, and explain when Claude's CLI returns activity statistics without plan limits.
- Entering a GitHub credential automatically selects secure credential mode; saving cannot silently discard it while CLI mode is selected.
- Preserve unavailable readings, account billing permissions and genuine zero values; activity percentages are never interpreted as quota.

## 2.3.1 — Account Actions storage

- Add account-wide monthly Actions storage accrual in GB-hours, separate from current selected-repository artifact and cache bytes.
- Clarify that reported Actions minutes cover the connected billing account across its repositories and are independent of selected repository filters.

## 2.3.0 — GitHub monitoring and selectable glass

- Optional, read-only GitHub.com provider with explicit CLI reuse or an installation-specific Windows Credential Manager token; personal and explicitly selected organization billing remain separate.
- Independently selectable/orderable typed metrics for Actions compute/minutes/workflows/artifacts/cache, Packages, Codespaces, Git LFS, metered USD spending and repository-attributed billing. Missing permissions/unsupported units/unknown allowances never become zero.
- Detail-only placement, profile persistence, independent 30-minute scheduling, bounded GET-only transport, account isolation, safe backoff and source/month/freshness labels.
- Local typed 30-day history, cautious low-confidence spending/target estimates and opt-in per-metric local-target alerts with persistent deduplication.
- Refined header with an integrated vector prism mark and “Prism” wordmark. Select Aurora, Ocean, Dusk or neutral Clear glass in Settings; themes are remembered in profiles.
- Offline GitHub fixtures, boundary/permission/account/pagination tests and 96 additional metric/theme/font layout cases. Dense layouts use measured minimum heights across Windows font variants. See docs/GITHUB.md for API availability, reporting delays and manual qualification limits.

## 2.2.0 — Premium glass interface

- New app-wide dark glass theme: settings tabs are pills, and checkboxes, dropdowns, text fields, sliders, lists, menus, tooltips and scrollbars match the widget instead of stock light Windows controls.
- Refined widget surface: deeper gradient glass with a top sheen, gradient edge, softer shadow, glossy meters, glowing usage rings, a drawn resize grip and tabular figures so live numbers do not shimmer.
- Buttons gain hover, pressed, focus and disabled states. Primary actions (Save, Free selected RAM, Run Setup) use the accent gradient. Dialog actions are spaced and content-width rather than full-width bars.
- Expanded dashboards anchor the status line to the bottom edge instead of leaving empty glass below the cards; Fit to content still shrinks to the cards.
- Low-quota, capacity and reset alerts use the same styled, dismissible card as the reminder preview.

### Fixes

- Quota bars now redraw when only their colour changes (for example when a provider crosses the 25% or 10% threshold).
- Provider cards return to their original border after hover instead of a dimmer one.
- A malformed line in Codex local telemetry no longer discards older valid readings in the offline fallback.
- Setup error messages no longer show garbled characters under Windows PowerShell 5.1.
- Free RAM releases the process handles it opens while listing and trimming apps.

## 2.1.5 — Guided first-run setup

- Opening Prism before setup now shows a setup window instead of running account collectors with missing dependencies. A verified receipt follows the current pinned requirements.
- Setup verifies terminal-library imports and offers OpenCode Console support in the same flow. Connections provides a setup shortcut. Account consent remains separate.
- Missing OpenCode v2 now gives setup guidance instead of a misleading legacy-key sign-in error; valid legacy Go-key quota still works.
- Re-running the OpenCode installer verifies the pinned binary without redownloading it. Unknown existing binaries are preserved; downloads and extraction are checksum-verified.

## 2.1.4 — OpenCode Console connection

- Read Go allowance through OpenCode v2's Console usage API using the existing Console sign-in. The old Go API-key path remains available when v2 is absent.
- Add an optional checksum-verified private v2.2.2 runtime installer without changing the global OpenCode CLI.
- Keep credentials in memory during export and stdin transfer into a temporary private CLI database, removed after the check. No model prompt is sent. Only normalized quota and opaque account scopes enter caches/history.
- Validate quota/reset fields, recheck the source sign-in after collection, isolate account caches, and bound output/timeouts with child-process cleanup.

## 2.1.3 — Clear message when terminal libraries are missing

- If Setup has not installed the Python terminal libraries, Claude now says so ("Run Setup.cmd in the Prism folder") instead of the generic "terminal could not be read".
- That setup problem is no longer cached for five minutes, so Claude recovers on the next refresh once Setup has run.

## 2.1.2 — Claude usage tracking fix

- Claude `/usage` always failed ("rejected its startup options"): Prism set `CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC`, which blocks the usage request. It is now removed from the Claude CLI environment.
- A "Failed to load usage data" screen is retried once and reported as a load failure, not a startup-option error.
- Reset times printed by `/usage` are now parsed, restoring reset countdowns and forecasts for Claude; window labels match case-insensitively.

## 2.1.1 — Cursor model display correction

- Cursor card, compact grid, tray and taskbar now show Cursor models instead of the minimum of all model categories.
- Missing/expired Cursor-model quota remains unknown; Included/Other models remain in details, history and per-window alerts.
- Added native regressions for differing categories, zero/full allowance, stale/expired/missing readings and full/compact presentation.

## 2.1.0 — Provider ecosystem and restored glass dashboard

- Restored expanded gauges/provider cards when extra hardware is selected; compact fallback is based on available space. Fixed overlapping taskbar thumbnail titles.
- Reviewed manifest and normalized provider contract shared across existing adapters; registry-driven cards, schedules, metrics and provider management.
- Independent bounded provider processes, synchronous process-tree cancellation and stricter metadata/cache validation.
- Optional OpenRouter key-credit allowance from its documented API, with separate environment-key consent and no inferred reset/account balance.
- Preserved connection/error guidance for empty normalized quota results; consent settings now preserve unrelated provider choices.
- Offline fixture coverage, native descendant cleanup checks, all-provider layouts and contributor SDK documentation. Gemini remains deferred pending a dependable headless interface.

## 2.0.0 — System capacity

- Background normalized Windows sensor snapshots: GPU percentage, dedicated VRAM, CPU frequency, battery and disk activity, with secondary multi-GPU/disk details.
- Optional local top CPU/RAM consumers and a fixed-path Task Manager shortcut; no process termination or persisted process history.
- Taskbar minimization with live cached thumbnail/Peek bars and a compact ribbon near the taskbar.
- Full metric visibility/order, empty selections, active-AI filtering and a System capacity profile; existing choices migrate unchanged.
- Four-language additions, adaptive minimum heights and readable large-metric layouts.
- Fixed stale system values after failures, excessive recurring layout work, native taskbar bitmap bounds and connection-triggered layout reconciliation.
- Unsupported advanced hardware sensors are explicitly deferred; no dependency, endpoint, credential or telemetry change.

## 1.9.0 — Capacity intelligence

- Local account/window-scoped history and conservative burn-rate, sustainable pace, reset projection and exhaustion estimates.
- Chronological reset details, limiting-window status and cached tray capacity view.
- Opt-in predictive notifications with persistent deduplication and shared delivery cooldown.
- Window history selection, gaps, reset markers and optional estimated trajectory.
- English, Hindi, Spanish and French additions; estimates can be hidden entirely.
- Preserve 1.8 aggregate history separately; future history schemas are read-only.
- Fixed same-capture history persistence, account-switch collection races, capture-time projection drift, cross-account notification suppression and frozen tray values.
- No new dependencies, endpoints, prompts, analytics or cloud storage.

## 1.8.0 — Your workspace, your way

- Added system tray monitoring, background quota notifications and optional Windows startup.
- Independent refresh schedules/countdowns and configurable low-quota alerts.
- Local daily/weekly/30-day allowance history with recording controls and explicit clearing.
- Hide/reorder metrics, opacity, saved layout profiles, edge snapping and remembered monitor placement.
- Manual GitHub update checks and verified ZIP downloads; no automatic execution or installation.
- English, Hindi, Spanish and French core interface with 12/24-hour clocks.
- New settings tabs keep controls out of the compact dashboard.
- Fixed recovered-alert persistence, malformed profile clock labels, stale readings on long schedules, and full-transfer update timeouts.
- Added isolated feature checks and 160 translated/12-hour/custom-metric layout cases.

## 1.7.2 — Adaptive action row

- Consolidated Free RAM, Refresh and Settings into one row; labels collapse to accessible vector icons in narrower/shorter layouts.
- Compact mode keeps the same actions in its header without adding a row. Restore/close remain in the More menu and keyboard shortcuts.
- Fixed narrow layouts shrinking the entire widget when charts appeared without enough vertical room. Charts now require enough space for the whole grid.
- Added 480 forward/reverse breakpoint checks, including long clock labels, action visibility, non-overlap and label restoration.

## 1.7.1 — Toolbar fit control

- Moved Fit height to a crisp vector icon in the top toolbar in both full and compact layouts, with an accessible name and hover description.
- Removed the text button beside Free RAM. Refresh intervals are unchanged.

## 1.7.0 — Public release

- MIT license, installation/upgrade instructions, privacy/security guidance, contributor docs and issue templates.
- Isolated setup for Python 3.11–3.14 x64; self-contained Windows packaging, checksums and explicit file boundaries.
- Copyable diagnostics without identities, credentials or paths.
- Offline native checks, two-version Python CI, browser regressions and Git-history secret scanning.
- Codex active-account verification takes priority; historical fallback is stale and cannot trigger alerts.
- Fixed first/removed-account selection in Claude browser sync.
- Reminder settings remain accessible on short displays; checks use effective dimensions and actual 4× export resolution.
- Smallest compact layout retains unscaled text even for disconnected accounts.

## 1.6.0 — Reset reminders

- Configurable quiet reminders before known resets with >10% left, persistent deduplication and sample preview.

## 1.5.0 — World clocks

- Two configurable timezone clocks with daylight saving, date offsets and compact header integration.

## Earlier work

- Adaptive glass widget, automated quota adapters, Claude CLI, RAM controls, generated icon, vector charts, responsive presets and crisp DPI rendering.
