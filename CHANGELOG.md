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
