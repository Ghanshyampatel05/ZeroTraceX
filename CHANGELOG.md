## v3.6 — Browser Extension Bridge (No Debug Port Needed)
- **Local bridge (`BrowserBridge.cs`):** A `127.0.0.1`-only WebSocket server (`ws://127.0.0.1:8766/zt`, port configurable via `browser.bridge.port`) that the ZeroTraceX browser extension dials into, so a normal Chrome/Edge can be read and worked without `--remote-debugging-port`. Nothing listens beyond loopback and no browser state leaves the PC.
- **Bridge-first routing (`Tools.cs`):** `browser_read` / `browser_act` use the extension when it is connected and fall back to CDP otherwise. Every action still goes through the same Guardian approvals and the `browser_cdp` plugin gate.
- **Extension upgrade (`extension/`):** Renamed to "ZeroTraceX Browser Bridge" v1.0.0. `bridge.js` indexes visible elements across all frames (up to 80), never touches password fields, and reports `MISSING`/`STALE` instead of acting on a changed element — the same rules as the CDP path. `background.js` reconnects with backoff plus a 30s alarm so the MV3 service worker can sleep safely; the original page-saver button now writes to `Downloads\ZeroTraceX`.
- **Docs:** README browser section and limits, `docs/INTEGRATIONS.md` extension instructions, `docs/upgrade/PHASE-2-BROWSER-BRIDGE.md`, and the architecture diagram.

