# Entrypoint structure refactor

## What changed and why

`src/Program.cs` was the composition root and also the session state machine, the overlay HTTP server, the main window, the demo loop, and the self-tests. That file had 607 lines and five unrelated types. The rest of `src` is already one cohesive type per file, in the global namespace, compiled by `csc` (.NET Framework, not a layered .NET 8 host).

The refactor follows that layout. No new namespace, folder, interface, or project was added. Observable behavior stays: same flags, same URL, same port, same JSON property names, same status strings, same SQLite files, same UI copy.

## Old to new

| Before | After | Responsibility |
| --- | --- | --- |
| `Program.cs` (607 lines: `Program`, `Session`, `Snapshot`, `OverlayServer`, `MainForm`, self-tests) | `Program.cs` (61 lines) | Bootstrap only: self-test dispatch, WinForms setup, start server, open history, run the main form |
| `Session` + `Snapshot` inside `Program.cs` | `src/Session.cs` (126 lines) | Heart-rate session: generation, min/avg/max, elapsed time, history append/end, `Snapshot` read model serialized by the overlay |
| `OverlayServer` inside `Program.cs` | `src/OverlayServer.cs` (133 lines) | Loopback HTTP server for `/`, `/overlay`, and `/state`. Owns `Port` (17865) and `Url` |
| `MainForm` inside `Program.cs`, including the capture task | `src/MainForm.cs` (149 lines) | Main window layout, status text, button state. Starts and stops capture; does not run the reader loop |
| Demo `Task` loop inside `MainForm.StartCapture` | `src/DemoHeartRateSource.cs` (25 lines) | Simulated BPM (`94 + round(32 * sin(step / 13))`, one sample per second). Same shape as `GarminReader.RunAsync` |
| Capture `Task` (cancel, demo vs Garmin, error status) inside `MainForm` | `src/HeartRateCapture.cs` (50 lines) | Owns the capture `CancellationTokenSource`, calls `Session.Begin` / `Session.Stop`, runs `DemoHeartRateSource` or `GarminReader` |
| `RunHistoryTest`, `RunPortableTest`, `RunSelfTest`, `TestRequest` inside `Program` | `src/SelfTestRunner.cs` (161 lines) | `--history-self-test`, `--portable-self-test`, `--self-test`. Exit codes 0, 1, and 2 unchanged |

`Program.Url` moved to `OverlayServer.Url`. The value is still `http://127.0.0.1:17865/overlay`. The listener uses `OverlayServer.Port`.

## What Program does now

1. `SelfTestRunner.TryHandle` returns immediately for the three existing flags. `--self-test` still builds a `Session` and an `OverlayServer` without calling `Start` and without `EnableVisualStyles`.
2. `Application.EnableVisualStyles` and `SetCompatibleTextRenderingDefault(false)`.
3. Creates `Session` and `OverlayServer`, starts the listener, opens `HistoryStore.OpenPortable`, assigns `Session.History`, and `Application.Run(new MainForm(state))`.
4. The same two startup dialogs remain here: port 17865 unavailable, and history database failed to open. A null history store is still passed into the form.

## Left in place

These files were already one type with a single job. Splitting them would invent a layer this project does not have.

| File | Lines | Why it stayed |
| --- | --- | --- |
| `src/GarminReader.cs` | 252 | BLE scan, connect, and heart-rate notifications. `Sensor` stays private to the reader |
| `src/HistoryStore.cs` | 282 | Session history persistence, including `HistorySession` and `HistoryReading` |
| `src/HistoryForm.cs` | 266 | History window |
| `src/Sqlite.cs` | 220 | `winsqlite3` wrapper. `Statement` and `Native` stay nested |

`Compilar.ps1` now passes the new `src\*.cs` files to `csc`. Output is still `GarminOBS.exe`. Embedded resource name is still `overlay.html`.

## Validation

`powershell -NoProfile -ExecutionPolicy Bypass -File e:\GarminOBS\Compilar.ps1` completed with exit code 0.

Built-in checks, all exit code 0:

- `GarminOBS.exe --self-test` (session aggregates, `/state` JSON, `/overlay` HTML, 404)
- `GarminOBS.exe --history-self-test <path>` (persist, average, recovered session, CSV)
- `GarminOBS.exe --portable-self-test <dir>` (legacy WAL copy)

Not exercised: live Bluetooth, the demo waveform on screen, startup `MessageBox` paths, clipboard, preview, or the history window. Those paths were moved without edits to `GarminReader`, `HistoryStore`, `HistoryForm`, or `Sqlite`.
