<div align="center">

# ZeroTraceX

**A personal AI assistant for Windows that you talk to or type to**

[![Release](https://img.shields.io/github/v/release/ghanshyampatel05/ZeroTraceX)](https://github.com/ghanshyampatel05/ZeroTraceX/releases/latest)
[![Build](https://github.com/ghanshyampatel05/ZeroTraceX/actions/workflows/build.yml/badge.svg)](https://github.com/ghanshyampatel05/ZeroTraceX/actions/workflows/build.yml)
[![Licence: MIT](https://img.shields.io/badge/licence-MIT-blue)](LICENSE)
![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)

### [Download the installer](https://github.com/ghanshyampatel05/ZeroTraceX/releases/latest)

![The ZeroTraceX cockpit, with demo data](docs/images/cockpit.jpg)

</div>

ZeroTraceX plans your day, remembers what you tell it, explains things with pictures, finds and opens files and apps, can press buttons for you, and shows it all in a glass cockpit over your desktop. It speaks English, Hindi and Hinglish, mirrors your tone, and asks before anything that can't be undone.

ZeroTraceX is a fork of the MIT-licensed [ITACHI](https://github.com/techgptoffical/ITACHI) v0.9.0, upgraded with a hardened safety engine, proactive scheduling, reusable skills, multi-model failover and a new Cyber/Minimal look. Your data stays compatible: upgrades keep everything in `%LOCALAPPDATA%\Itachi`.

**Contents:** [What it does](#what-it-does) · [Install](#install) · [Give it an AI](#give-it-an-ai) · [Use it](#use-it) · [Privacy](#privacy) · [Build it yourself](#build-it-yourself) · [Known limits](#known-limits) · [Contributing](#contributing) · [Licence](#licence)

It is free and open source. You bring your own AI: an online service with your own key, or a model that runs on your graphics card.

> This is an early version made by one person with the help of AI. Expect rough edges.

## What it does

- **Talk or type** in English, Hindi or Hinglish. It can answer to its name, or stay silent until you press a key. Two personalities: everyday **Trace / Buddy** mode and deep-focus **ZeroTraceX** mode, with **Deep Core** (gold) and **Phantom** (neon emerald) eye styles.
- **Plans your day** around deadlines, reminds you, and runs a proactive scheduler — recurring tasks and heartbeat check-ins that go through the same permission engine as everything else.
- **Researches and explains** with sources, pictures and a guided tour, plus an interactive tutor for learning sessions.
- **Works your PC**: opens apps and files, controls media, searches inside documents, runs shell commands (read-only diagnostics auto-run; anything that changes your PC asks first), and presses buttons in other windows when you ask.
- **Works your browser**: with the ZeroTraceX Browser Bridge extension loaded, it reads pages, clicks and fills forms in your normal Chrome or Edge — no special launch flags, iframes included, password fields never touched. Without the extension it falls back to the Chrome DevTools Protocol.
- **Reusable skills**: save a working sequence once as a playbook, then run it again by name.
- **Never loses its train of thought**: multi-model failover (Gemini → Groq → OpenRouter → local) with per-provider cooldowns keeps it answering when one service is down.
- **Asks first** before anything that can't be undone. Every action is recorded in a hash-chained, tamper-proof ledger; approvals are bound to the exact arguments, used once, and expire. Text from the web, mail or screenshots can never trigger a consequential action on its own. Emergency stop included.
- **Your data, your keys**: encrypted secrets (DPAPI), one-command backup and restore, and a plugin registry where switching a plugin off really blocks its tools.
- **Your choice of AI**: Gemini, ChatGPT, Claude, OpenRouter, Groq, any server that speaks the OpenAI format, or a model on your own graphics card.

| Research with its sources | Deep focus, the original eye |
|---|---|
| ![Research window, with demo data](docs/images/research.jpg) | ![Deep focus in gold, with demo data](docs/images/deep-focus.jpg) |

## Install

1. Download `ZeroTraceX-Setup-3.6.exe` from the [latest release](https://github.com/ghanshyampatel05/ZeroTraceX/releases/latest) and run it. It needs 64-bit Windows 11, or Windows 10 version 2004 or newer, about 300 MB, and no administrator rights.
2. Windows may say **"Windows protected your PC"**, because the installer isn't signed with a paid certificate. Compare the file's SHA-256 with the one in `SHA256.txt` on the same page, then choose *More info*, *Run anyway*. If they differ, don't run it.

   ```powershell
   Get-FileHash .\ZeroTraceX-Setup-3.6.exe
   ```
3. ZeroTraceX opens, and its first page asks for an AI key.

   ![The first page of the settings](docs/images/first-steps.jpg)

Upgrading from ITACHI or an older ZeroTraceX: install over it. Your memory, tasks and keys in `%LOCALAPPDATA%\Itachi` are kept.

To remove it: Windows Settings, Apps, ZeroTraceX. Your data is kept unless you tick the box.

## Give it an AI

You need one of these. All are set under **Settings, AI**; type `settings` to ZeroTraceX to open it.

| Service | Where to get a key | Cost |
|---|---|---|
| Google Gemini | https://aistudio.google.com/apikey | has a free tier; also gives ZeroTraceX its natural voice |
| OpenAI (ChatGPT) | https://platform.openai.com/api-keys | paid by use |
| Anthropic (Claude) | https://platform.claude.com/settings/keys | paid by use |
| OpenRouter | https://openrouter.ai/settings/keys | some models are free |
| Groq | https://console.groq.com/keys | has a free tier |
| Another address | anything that speaks the OpenAI format, such as Ollama or LM Studio | your own |

Paste the key and press Enter. ZeroTraceX checks it, picks a model, and you can choose another one. Add more than one service and it fails over automatically when one is rate-limited or down. Keys are encrypted for your Windows account and are sent only to the service they belong to. **Never show a key in a video or a screenshot, and never put one in the source code.**

Without the internet: **Settings, Offline** downloads a voice, speech recognition and an AI model. The last two need an NVIDIA card and the free [Microsoft Visual C++ runtime](https://aka.ms/vs/17/release/vc_redist.x64.exe); that page tells you if yours is missing.

## Use it

| Press | To |
|---|---|
| `Ctrl+Alt+V` | talk; press again to stop |
| `Ctrl+Alt+Space` | type (`Ctrl+Alt+I` if another program uses that) |
| `Ctrl+Alt+H` | open or close the cockpit |
| `Ctrl+Alt+X` | dismiss everything and stop speaking |
| `Ctrl+Alt+Y` / `N` | yes or no when it asks for permission |
| `Ctrl+Alt+End` | emergency stop, until you type `resume` |

Things to try: "what's my plan today", "add a task: edit the video by Friday", "every morning at 9 remind me to stretch", "explain black holes visually", "teach me recursion", "open Notepad", "find my invoice", "remember that I film on Sundays", "save this as a skill". Say "phantom mode" or "deep core" to switch eyes, "zerotracex" for deep focus, "trace" or "buddy" to come back. English, Hindi and Hinglish work.

## Privacy

Your memory, tasks and keys stay on your PC, in `%LOCALAPPDATA%\Itachi` (the folder name is kept from ITACHI so upgrades lose nothing). What you ask goes to the AI service you chose. Mail, memory and earlier chats are kept from an online AI unless you allow it; with a local model everything stays on the PC. There is no account and no tracking. The full list is in [docs/SECURITY.md](docs/SECURITY.md).

## Build it yourself

You need Windows 10 or 11, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Git for Windows](https://git-scm.com/download/win). In Git Bash:

```bash
git clone https://github.com/ghanshyampatel05/ZeroTraceX.git
cd ZeroTraceX
bash scripts/get-models.sh small   # three small voice models, about 20 MB
./run.sh                           # builds and starts ZeroTraceX
./test.sh                          # runs the tests
```

A copy built this way keeps its data in its own `data` folder. To make the installer, in PowerShell 7:

```powershell
./scripts/package.ps1
```

How it is put together: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) and [docs/ZEROTRACEX_ARCHITECTURE.md](docs/ZEROTRACEX_ARCHITECTURE.md). Connecting Google, GitHub or a phone: [docs/INTEGRATIONS.md](docs/INTEGRATIONS.md).

## Known limits

- Developed and tested on one Windows 11 PC. Windows 10 is supported by the code but has not been tested on a real one yet; reports are welcome.
- The offline AI and hearing need an NVIDIA card. AMD and Intel cards aren't supported for those.
- The small and medium offline models are offered but have had no real testing; the large one has.
- Browser control works best with the ZeroTraceX Browser Bridge extension ([docs/INTEGRATIONS.md](docs/INTEGRATIONS.md)); it reads iframes but not shadow DOM yet. Without the extension, Chrome or Edge must be started with `--remote-debugging-port=9222` and only the top-level page is read.
- Pressing buttons in other apps works best in ordinary Windows apps and sometimes misses; custom-drawn UIs fall back to vision, which is approximate.
- Shell commands time out after 60 seconds; long builds should run in your own terminal.
- FFmpeg is needed for cutting silence and making subtitles, and isn't included.

## Contributing

Bug reports, ideas and pull requests are welcome. Start with [CONTRIBUTING.md](CONTRIBUTING.md). Report a security problem [privately](.github/SECURITY.md), not in an issue. Changes are listed in [CHANGELOG.md](CHANGELOG.md).

## Licence

The code is under the [MIT licence](LICENSE), like the ITACHI project it is forked from. Other people's work inside it is listed in [docs/THIRD_PARTY_LICENSES.md](docs/THIRD_PARTY_LICENSES.md). The inherited name and eye design refer to an existing character and are **not** covered by the MIT licence; read [NOTICE.md](NOTICE.md) before you reuse them. The original Cyber/Minimal eye designs (Deep Core and Phantom) are covered by the MIT licence and can be chosen in Settings under Behaviour.
