English | [Português](LEIA-ME.md)

# Garmin OBS

Windows x64 app that reads heart rate from a Garmin over Bluetooth LE and publishes a local overlay for OBS. The main window controls capture. OBS consumes the page served on loopback. Real sessions go to a SQLite file next to the executable.

## Screenshots

![Garmin OBS main window with capture controls and the OBS Browser source URL](doc/screenshots/main-window.png)

![Heart-rate overlay in demo mode](doc/screenshots/overlay-demo.png)

![Session history with summary statistics and individual readings](doc/screenshots/session-history.png)

## Watch compatibility

Garmin OBS requires a Windows PC with Bluetooth Low Energy (BLE) and a Garmin watch that broadcasts heart rate over BLE using the standard Heart Rate service. Watches that broadcast heart rate only over ANT+ are unsupported.

- **Verified with Garmin OBS:** Garmin Forerunner 165.
- **Examples with BLE heart-rate broadcast according to Garmin:** Forerunner 55, 255, 265 and 965, fēnix 7 and 8, Venu 2 and 3, and Instinct 2 and 3. Compatibility with Garmin OBS still needs to be verified for these models.

Enable **Broadcast Heart Rate** on your watch before connecting. See [Garmin's official list of watches that broadcast heart rate over Bluetooth](https://support.garmin.com/en-GB/?faq=Zj1947s6pqAHzBCAhLhrC9).

## Technologies

There is no `.csproj` and no NuGet. `Compilar.ps1` calls the .NET Framework 4 `csc.exe` at `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`, with `/target:winexe /optimize+ /platform:x64`.

| Component | Where |
| --- | --- |
| C# / Windows Forms | `src\*.cs` |
| WinRT Bluetooth LE | `Windows.Devices.winmd`, `Windows.Foundation.winmd`, `Windows.Storage.winmd` in `%WINDIR%\System32\WinMetadata`; `System.Runtime` and `System.Runtime.InteropServices.WindowsRuntime` in the GAC |
| GATT Heart Rate | service `0000180d-0000-1000-8000-00805f9b34fb`, measurement `00002a37-0000-1000-8000-00805f9b34fb` (`src\GarminReader.cs`) |
| JSON | `System.Web.Extensions.dll` (`JavaScriptSerializer`) |
| SQLite | `winsqlite3.dll` (`src\Sqlite.cs`) |
| Overlay | `src\overlay.html` embedded as resource `overlay.html` |
| HTTP | `TcpListener` on `IPAddress.Loopback`, port `17865` (`src\OverlayServer.cs`) |

The advertised name is accepted if it contains `Garmin` or `Forerunner`, or if it starts with `FR165` / `FR 165`. With no name, a connectable advertisement that includes the heart-rate service is also a candidate.

## Build

From the repository folder, in PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Compilar.ps1
```

The script ends with the `csc` exit code. Output is `GarminOBS.exe` in the same folder. The only embedded resource is `src\overlay.html`.

The script requires the x64 .NET Framework 4 compiler, the three `.winmd` files above, and the WinRT assemblies in the GAC. At runtime the process loads `winsqlite3.dll` from Windows.

## Run

```powershell
.\GarminOBS.exe
```

With no arguments it opens the window. If port `17865` does not start, a `MessageBox` warns and the process exits without opening the form. If SQLite does not open, another `MessageBox` shows `HistoryStore.DefaultPath`; the window still opens, the **Histórico** button stays disabled, and the footer shows `Histórico indisponível`.

The flags below do not open the UI. They are handled in `SelfTestRunner.TryHandle` before `Application.EnableVisualStyles`.

## Language

The main window, the history window, the two startup dialogs, and the overlay page share one language: Portuguese or English. `InterfaceText` (`src\InterfaceText.cs`) owns those strings. On startup it reads `language.txt` in the executable folder (`AppDomain.CurrentDomain.BaseDirectory`, same folder as `historico.sqlite3`, not inside the database). The file is `pt` or `en`. If it is missing, unreadable, or any other text, the language follows `CultureInfo.CurrentUICulture`: a name that starts with `pt` selects Portuguese; every other culture selects English. **PT** and **EN** on the main window apply the choice immediately, update the history window when it is open, and rewrite `language.txt`. The history window is modeless so that switch stays reachable. A failed write keeps the choice in memory and shows no dialog. The next `GET /overlay` fills the single `overlay.html` template from the catalog. Button names and status phrases quoted later in this file are the Portuguese UI. JSON fields, the CSV header, flags, file names, and the URL do not change with the language.

## How to use

1. Extract the ZIP, if you received the package, and open `GarminOBS.exe`.
2. On the Garmin, start heart-rate broadcast.
3. Click **Conectar Garmin**. **Demonstração** uses simulated BPM (`94 + round(32 * sin(passo / 13))`, one sample per second) and does not record history.
4. In OBS, add a **Browser** source. Leave **Local file** unchecked and paste `http://127.0.0.1:17865/overlay`.
5. Leave Garmin OBS open during the recording or the stream.

The URL is also in the window's read-only field. **Copiar** sends that URL to the clipboard. **Prévia** opens the same URL in the default browser. **Parar** stops capture. Closing the window stops it too.

Suggested sizes for the OBS source; they are not constants in the app: **380 × 160** in a corner and **760 × 240** as a band. CSS switches layout at `max-aspect-ratio: 5/2` (`src\overlay.html`). Below that ratio the BPM sits above the graph and the stats take the full width. Above it, the BPM sits beside the graph.

Server routes, `GET` only:

| Route | Response |
| --- | --- |
| `/` and `/overlay` | `text/html` from the `overlay.html` resource |
| `/state` | `application/json`: `bpm`, `min`, `avg`, `max`, `seconds`, `demo`, `status` |
| any other | `404` |
| method other than `GET` | `400` |

The overlay background is `background: transparent`. The page requests `/state` every 250 ms. The trace is illustrative: a buffer of 817 samples at 96 Hz, about 8.5 s (`817 / 96`). Color interpolates between 65, 85, 105, and 125 BPM (mint green, blue, amber, coral). A higher BPM packs peaks closer together (period `60/bpm`) and draws them taller (`bpm/60`, clamped inside the chart). QRS width stays about 90 ms; the baseline between complexes fills the rest of the period. Samples already written to the buffer are not redrawn.

Minimum and maximum consider every reading in the session. The average uses at most one sample per second and rounds `sum / count` with `MidpointRounding.AwayFromZero`. Time starts at the first reading. With no new reading for 6.5 s the status goes to `reconnecting` and the BPM leaves the screen; minimum, maximum, average, and time remain. **Parar** or starting another session clears those values. Demo mode does not create a session in the database.

Window status texts: parado, buscando, conectando, ao vivo, demonstração, reconectando, Bluetooth indisponível, falha na captura.

## Local history

**Conectar Garmin** records the session on the first BPM. Reconnection continues the same session. **Parar**, another session, or closing the app ends it. **Demonstração** does not record.

**Histórico** filters by date, context, or device. The grid shows start, context, duration, minimum, average, maximum, reading count, situation (`Em curso`, `Encerrada`, `Interrompida`), and device. The list below shows the last 500 readings. The CSV includes all of them.

Context accepts up to 120 characters. **Salvar contexto** saves. **Exportar sessão em CSV** asks for the path; the suggested name is `garmin-yyyy-MM-dd-HHmmss.csv`. Columns, separated by `;`:

`sessao;dispositivo;contexto;data_hora_local;data_hora_utc;fuso_minutos;tempo_sessao_ms;bpm;incluido_na_media`

The file is `historico.sqlite3`, in the `GarminOBS.exe` folder (`AppDomain.CurrentDomain.BaseDirectory`). If that file does not exist yet and `%LOCALAPPDATA%\GarminOBS\historico.sqlite3` is present, the first open copies the legacy database into the executable folder. If the portable database already exists, that one is used. **Abrir pasta do banco** opens that folder in Explorer. Close the app before copying the database. Database and CSV stay on the machine.

- `sessions`: start and end in UTC (ms), local offset in minutes, duration, device, context, status `open` / `closed` / `recovered`.
- `readings`: BPM, UTC instant in ms, offset in minutes, elapsed time in the session, `in_average` flag.

A session left `open` reopens as `recovered`. Readings that were never persisted do not enter the history.

## Flags

No other flag is read. Demo and Bluetooth are buttons, not arguments.

| Flag | Effect | Exit code |
| --- | --- | --- |
| `--self-test` | Valid in any argument position. Builds `Session` and `OverlayServer` without calling `Start` and without opening the window. Checks session aggregates, `GET /state`, `GET /overlay`, and `404` on `/missing`. | `0` passed, `1` failed. An exception is not caught here. |
| `--history-self-test <arquivo.sqlite3>` | Requires exactly two arguments, flag first. Writes and reads back sessions, the average, a `recovered` session, and CSV at that path. | `0` passed, `1` failed, `2` exception. On `2`, writes `<arquivo.sqlite3>.error.txt`. |
| `--portable-self-test <pasta>` | Requires exactly two arguments, flag first. Creates `legado.sqlite3` and `historico.sqlite3` in that folder and checks the legacy database copy with WAL. | `0` passed, `1` failed, `2` exception. On `2`, writes `<pasta>.error.txt`. |

```powershell
.\GarminOBS.exe --self-test
.\GarminOBS.exe --history-self-test C:\temp\historico-teste.sqlite3
.\GarminOBS.exe --portable-self-test C:\temp\garmin-portable
```

## Icons

There is no `.ico` and no `.png` in the repository. `Compilar.ps1` does not pass `/win32icon`. `MainForm` and `HistoryForm` do not set `Icon` or `NotifyIcon`. The overlay connection point is a CSS circle (`.status i` in `src\overlay.html`), not an image file. `MessageBoxIcon.Error` and `MessageBoxIcon.Warning` in `Program.cs` are the default Windows Forms `MessageBox` glyphs.
