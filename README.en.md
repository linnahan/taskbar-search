# Win10SearchBox · Lightweight taskbar search for Windows 10

![Win10SearchBox](docs/images/banner.png)

**A lightweight taskbar search box: apps, files and Windows settings in one place.**

[中文](README.md) · v1.5.9 · C# WinForms · .NET Framework 4.8 · Windows 10 x64 · MIT

> Win10SearchBox is a Windows 10 taskbar search box written in C# WinForms. File search uses [Everything](https://www.voidtools.com/)'s NTFS index through the Everything64.dll IPC SDK, rather than Windows Search.

## Screenshots

![Win10SearchBox — UI mockup](docs/images/overview.png)

> This is a **UI mockup with demo data**. Real results come from the Start Menu shortcuts, Everything index and built-in settings on your machine.

## Highlights

- **Search box embedded on the left side of the taskbar**: white rounded capsule that gets a blue outline when focused; results appear in a custom-drawn popup card.
- **Grouped results**: Apps → Files/folders → Settings, up to 8 rows per group; arrow keys select, Enter/click opens, `Esc` or clicking elsewhere dismisses, mouse wheel/scrollbar shows more.
- **Right-click actions (v1.5.7+)** on any result: *Open file location* (opens the containing folder in Explorer and selects the file), *Open*, and *Copy full path*. With a result selected, `Ctrl+Enter` also opens its folder.
- **Context-menu fixes (v1.5.8 / v1.5.9)**:
  - v1.5.8 fixed the context menu staying open when the results popup was hidden;
  - **v1.5.9 fixes the context menu being interrupted or disappearing about 0.3 s after opening**: while the menu is open, the popup's periodic positioning/topmost logic no longer re-enters and steals focus back to the search box; after opening a folder or copying a path from the menu, focus is not taken back from the current foreground app either.
- **App search**: Start Menu shortcuts, built-in commands, and searchable executables/shortcuts (`.exe/.com/.bat/.cmd/.msc/.lnk/.url/.appref-ms`).
- **File search**: queries the Everything index for up to the first 2000 results, filters out developer/system/script extensions, and displays up to the first 500 file results.
- **Common settings**: built-in entries for display, sound, network, Bluetooth, power, Windows Update and more, opened directly through `ms-settings:`.
- **Ready on launch and fullscreen-aware**: ensures the Everything client and index service are running at startup, and automatically hides the search box while a fullscreen app or game is active.

## Recent versions

| Version | Change |
|---|---|
| **v1.5.9** | Fixes the context menu disappearing ~0.3 s after opening; does not steal focus while the menu is open; does not take focus back from the foreground app after locating a file or copying a path; adds optional diagnostic logging via `trace.on` |
| v1.5.8 | Closes the context menu when the results popup is hidden |
| v1.5.7 | Result context menu: open file location, open, copy full path; `Ctrl+Enter` opens the containing folder |

The current assembly version is **1.5.9.0** (see `src\Program.cs`).

## How it works

```text
User input
  ├─ Apps/commands: Start Menu shortcuts, built-in commands, executables and shortcuts
  ├─ Files/folders: Everything64.dll (IPC SDK) → Everything NTFS index → filter/limit
  └─ Settings: built-in common ms-settings: entries
        ↓
  Group and rank → result card (up to 8 rows per group) → Enter / click / right-click actions
```

- **UI layer** (`SearchForm.cs`): embeds the box on the left of the taskbar and manages focus, window hooks, result popup, context menu, fullscreen detection and Everything launching.
- **Search layer** (`SearchEngine.cs`): collects app, setting and file results and handles filtering, sorting and grouping.
- **Everything bridge** (`EverythingApi.cs`): P/Invoke wrapper over `Everything64.dll` for queries and results.
- **Single instance**: `Program.cs` uses a named mutex so only one Win10SearchBox instance runs at a time.

### Diagnostic log (developer option)

Since v1.5.9 the source contains a small `TraceLog` facility. It is enabled only when a file named `trace.on` exists in the executable directory; when enabled, menu/focus/popup events are appended to `trace.log` there. By default there is no `trace.on`, no log file is created, and normal usage is unaffected. To investigate menu or focus issues, create the file next to the exe and delete it afterwards.

