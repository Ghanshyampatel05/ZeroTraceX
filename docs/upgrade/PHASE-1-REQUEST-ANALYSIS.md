# ZeroTraceX / ITACHI upgrade: Phase 1 request preflight

## What changed

- Added `Itachi.Core.Cortex.RequestAnalysis` as a deterministic request preflight.
- Preserved the existing workflow-first, direct-command, multi-step, and deep-reasoning paths.
- A multi-step request is admitted to the sequence path only when it has 2–10 steps and every step is recognised by the existing command router.
- Ambiguous or overlong requests are sent to the existing deep path instead of being partially executed.
- Wired the preflight into `Assistant.Ask` and added focused unit tests.

## Safety boundary

This module does not execute tools, approve actions, or replace `GuardianService`. Each recognised step still runs through the existing assistant execution path and Guardian checks. The preflight is a routing decision only.

## Validation status

Validated on Windows on 2026-12-31 with the .NET 10 SDK (10.0.405) and FFmpeg 9.1 (Gyan.FFmpeg via winget):

```powershell
dotnet test .\tests\Itachi.Tests\Itachi.Tests.csproj -c Release
```

Result: build succeeded, 541 of 541 tests passed (0 failed, 0 skipped), including the `RequestAnalysis` preflight tests and the FFmpeg-dependent `MediaTests`. The FFmpeg tests require `ffmpeg`/`ffprobe` on `PATH`; a freshly installed FFmpeg needs a new shell session before its `PATH` entry is visible.

Then build the Windows app using the existing project/installer workflow documented in the repository. Do not treat this phase as a complete JARVIS implementation; it is the first bounded source-code increment.
