# Derin Temizlik

An uninstaller and leftover cleaner for Windows 10/11: it lists installed programs, runs their uninstaller and then
removes everything they leave behind. Written in C# on .NET Framework 4.x (WPF), compiled to a single executable
with the compiler that ships with Windows.

![Derin Temizlik](screenshot.png)

## Features

- One list of everything installed (64/32-bit `HKLM` + `HKCU`), with icon, size, publisher, version and date
- Normal uninstall, or force remove when the uninstaller is missing or broken
- Deep clean after uninstall: program folder, registry keys, `App Paths`, COM classes, file associations,
  Start menu and desktop shortcuts, scheduled tasks, services, `Run` entries and firewall rules
- Orphan scan for leftovers of already-removed programs
- UWP / Store app list and removal
- Safety guards: system components are flagged; `Windows`, `Common Files`, `WindowsApps`, `Package Cache`,
  the user profile, `Downloads` and `AppData` are never deleted

## Download

**`DerinTemizlik-Setup.exe`** is in this repository and on the [Releases](https://github.com/mudoss/Derin-Temizlik/releases/latest) page.
Run it (administrator once) to install with `DerinTemizlik.exe`.

## Build

```bat
build.bat
```

compiles `*.cs` with the .NET Framework 4.x `csc.exe` into `DerinTemizlik.exe`; `setup_olustur.bat` also builds the setup.

> Deep clean is destructive by design: review the list before confirming, and keep a backup of anything you cannot lose.

## License

[MIT](LICENSE)
