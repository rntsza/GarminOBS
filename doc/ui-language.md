# UI language

## What changed

The WinForms UI, the two startup dialogs, and the overlay page can be Portuguese or English. `src/InterfaceText.cs` owns every user-facing string. Member names stay English. Portuguese exists only as catalog values.

`Compilar.ps1` compiles `InterfaceText.cs` with the other sources. There is still one embedded resource, `src/overlay.html`. No satellite assembly, no `.resx`, no NuGet.

## How the language is chosen

`Program.RunApplication` calls `InterfaceText.Load()` before the listener starts, so the catalog exists before the first request.

Resolution order:

1. `language.txt` in `AppDomain.CurrentDomain.BaseDirectory` (the folder of `GarminOBS.exe`, same place as `historico.sqlite3`). The whole trimmed text must be `pt` or `en`, compared ordinal-ignore-case. Any other content is ignored.
2. Otherwise `CultureInfo.CurrentUICulture.Name`. A name that starts with `pt` selects Portuguese. Every other name, including empty, selects English.

The file is not created until the user presses **PT** or **EN**. `InterfaceText.Use` updates the in-memory code first, then tries to write `pt` or `en`. `IOException` and `UnauthorizedAccessException` are caught there because this preference has no log and must not take down the process or open a dialog. The method does not return a bool. The window stays on the language already selected in memory.

`language.txt` is not written into the session SQLite database.

## Switch

`MainForm` shows two buttons, **PT** and **EN**, on the title row. The active one uses the same cyan fill as **Conectar Garmin**. `Use` raises `Changed`. `MainForm.ApplyLanguage` rewrites the main window immediately. `HistoryForm` subscribes to the same event, rewrites its chrome, and reloads the grids so situation labels and timestamps follow. If the history window is not open, the next `Show` reads `InterfaceText.Current`.

The history window is modeless (`Show(owner)`, `ShowInTaskbar = false`) so the main-window switch still works while it is open. Opening **Histórico** again activates the existing window.

## What was localized

- Main window: title, buttons, capture status, min/avg/max/time line, browser-source caption, history footer.
- `Program` dialogs: port 17865 unavailable, history database failed to open. `Program` only asks the catalog for the message. It does not branch on language.
- `HistoryForm`: title, filter, actions, column headers, situation (`open` / `recovered` / `closed` stay the stored values), summaries, CSV dialog description, local timestamp pattern (`dd/MM/yyyy` or `yyyy-MM-dd`).
- Overlay template: `html lang`, title, aria labels, stat captions, and the status map. `OverlayServer` keeps one template and `InterfaceText.ApplyOverlay` replaces `{{...}}` tokens on each `GET /` and `GET /overlay`. The CSS circle `.status i` is unchanged.
- Two messages that used to be hardcoded in persistence and are shown to the user: newer-database (`HistoryStore`, localized at throw time) and null SQLite handle (`Sqlite`, `Database unavailable.` / `Banco indisponível.`). The prefix `SQLite (code):` stays.
- History queue overflow is `HistoryStore.QueueFullErrorCode` (`queue-full`). `MainForm` maps that code to the catalog when painting the footer, so a later language switch does not leave the old sentence on screen. `Error == null` still means no error.

## Left in one language on purpose

These are machine contracts. Self-tests compare them literally.

- CLI flags and exit codes `0`, `1`, `2`.
- `OverlayServer.Url`, port `17865`, route names.
- JSON properties `bpm`, `min`, `avg`, `max`, `seconds`, `demo`, `status`, and status codes `idle`, `searching`, `connecting`, `live`, `demo`, `reconnecting`, `unavailable`, `error`.
- CSV header `sessao;dispositivo;contexto;data_hora_local;data_hora_utc;fuso_minutos;tempo_sessao_ms;bpm;incluido_na_media`.
- SQLite file names `historico.sqlite3` and `legado.sqlite3`, export file name `garmin-yyyy-MM-dd-HHmmss.csv`, session status `open` / `closed` / `recovered`.
- GATT UUIDs, advertisement name checks, device fallback `Garmin BLE`, HTTP reason lines `400 Bad Request` and `404 Not Found`.
- The unit `BPM`.

## Not exercised here

Bluetooth capture, OBS Browser source, and the two `MessageBox` dialogs need a device, OBS, or a forced startup failure. The build check is `Compilar.ps1` plus `--self-test`, `--history-self-test`, and `--portable-self-test`.
