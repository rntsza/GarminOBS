# README update

## What changed

`LEIA-ME.md` is the project readme. There is no `README.md`. The file was rewritten in Brazilian Portuguese around the current source. Correct usage that was already there was kept: OBS browser source, URL, suggested `380 × 160` and `760 × 240` sizes, transparent overlay, color stops, illustrative trace, local history, legacy `%LOCALAPPDATA%` copy, and `Compilar.ps1` on Windows x64.

Added, from code: technology table, exact build invocation, run command, HTTP routes, self-test flags with exit codes, and a factual icons section. The suggested OBS pixel sizes stay labeled as suggestions. They are not constants in C#. The layout switch is the CSS breakpoint.

No application source was edited.

## Facts and sources

| Statement in `LEIA-ME.md` | Source |
| --- | --- |
| `csc.exe` path, `/target:winexe /optimize+ /platform:x64`, WinRT references, `System.Web.Extensions.dll`, embedded `overlay.html`, output `GarminOBS.exe` | `Compilar.ps1` |
| Port `17865`, URL `http://127.0.0.1:17865/overlay`, loopback `TcpListener` | `src\OverlayServer.cs` (`Port`, `Url`, listener) |
| Routes `/`, `/overlay`, `/state`, `404`, non-GET `400` | `OverlayServer.Reply` |
| JSON fields `bpm`, `min`, `avg`, `max`, `seconds`, `demo`, `status` | `src\Session.cs` `Snapshot`; serialized in `OverlayServer` |
| Startup dialogs for a busy port and a history open failure; null history still opens the form | `src\Program.cs` |
| Buttons **Conectar Garmin**, **Demonstração**, **Parar**, **Histórico**, **Copiar**, **Prévia** | `src\MainForm.cs` |
| Demo formula `94 + round(32 * sin(step / 13))`, one sample per second, no history row | `src\DemoHeartRateSource.cs`; `Session.Begin` sets `historyId` only when `demo` is false |
| Capture chooses demo vs `GarminReader` | `src\HeartRateCapture.cs` |
| GATT UUIDs `0000180d-...` and `00002a37-...`; name match `Garmin`, `Forerunner`, `FR165`, `FR 165` | `src\GarminReader.cs` |
| Average at most once per second; `MidpointRounding.AwayFromZero`; stale live reading after 6500 ms becomes `reconnecting` and clears `bpm` | `src\Session.cs` |
| Transparent background, aspect-ratio `5/2`, palette 65 / 85 / 105 / 125, 817 samples at `1/96` s | `src\overlay.html` |
| Poll `/state` every 250 ms | `overlay.html` `setTimeout(refresh, 250)` |
| Database `historico.sqlite3` beside the exe; legacy copy from `%LOCALAPPDATA%\GarminOBS\historico.sqlite3` only when the portable file is absent | `HistoryStore.DefaultPath`, `OpenPortable`, `CopyLegacyIfNeeded` |
| Tables `sessions` and `readings`, recovered open sessions, CSV header and `;` separator | `src\HistoryStore.cs` |
| History window filter, last 500 readings, context max length 120, CSV default name, **Abrir pasta do banco** | `src\HistoryForm.cs`; `HistoryStore.Latest` uses `LIMIT 500` |
| `--self-test` anywhere in `args`; exit `0` or `1`; server not started | `src\SelfTestRunner.cs` `TryHandle` and `RunSelfTest` |
| `--history-self-test` and `--portable-self-test` require exactly two arguments; exit `0`, `1`, or `2`; `2` writes `<arg>.error.txt` | `SelfTestRunner.TryHandle` and `CaptureExitCode` |
| No `.ico` / `.png`; no `/win32icon`; forms do not set `Icon` or `NotifyIcon` | repository file list, `Compilar.ps1`, `MainForm.cs`, `HistoryForm.cs` |
| `MessageBoxIcon.Error` and `MessageBoxIcon.Warning` | `src\Program.cs` |

`380 × 160` and `760 × 240` are carried from the previous `LEIA-ME.md`. They are not in source. `380/160` is under `5/2`; `760/240` is over it, which matches the compact vs wide layout described in `overlay.html`.

## Not confirmed

- PE resources inside the already built `GarminOBS.exe` were not dumped. The readme does not claim a custom icon is embedded. It only states that the script and the forms do not supply one.
- The previous sentence that readings from before the history feature do not appear was narrowed to: readings that were never persisted are absent. There is no importer other than `CopyLegacyIfNeeded`.
- Live Bluetooth, OBS, and the on-screen demo were not run for this edit.
