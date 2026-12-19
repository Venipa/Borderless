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

Windows desktop app that keeps games and other windows in borderless (and related) layouts. Match by window title and/or executable, then re-apply styles while Borderless is running — useful when a title already runs borderless, fights chrome, or needs extra input/audio rules.

<img width="1100" height="720" alt="Rule page for ELDEN RING with video, input, performance and audio options" src="docs/public/app-screenshot-1.png" />

<img width="1100" height="720" alt="Rule list" src="docs/public/app-screenshot-2.png" />


## Features

### Matching
- Match by exact window title and/or executable name
- Optional title **regex**
- Match condition: **Both** (all filled fields), **And** (title + exe required), or **Or**
- Live process picker when adding/editing a rule, or choose the exe file
- Per-rule enable/disable and live status (idle / active / error)

### Window & video
- Force **borderless** chrome (re-asserted if the app restores borders)
- **Always on top**
- **Expand / max size** to the current monitor, or to one chosen per rule on a map of your monitors
- **Custom position and size**
- **Resolution and refresh rate** of the chosen monitor while the game runs; only modes you tested and kept are used, and your normal one comes back afterwards, also after a crash
- **Hide the taskbar** on the game's monitor while it is in front

### Input & audio
- **Lock cursor** to the focused window (Alt+Tab releases)
- **Hide cursor** while focused (Alt+Tab restores)
- **Remove game menus** (window menu bar) while the rule is active
- **Game volume**: mute the game or lower it while it is not in front, and optionally set its level while in front; mixer changes made in the background are kept, and levels come back after a crash
- **Lower other apps** you pick (music, browser) while a game is in front
- **Process priority and power plan** while a game is in front; a value another program sets meanwhile is left alone
- **Fades** between the two levels (Short / Medium / Long), starting the moment focus changes
- **Global hotkeys** (off by default) to switch borderless, cursor lock or game volume for the game in front, or add a rule for it; a short note over the game confirms the change

### App
- Fluent UI ([AwAUI](https://github.com/AwAUI/AwAUI)), system tray, start with Windows, close to tray
- **Light and dark mode**, following Windows
- **Tray menu**: switch single rules, pause all rules, add a rule from the last window
- **Import / export** rules as a `.json` file
- **Defaults** page for new-rule presets
- Optional **GitHub Releases** updater: dialog and/or sidebar hint, download now or install after exit
- Single native exe (NativeAOT), no .NET runtime needed: portable zip, installer and MSIX
- UI languages: English, German, Spanish, French, Italian, Portuguese, Japanese, Korean, Polish, Ukrainian, Simplified Chinese, Traditional Chinese

## Docs

User docs: https://borderless.venipa.net/

Source lives in [`docs/`](docs/) (Fumadocs + static GitHub Pages).

## Install

1. Download the setup from [Releases](https://github.com/Venipa/Borderless/releases/latest).

| Asset | Notes |
| --- | --- |
| `*-win-x64-setup.exe` | Installer |
| `*-win-x64.zip` | Portable single exe |
| `*-win-x64-bundled.zip` | Same as the zip (kept for older updaters) |
| `*-win-x64.msix` | MSIX. Unsigned unless CI signing secrets are set; sideload / trust publisher cert. |

Run as admin so other windows can be restyled.

## Usage

1. Start Borderless
2. Add a rule (pick a process or enter title / exe; optional regex and match condition)
3. Set options (borderless, expand, input, background audio, etc.)
4. Leave it running; matching windows are re-applied about once per second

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
| `MSIX_PUBLISHER` | Package/Identity/Publisher (`CN=…`) — must match signing cert |
| `MSIX_PUBLISHER_DISPLAY_NAME` | Package/Properties/PublisherDisplayName |
| `MSIX_DISPLAY_NAME` | Package/Properties/DisplayName (+ VisualElements) — reserved Store name |
| `MSIX_PFX_BASE64` | Optional signing cert (base64 PFX) |
| `MSIX_PFX_PASSWORD` | Optional PFX password |

Release MSIX step fails if the identity / display-name secrets are missing. Local unsigned packs use inert `Borderless.Dev` placeholders.

Release tags: `vMAJOR.MINOR.PATCH.BUILD` (e.g. `v1.0.0.3`). CI builds them in GitHub Actions.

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
