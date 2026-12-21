# <img src="Borderless.App/Resources/Iconx48.png" width="32" height="32" alt="" /> Borderless

[![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![.NET SDK](https://img.shields.io/badge/SDK-11-512BD4?logo=dotnet&logoColor=white)](global.json)
[![C#](https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![NativeAOT](https://img.shields.io/badge/NativeAOT-single_exe-512BD4)](https://learn.microsoft.com/dotnet/core/deploying/native-aot/)
[![AwAUI](https://img.shields.io/badge/UI-AwAUI-ceb3df)](https://github.com/AwAUI/AwAUI)
[![Platform](https://img.shields.io/badge/platform-Windows-0078D4?logo=windows&logoColor=white)](https://github.com/Venipa/Borderless/releases)
[![Latest release](https://img.shields.io/github/v/release/Venipa/Borderless?label=latest&logo=github)](https://github.com/Venipa/Borderless/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/Venipa/Borderless/total?logo=github)](https://github.com/Venipa/Borderless/releases)
[![Docs](https://img.shields.io/badge/docs-borderless.venipa.net-c92a69)](https://borderless.venipa.net/)
[![License](https://img.shields.io/github/license/Venipa/Borderless)](LICENSE)

<a href="https://alternativeto.net/software/borderless/about/?utm_source=badge&utm_medium=referral" target="_blank">
  <img src="https://alternativeto.net/static/badges/badge-wide-color.svg"
       alt="Borderless | AlternativeTo"
       width="284" height="51"
       style="width: 284px; height: 51px;" />
</a>

---

Borderless is a Windows app that makes games and other windows borderless. You add a rule per game, by exe or window title, or straight from your installed games, and Borderless applies it whenever that window is open.

<img width="1100" height="720" alt="Rule page for ELDEN RING with video, input, performance and audio options" src="docs/public/app-screenshot-1.png" />

<img width="1100" height="720" alt="Rule list" src="docs/public/app-screenshot-2.png" />

## Features

### Matching
- By exe name, window title, or both
- Title exact, starts with, contains or regex
- Pick from running apps or choose the exe file
- Turn single rules off, and see which ones are active

### Games and profiles
- Games page with installed games from Steam, Xbox, EA, Epic, GOG, Ubisoft and Windows, as covers or a list, with their rule
- Profiles: named option sets that rules follow, switchable from the tray or a hotkey

### Window and video
- Remove the window frame, and remove it again if the game brings it back
- Always on top
- Fill the monitor, or set a custom position and size
- Choose the monitor per game
- Change resolution and refresh rate while the game runs. You test a mode once before it is used, and your normal one comes back afterwards, also after a crash
- Hide the taskbar while the game is in front

### Input and audio
- Lock the cursor to the game or hide it (Alt+Tab releases it)
- Remove the game's menu bar
- Mute or lower the game in the background, and set its volume in front
- Fade between the two volumes
- Lower other apps, such as music or a browser, while you play

### Performance
- Set process priority and power plan while the game is in front. If another program changes them, Borderless leaves them alone

### App
- Global hotkeys for borderless, cursor lock, game volume, next profile and adding a rule (off by default)
- Tray menu to switch rules or the profile, pause all rules or add one from the last window
- Import and export rules as `.json`
- Start with Windows, close to tray
- Light, dark, or following Windows
- Optional updates from GitHub Releases
- One exe, no .NET runtime needed
- English, German, Spanish, French, Italian, Portuguese, Japanese, Korean, Polish, Ukrainian, Simplified and Traditional Chinese

## Docs

https://borderless.venipa.net (source in [`docs/`](docs/))

## Install

Download the setup from [Releases](https://github.com/Venipa/Borderless/releases/latest).

| Asset | Notes |
| --- | --- |
| `*-win-x64-setup.exe` | Installer |
| `*-win-x64.zip` | Portable single exe |
| `*-win-x64-bundled.zip` | Same as the zip (kept for older updaters) |
| `*-win-x64.msix` | MSIX package. Can be unsigned, and Windows does not install unsigned packages by double-click |

Borderless asks for admin rights when it starts. Without them it cannot change games that run as admin.

## Usage

1. Start Borderless
2. Click **+** and pick the game, or type its title or exe
3. Choose the options and save
4. Leave Borderless running

Rules and settings are stored in `%LocalAppData%\Borderless\`.

## Build

```bash
dotnet build Borderless.App/Borderless.App.csproj -c Release
dotnet run --project Borderless.App/Borderless.App.csproj -c Release
```

Publish (NativeAOT single exe, GitHub channel; needs the "Desktop development with C++" workload):

```bash
dotnet publish Borderless.App/Borderless.App.csproj -c Release -r win-x64 -p:Distribution=GitHub -o publish
```

Store channel (Microsoft Store updates, no GitHub asset download):

```bash
dotnet publish Borderless.App/Borderless.App.csproj -c Release -r win-x64 -p:Distribution=Store -o publish-store
```

Inno Setup:

```bash
ISCC.exe /DMyAppVersion=1.0.0.0 /DMyAppSourceDir=publish installer\Borderless.iss
```

MSIX (from self-contained publish; needs Windows SDK `makeappx`):

```powershell
dotnet publish Borderless.App/Borderless.App.csproj -c Release -r win-x64 --self-contained true -o publish-bundled
.\installer\msix\Build-Msix.ps1 -SourceDir publish-bundled -Version 1.0.0.0 -OutFile Borderless-1.0.0.0-win-x64.msix
```

Optional CI MSIX secrets (repo Settings → Secrets):

| Secret | Purpose |
| --- | --- |
| `MSIX_PACKAGE_IDENTITY_NAME` | Package/Identity/Name from Partner Center |
| `MSIX_PUBLISHER` | Package/Identity/Publisher (`CN=…`), must match the signing cert |
| `MSIX_PUBLISHER_DISPLAY_NAME` | Package/Properties/PublisherDisplayName |
| `MSIX_DISPLAY_NAME` | Package/Properties/DisplayName (+ VisualElements), the reserved Store name |
| `MSIX_PFX_BASE64` | Optional signing cert (base64 PFX) |
| `MSIX_PFX_PASSWORD` | Optional PFX password |

The MSIX step of a release fails without the identity and display name secrets. Local unsigned packages use `Borderless.Dev` as a placeholder.

Release tags: `vMAJOR.MINOR.PATCH.BUILD` (e.g. `v1.0.0.3`). GitHub Actions builds them.

## Stack

- C# 14 / .NET 10 (built with the .NET 11 SDK, see `global.json`), NativeAOT
- [AwAUI](https://github.com/AwAUI/AwAUI) (self-drawn UI, Fluent theme, Mica, tray)
- [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons)
- CommunityToolkit.Mvvm
- Inno Setup + MSIX packaging

### From WPF to AwAUI

Measured 2026-12-18, Release win-x64, same rules, 3 runs each.

| | Old: WPF + WPF-UI (.NET 9) | New: AwAUI (.NET 10, NativeAOT) |
| --- | --- | --- |
| Shipped as | framework-dependent 40 files / 32.4 MB + .NET runtime, or self-contained 428 files / 166.6 MB | one exe, 19.9 MB, no runtime |
| Start to window | 528–665 ms | 93–177 ms |
| Working set | 161–165 MB | 79–97 MB |
| Private memory | 101–110 MB | 86–94 MB |
| Threads | 21 | 68–69 |
| Handles | 682 | 623–660 |
| Startup task | TaskScheduler package (COM wrappers) | `schtasks.exe` + task XML |
| Audio | managed COM interop | raw Core Audio vtable calls, event-driven |

## License

[GPL-3.0](LICENSE) - Venipa