## Requirements

- Windows 10 x64 (developed and validated on Windows 10 22H2 / 19045).
- .NET Framework 4.8 (included with Windows; builds with `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`).
- [Everything 1.4.1.1032 x64](https://www.voidtools.com/downloads/) client and the Everything SDK. The repository only contains the runtime DLL `vendor\sdk\dll\Everything64.dll`; the Everything application and installer are not included.
- The Everything index service (Windows service `Everything`) must be running; Win10SearchBox tries to start or recover it at launch.
- The current layout targets the primary display at 1920×1080, 100% DPI, single monitor (fixed taskbar coordinates in source).

## Build

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The script invokes the .NET Framework 4.8 `csc.exe` (x64, winexe, optimized) on the sources under `src` and copies `vendor\sdk\dll\Everything64.dll` into the output directory. Default output:

```text
dist\Win10SearchBox.exe
dist\Everything64.dll
```

Place both files in the same folder and run `Win10SearchBox.exe`. An optional `-OutputDir` parameter selects another output directory. The script prints the EXE size and SHA256 at the end.

### Optional: start at sign-in

Win10SearchBox does not create a startup entry by itself. To launch it at logon, add a string value named `Win10SearchBox` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` pointing at your executable, for example:

```powershell
New-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name Win10SearchBox `
  -Value '"C:\path\to\Win10SearchBox.exe"' -PropertyType String -Force
```

Replace the example path with your actual location.

## Running and configuration

- **Everything path**: the source contains the default launch path for the Everything client. If yours is installed elsewhere, change the launch path constant and fallback path in `src\SearchForm.cs` and rebuild. Everything must be installed separately — the `Everything64.dll` in the repository is only the SDK runtime, not the Everything client.
- **Windows Search stays untouched**: Win10SearchBox is not a Windows Search component and does not hide or uninstall the built-in search. Replacing the system search box completely is up to your taskbar/search settings; if unsure, keep Windows Search enabled and just run this app.
- **Local data**: on first run, settings/state are stored under `%LOCALAPPDATA%\Win10SearchBox`. To remove the app completely, quit it and delete that folder and the program folder.
- **Using it**: click the search box on the taskbar and type an app name, filename or settings keyword; use arrow keys and Enter to open a result, `Esc` to close, and right-click for actions.

## Repository layout

```text
src/
  Program.cs              entry point, single-instance mutex, assembly version
  SearchForm.cs           taskbar box and results popup UI, window hooks, focus and diagnostics, Everything startup
  SearchEngine.cs         app/settings/file search, filtering, ranking and grouping
  EverythingApi.cs        P/Invoke wrapper for Everything64.dll
  app.manifest            asInvoker + DPI aware manifest
vendor/
  sdk/dll/Everything64.dll  Everything SDK runtime (placed next to the exe)
build.ps1                 one-shot build script (csc + DLL copy + build info)
docs/images/              README artwork
LICENSE                   MIT License
```

Verification screenshots, probe scripts, old executables and logs are local development artifacts and are not committed.

## Known limitations

- With a Chinese IME (e.g. Sogou) in Chinese mode, typing Latin letters first goes to the IME candidate bar and triggers search after Enter/Space; Chinese input works directly.
- Only the primary display at 1920×1080, 100% DPI, single screen is supported; no multi-monitor adaptation.
- UWP Store apps and all legacy Control Panel applets are not scanned; Settings covers common pages only.
- Document contents are not searched (filename/path only); pinyin initials, fuzzy correction, regex and filter syntax are not supported.
- Depends on Everything: if its service is stopped and auto-start fails, start the `Everything` service manually and make sure the client runs in the current user session.
- Taskbar coordinates and the Everything path are customized for the development environment in source; other machines or resolutions require edits and a rebuild.
- No installer, code signing or auto-update is provided.

## License and third-party components

- Project code is licensed under the [MIT License](LICENSE), Copyright (c) 2026 linnahan.
- File search depends on [voidtools Everything](https://www.voidtools.com/). `vendor\sdk\dll\Everything64.dll` comes from the official Everything SDK (`dll/Everything64.dll` inside `Everything-SDK.zip`), is copyright voidtools, and is governed by its own terms — it is not covered by this project's MIT license.