## v3.5.1 — Shell Auto-Run Safety Review Fixes
- **Closed the `date`/`time` auto-run hole (`Shell.cs`):** Removed bare `date`/`time` from the `shell.safe` allowlist — in CMD they set the system clock when given an argument, and `shell.safe` runs without approval. Only the display-only forms `date /t` and `time /t` are auto-safe, matched whole so no argument can follow.
- **Fixed CMD quoting (`Shell.cs`):** `cmd.exe` now receives a raw `Arguments` string (`/d /c <command>`) instead of `ArgumentList`, whose backslash-escaped quotes CMD misparses (commands like `git commit -m "fix bug"` broke). Multi-line commands in CMD mode are refused with a clear message pointing to PowerShell.
- **Blocklist order & env-var hardening (`Shell.cs`):** Destructive-alias and `remove-item` checks now use lookaheads, so the flag and the system path are caught in either order (`rd /s /q C:\` was previously missed). System paths now also match `$env:windir`/`$env:systemroot`/`$env:programfiles` and `%windir%`/`%systemroot%`/`%programfiles%` forms.
- **Cloud 429 message (`Cloud.cs`):** No longer hardcodes "30s" now that `Retry-After` can set a different cooldown.
- **Tests:** Added `tests/Itachi.Tests/ShellSafetyTests.cs` covering the clock hole, chaining/substitution rejection, destructive-pattern blocking (both flag orders, env-var paths, both `iex` payload orders) and ordinary-command false positives.

## v3.5 — Hardening & Reliability Fixes (6 Code Audit Fixes)
- **Explicit Plugin Gating (`Tools.cs`):** Replaced fragile `PluginForCap` summary-string matching with an explicit `plugin` parameter on `Act(...)`, preventing false blocks on normal tasks whose titles contain words like "schedule" or "lesson".
- **Hardened Shell Blocklist (`Shell.cs`):** Blocked both `iex ... download` and `irm/iwr/curl/wget ... | iex` payload orders, destructive aliases (`ri`, `rm`, `del`, `rd`, `rmdir`), and recursive pipeline deletion (`Get-ChildItem C:\ -Recurse | Remove-Item`).
- **Safe `show` Tool Validation (`Tools.cs`):** Guarded `rows` array length before indexing `r[0]` / `r[1]` to prevent `IndexOutOfRangeException` on malformed model output.
- **CDP Staleness Fingerprint (`BrowserCdp.cs`):** Added `window.__ztCdpMeta` (`tag` + `label`) and `el.isConnected` verification before `Click`/`Fill`, returning a safe `STALE` error instead of clicking a shifted DOM element.
- **Scheduler Hardening (`Scheduler.cs`):** Caught `UnauthorizedAccessException` in `LoadUnsafe`, skipped stale missed daily jobs (>15 min late on startup) to next day, and updated `LastRunAt` after job completion.
- **Cloud Timeout & `Retry-After` (`Cloud.cs`):** Raised HTTP ceiling to 75s with per-request timeouts (`35s` normal, `70s` deep reasoning) and honored HTTP `Retry-After` header (clamped 10–120s) on `429`.

## v3.4 — Merged Phase 1 RequestAnalysis Preflight Router
- Added `src/Itachi.Core/Cortex/RequestAnalysis.cs` and wired it into `Assistant.Ask(...)` (multi-step sequences of 2–10 steps execute directly only when every step is recognised; ambiguous or overlong requests route safely to the `Deep` path).
- Added `tests/Itachi.Tests/RequestAnalysisTests.cs`, `docs/upgrade/PHASE-1-REQUEST-ANALYSIS.md`, and `scripts/Verify-Source.ps1`.
- Preserved all `v3.1`–`v3.3` upgrades: Cyber/Minimal rebrand + 3D glass shader, ZeroTraceX file & `.exe` names, `Cloud.cs` `_restBy` fix, Voice/Text instant approval popup fix, and `cmd.exe` + `shell.safe` allowlist.

## v3.3 — CMD + Safe Shell Auto-Run & Smooth Everyday Permissions
- Added `cmd.exe` support alongside PowerShell in `shell_run` (`shell: "cmd" | "powershell"`).
- Added `shell.safe` (`Risk.Reversible`) + `ShellTool.IsSafeEverydayCommand(...)` strict allowlist so single, non-chained read-only diagnostic commands (`dir`, `ipconfig`, `tasklist`, `systeminfo`, `whoami`, `git status`, `python --version`, `Get-Process`, etc.) run immediately without approval when untainted.
- Kept Guardian approval (`shell.run`, `Confirm: true`) active for modifying, chained, or unknown commands and expanded the hard blocklist to also refuse destructive `del/rd/rmdir /s` on system/drive roots.
- Normal everyday actions (`app_open`, `page_open` for YouTube/sites, `media`, `volume`, `window`, `scroll`, `file_open`) remain auto-allowed in default `Balanced` mode.

## v3.2.2 — Approval Popup Card Fix (Voice & Text)
- Fixed critical bug in `src/Itachi.Service/Voice/Conversation.cs:250` where `asked(id, s)` stored `ask = id` and dropped the Approval popup `Scene` without calling `k.Show(s)` — approval cards now appear immediately on screen during voice requests.
- Updated `src/Itachi.Service/Assistant.cs:417` to call `k.Show(s)` immediately when any tool pauses for approval during text/`Deep()` turns instead of waiting for the LLM turn to finish.
- Allowed safe, non-foreign, user-requested `browser_act` `navigate` calls through Guardian's `r.Named` rule while keeping approvals active on risky/tainted `click` and `fill` actions.

## v3.2 — ZeroTraceX File & Executable Renaming
- Renamed repo root folder inside ZIP to `ZeroTraceX-main`, launcher to `Start ZeroTraceX.cmd`, icon to `assets/zerotracex.ico`, and root marker to `zerotracex.root`.
- Renamed built Windows executables to `ZeroTraceX.exe`, `ZeroTraceXCore.exe`, `ZeroTraceXSpatial.exe`, `ZeroTraceXSettings.exe`, and `zerotracex-cli.exe`, updating all cross-references, mutexes, `scripts/package.ps1`, `scripts/icon.py`, and `tests/soak.ps1`.
- Fixed leftover Setup completion message (`"ZeroTraceX is installed."`).
- Preserved `%LocalAppData%\Itachi` data directory and internal `src/Itachi.*` namespaces for safe zero-data-loss upgrades and clean .NET 10 builds.

## v3.1 — Cyber / Minimal Mode Rebrand + 3D Glass Shader Upgrade
- Renamed **Normal Mode** display & spoken phrasing to **Trace / Buddy** and **Deep Mode** (formerly Sharingan) to **ZeroTraceX** across HUD, Controls, Settings, voice replies, and AI persona.
- Upgraded eye style options to **Option 2 — Cyber / Minimal**: **Deep Core** (Gold / Amber) and **Phantom** (Neon Emerald) while preserving internal setting keys (`sharingan` / `original`) for backwards compatibility.
- Added voice trigger support for `"deep core"`, `"phantom"` / `"phantom mode"`, `"zerotracex"`, and returning via `"trace"` / `"buddy"` (while keeping `"deep focus"` as fallback).
- Upgraded Direct3D/HLSL shader (`Fx.hlsl`): frosted glass refraction sheen, Fresnel rim highlight, moving diagonal glass band, and smooth 3D gyro breathing sway on the iris sphere.

# Changelog — ZeroTraceX

All notable changes to ZeroTraceX (forked and upgraded from MIT-licensed ITACHI v0.9.0) are documented here.

## v3.0 — 2026-12-30
- **Real Plugin Enforcement:** Wired `PluginRegistry.IsEnabled(...)` directly into `Tools.cs` (`Act` choke-point + read-only plugin tools: `browser_cdp`, `shell_run`, `vision_click`, `skill_library`, `scheduler`, `tutor`, `doc_intel`, `backups`). Disabled plugins return a clear message instead of executing.
- **Documentation:** Added `CHANGELOG.md` and `docs/ZEROTRACEX_ARCHITECTURE.md` with updated Mermaid system diagram.

## v2.9 — 2026-12-30
- **Personality & Human-Like Communication System:** Upgraded both `Assistant.cs` (chat) and `Voice/Conversation.cs` (Gemini Live voice) personas with adaptive tone, natural Hinglish mirroring, zero robotic openers, and voice interruption behavior.
- Rebranded remaining `ITACHI / ih-TAH-chee` voice persona strings to `ZeroTraceX / Zero-Trace-X`.

## v2.8 — 2026-12-30
- **Upgraded 6 Partial Modules (`PowerModules.cs`):**
  - Memory backups: `data_backup`, `data_restore`
  - Document Intelligence: `doc_read` (`.txt`, `.md`, `.csv`, `.json`, code, `.docx`, `.xlsx`, `.pptx`)
  - Developer Project Awareness: `project_inspect`
  - Health & Diagnostics: `health_check`, `logs_tail`
  - Notification Center: `notify_history` (`NotifyLog`)
  - Plugin Registry: `plugin_list`, `plugin_toggle`

## v2.7 — 2026-12-30
- **Full Installer Rebrand:** Renamed output installer to `ZeroTraceX-Setup-*.exe`, updated Setup window title, shortcuts (`ZeroTraceX.lnk`), and product metadata while preserving `%LocalAppData%\Itachi` for zero data loss.
- **Step-by-Step Interactive Tutor:** Added `Tutor.cs` + `tutor_start`, `tutor_next`, `tutor_status`, `tutor_stop`.

## v2.6 — 2026-12-30
- **Proactive Scheduler / Heartbeat:** Added `Scheduler.cs` (`schedules.json`, 30s background timer) + `schedule_add`, `schedule_list`, `schedule_remove`.

## v2.5 — 2026-12-30
- **Reusable Skill Library:** Added `SkillLibrary.cs` (`skills/*.md`) + `skill_list`, `skill_read`, `skill_save` with 3 starter playbooks (`python_script_workflow`, `edge_browser_research`, `blender_bpy_basics`).

## v2.4 — 2026-12-30
- **Multi-Model Automatic Failover (`Cloud.cs`, `Setup.cs`):** Per-provider cooldown dictionary (`429 -> 30s`, `5xx/timeout -> 60s`, `401-403 -> 10m`), privacy-gated fallback chain (`gemini -> groq -> openrouter -> custom/Ollama`), and Settings -> AI controls (`cloud.failover`, `cloud.fallback`).

## v2.3 — 2026-12-30
- Reduced `CloudMind` HTTP timeout (`2m -> 35s`), tightened token budget for multi-step loops, shortened `429` cooldown (`2m -> 30s`), and kept PC action tasks on `low` reasoning.

## v2.2 — 2026-12-30
- Fixed 13 verified bugs: Smart Win32 Clipboard Paste (`Hands.cs`/`Win.cs`), `try/finally` safe `KeyUp`/`LeftUp`, `Shell.cs` `\b` regex word boundaries, clear Guardian approval status labels, user-requested search+Enter auto-approval, `VisionClick` safe JSON parsing + `gemini-flash-latest` fallback + Anthropic message, `BrowserCdp` 15s WebSocket timeout, `Intents.cs` `zerotracex|buddy` regex updates, leftover `Jarvis` HUD strings, and `dotnet test` step in GitHub Actions.

## v2.1 — 2026-12-29
- Added NOCA-inspired runtime controls (`SafetyLedger.cs`: observation versioning, reconciliation against blind replay, evidence-gated completion, `safety_status`).

## v1.0 – v2.0 — 2026-12-29
- Emerald / Cyber Green HUD theme, `ZeroTraceX` rebrand, customizable `"buddy"` wake word, `press_key` / `press_enter`, controlled PowerShell (`shell_run`), Chrome/Edge CDP (`browser_read` / `browser_act`), Vision LLM fallback (`vision_click`), and GitHub Actions Windows `.exe` installer workflow.
