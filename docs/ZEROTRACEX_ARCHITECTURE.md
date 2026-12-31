# ZeroTraceX v3.0 — System Architecture

ZeroTraceX is a native **Windows 10/11 (.NET 10 / C#)** desktop AI assistant with a DirectX spatial HUD, Gemini Live human voice, safety-gated PC automation, multi-model failover, reusable playbooks, proactive scheduling, and a self-contained installer (`ZeroTraceX-Setup-*.exe`).

## High-Level Diagram

```mermaid
flowchart TD
    User["User (Voice: Ctrl+Alt+V / Wake 'buddy' | Text: Ctrl+Alt+Space)"] --> Spatial["Itachi.Spatial (Emerald/Red DirectX HUD)"]
    User --> Control["Itachi.Control (WPF Settings Window)"]
    Spatial --> Service["Itachi.Service (Core Host)"]
    Control --> Service

    Service --> Assistant["Assistant & Personality Engine"]
    Assistant --> Cloud["CloudMind (Failover: Gemini -> Groq -> OpenRouter -> Ollama)"]
    Assistant --> Local["Local llama.cpp (Optional Offline)"]
    Assistant --> Voice["Voice Pipeline (Gemini Live + Optional Whisper/Kokoro)"]

    Assistant --> Tools["Tools Router (PluginRegistry Enforcement)"]
    Tools --> Guardian["Guardian Permission Engine + SafetyLedger"]

    Guardian --> Hands["Itachi.Hands (Win32 SendInput / Clipboard Paste / UIA / OCR)"]
    Guardian --> Shell["ShellTool (PowerShell + Blocklist + 20s Timeout)"]
    Guardian --> Bridge["BrowserBridge (Extension via ws://127.0.0.1:8766)"]
    Guardian --> CDP["BrowserCdp (Fallback: 127.0.0.1:9222 + 15s Timeout)"]
    Guardian --> Vision["VisionClick (Screenshot LLM Fallback)"]
    Guardian --> Power["PowerModules (Backup, DocReader, ProjectInspector, Health, NotifyLog)"]
    Guardian --> Learn["SkillLibrary / Scheduler / Tutor"]
```

## Solution Layout (`src/`)
- **`Itachi.Core`**: Guardian permission engine, `SafetyLedger` (observation versioning & reconciliation), SQLite/DPAPI encrypted secrets, `Intents`.
- **`Itachi.Service`**: AI routing (`Cloud.cs`, `Brain.cs`), `Assistant.cs`, `Tools.cs`, `Shell.cs`, `BrowserBridge.cs`, `BrowserCdp.cs`, `VisionClick.cs`, `SkillLibrary.cs`, `Scheduler.cs`, `Tutor.cs`, `PowerModules.cs`, `Voice/`.
- **`Itachi.Hands`**: Win32 `SendInput`, thread-safe Win32 Clipboard paste, `try/finally` key releases, UI Automation, OCR, window capture.
- **`Itachi.Spatial`**: DirectX spatial HUD (`Fx.hlsl`, `Hud.cs`, `Engine.cs`).
- **`Itachi.Control`**: Settings UI (`ItachiSettings.exe`).
- **`Itachi.Shell`**: Overlay pointer & system shell helpers.
- **`Itachi.Cli`**: CLI & MCP bridge.
- **`Itachi.Setup`**: Self-contained Windows installer builder (`ZeroTraceX-Setup-*.exe`).

## Security Model
1. **No silent destructive actions:** `shell_run`, `vision_click`, and unrequested consequential actions always require owner approval (`Ctrl+Alt+Y` / `Ctrl+Alt+N`).
2. **Untrusted data isolation:** Web pages, emails, CDP snapshots, skill playbooks, and documents are tagged via `Wrap(...)` as untrusted data.
3. **Plugin enforcement:** Turning a plugin `OFF` in `plugins.json` (`plugin_toggle`) immediately blocks both its read and write tool calls in `Tools.cs`.
4. **Encrypted secrets:** API keys and OAuth tokens are encrypted per Windows user via DPAPI and never hardcoded or logged.
5. **Reconciliation over blind replay:** Interrupted or timed-out actions are marked `NeedsReconciliation` in `SafetyLedger` before retrying.

## CI/CD Pipeline (`.github/workflows/build.yml`)
- Runs on `windows-latest` with `.NET 10 SDK` on every push to `main` and manual `workflow_dispatch`.
- Builds all core projects + `tests/Itachi.Tests`.
- Runs `dotnet test tests/Itachi.Tests` (non-blocking warning mode for tests needing a physical audio device).
- Downloads small voice models (`scripts/get-models.sh small`) and packages `dist/release/ZeroTraceX-Setup-*.exe` via `scripts/package.ps1`.
- Uploads `ZeroTraceX-Windows-Installer` artifact (30-day retention).
