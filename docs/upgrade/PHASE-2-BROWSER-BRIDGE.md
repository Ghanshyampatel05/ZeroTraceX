# ZeroTraceX / ITACHI upgrade: Phase 2 browser extension bridge

## What changed

- Added `Itachi.Service.BrowserBridge`: a `127.0.0.1`-only WebSocket server (`ws://127.0.0.1:8766/zt`, port configurable via `browser.bridge.port`) that the bundled browser extension dials into, so a normal Chrome/Edge works without `--remote-debugging-port`.
- `Tools.cs` `browser_read` / `browser_act` now prefer the connected extension and fall back to the existing `BrowserCdp` path when it is not connected.
- Upgraded `extension/` to "ZeroTraceX Browser Bridge" v1.0.0: `bridge.js` indexes visible elements across all frames (up to 80) and `background.js` reconnects with backoff plus a 30s alarm so the MV3 service worker can sleep safely. The original page-saver button is preserved and now writes to `Downloads\ZeroTraceX`.
- Updated README, `docs/INTEGRATIONS.md` and the architecture diagram; bumped the version to 3.6.

## Safety boundary

The bridge adds no new approval path: every action still goes through the same Guardian approvals and the `browser_cdp` plugin gate in `Tools.cs`, exactly like CDP. Nothing listens beyond loopback and no browser state leaves the PC; the extension acts only on commands from the assistant on this PC. Password fields are refused, `MISSING`/`STALE` guards prevent acting on a changed DOM, and navigation is restricted to `http`/`https`.

## Validation status

Validated on Windows on 2026-12-31 with the .NET 10 SDK (10.0.405) and FFmpeg 9.1:

```powershell
dotnet test .\tests\Itachi.Tests\Itachi.Tests.csproj -c Release
```

Result: build succeeded, 541 of 541 tests passed (0 failed, 0 skipped). Two orphaned `testhost` processes from earlier runs locked the default `bin\Release` output, so this run used `-p:BaseOutputPath=bin/verify36/` to build and test cleanly; the code under test is identical.

The bridge has no dedicated unit tests yet; its C# surface compiles and the existing browser/Guardian tests pass. An end-to-end extension check (Load unpacked, then read/click/fill on a real page) is still pending manual verification.
