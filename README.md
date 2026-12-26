# Derin Temizlik

**Derin Temizlik** (*"Deep Clean"*) is a small, sharp uninstaller and leftover cleaner for Windows 10/11: it lists
installed programs, runs their uninstaller and then removes **everything they leave behind** — folders, registry
keys, shortcuts, scheduled tasks, services, firewall rules and startup entries that belonged to the program.

It is written in C# for the .NET Framework 4.x (WPF) and compiles to a single executable with the compiler that
ships with Windows — nothing to download, no installer runtime.

![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D4)
![.NET](https://img.shields.io/badge/.NET%20Framework-4.x-512BD4)
![License](https://img.shields.io/badge/license-MIT-green)

## Screenshot

![Derin Temizlik](screenshot.png)

## Download

The built **`DerinTemizlik-Setup.exe`** is included in this repository (and attached to the [latest release](https://github.com/mudoss/Derin-Temizlik/releases/latest)). Run it — it needs administrator permission once — and it installs Derin Temizlik with `DerinTemizlik.exe`.

## Features

- **One list of everything installed** — 64-bit and 32-bit `HKLM` plus `HKCU` uninstall keys, with icons, size,
  publisher, version and install date.
- **Normal uninstall** — runs the program's own uninstaller and waits for it to finish.
- **Force remove** — for programs whose uninstaller is missing or broken.
- **Deep clean after uninstall** — scans for and removes what the uninstaller left behind:
  - the program folder and files under its install location,
  - registry keys under `HKCU` / `HKLM` that point to the removed program,
  - `App Paths` entries, COM classes, file associations and shell entries,
  - Start menu and desktop shortcuts, scheduled tasks and services,
  - startup (`Run`) entries and Windows Firewall rules.
- **Orphan scan** — finds leftovers of programs that were already removed from the list.
- **UWP / Store apps** — lists Microsoft Store packages with their families and lets you remove them.
- **Safety guards** — system components are flagged; protected locations (`Windows`, `Common Files`,
  `WindowsApps`, `Package Cache`, the user profile itself, `Downloads`, `AppData`) are never deleted, and
  a system-component warning is shown before any risky action.
- **Clear result view** — every action and its outcome is listed, so you see exactly what was removed.

## Requirements

- Windows 10 or Windows 11
- Administrator rights (removing machine-wide programs and leftovers needs elevation)
- .NET Framework 4.x (preinstalled on Windows 10/11) — the build uses the `csc.exe` compiler it ships with

## Download

Grab the latest **`Derin Temizlik.exe`** from the [Releases](https://github.com/mudoss/Derin-Temizlik/releases) page and run it.

## Build from source

```bat
build.bat
```

Compiles `*.cs` with the .NET Framework 4.x `csc.exe` (WPF references, `Ui.xaml` embedded as a resource) and
produces `DerinTemizlik.exe`.

```bat
setup_olustur.bat
```

builds the same application together with its setup program (`Setup.cs`).

The GitHub Actions workflow (`.github/workflows/build.yml`) runs the same build on every push to `main`.

## Project layout

| File | Purpose |
| --- | --- |
| `Motor.cs` | The engine: program list, uninstall, deep clean, orphan scan, UWP, registry/file sweeps, safety checks |
| `Ui.cs`, `Ui.xaml` | Main window |
| `Setup.cs`, `Setup.xaml` | Setup program |
| `Ayar.cs` | Settings and the system-component warning |
| `Gorunum.cs`, `Sutun.cs`, `Sonuc.cs` | Appearance helpers, list columns, result rows |
| `Uwp.cs` | Microsoft Store (UWP) package handling |
| `app.ico`, `app.manifest`, `DerinTemizlik.exe.config` | Icon, manifest, long-path/runtime configuration |

## Notes

- Deep clean is destructive by design: it deletes files and registry keys. Review the list before confirming, and
  keep a backup of anything you cannot lose.
- Some programs keep their data in folders the cleaner deliberately refuses to touch (your Documents, Downloads,
  AppData). Those files are left to you.
- Independent project; not affiliated with Microsoft.

## License

[MIT](LICENSE) — free to use, modify and redistribute.
