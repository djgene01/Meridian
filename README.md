<p align="center">
  <img src="https://raw.githubusercontent.com/djgene01/Meridian/main/docs/icon.png" width="96" alt="Meridian icon">
</p>

<h1 align="center">Meridian</h1>

<p align="center"><b>A clean, dark or light desktop shell for Windows 11.</b></p>

<p align="center">
  <a href="https://github.com/djgene01/Meridian/releases/latest"><img src="https://img.shields.io/github/v/release/djgene01/Meridian" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="MIT license"></a>
  <img src="https://img.shields.io/badge/platform-Windows%2011%20x64-0078d4" alt="Windows 11 x64">
</p>

Meridian puts its own bar, launcher and panels in place of the Windows taskbar while it runs, and gives the taskbar back
when it stops. It does not replace Explorer: file windows, the desktop and its icons stay as they are. It is one program
written in C# on .NET 10, drawn with [CushtyUI](https://github.com/Geevo/CushtyUI) and compiled to native code.

![The bar, the launcher, quick settings and the load panel](https://raw.githubusercontent.com/djgene01/Meridian/main/docs/meridian.png)

*The bar along the top, with the launcher, quick settings and the load panel laid out below it. The data is made up.*

## What it does

| | |
|---|---|
| **Bar** | On every screen. Pinned and running apps, live window previews, virtual desktops, what is playing, tray icons, network, sound, battery and clock. |
| **Launcher** | Finds apps, files, Windows settings and commands, works out sums as you type, and can hand a search to Google in your browser. |
| **All windows** | Every open window, live, with your virtual desktops: add, switch and close them. |
| **Quick settings** | Media, volume and outputs, volume per app, brightness, Wi-Fi, Bluetooth, microphone, dark mode, keep awake, lock and power. |
| **Load** | Processor, network, memory, drives and the busiest programs. |
| **Calendar** | A month view, and Meridian's own notices. |
| **Settings** | Dark, light or as Windows; bar on one screen or all; which keys it takes; start with Windows. |

The amber mark along the top edge of the bar is the time of day, from midnight on the left to midnight on the right.

## Install

1. Download `Meridian-1.0.0-win-x64.zip` from the [latest release](https://github.com/djgene01/Meridian/releases/latest).
2. Extract it anywhere and run `Meridian.exe`. There is nothing to install, and .NET is not needed.

The program is not signed, so Windows SmartScreen may warn the first time: choose *More info*, then *Run anyway*.

**To stop it,** press the Windows key, type `quit` and press Enter. The Windows taskbar comes back, also when Meridian is
ended in Task Manager. **To remove it,** turn off *Start with Windows* if you turned it on, quit, then delete the folder
and `%LOCALAPPDATA%\Meridian`.

## Keys

| Key | What it does |
|---|---|
| Windows key | Opens the launcher |
| Win+Tab | All windows |
| Enter / Ctrl+Enter / Ctrl+P | In the launcher: open / open as administrator / pin |
| Escape | Closes the open panel |

On the bar: click an app to open, minimise or bring it back, middle-click for another window, right-click for its menu,
drag to reorder. Both Windows keys can be given back to Windows in the settings.

## Good to know

- Windows 11 (64-bit Intel or AMD) only.
- Windows' own notifications are not collected in the calendar panel; they appear as usual.
- *Sleep*, *Sign out*, *Restart* and *Shut down* act at once, without asking. Save your work first.
- This is a first release, tried on one computer with three screens. The power actions, the Wi-Fi, Bluetooth and
  brightness switches, and unplugging a screen while it runs have not been tested yet. Please open an issue if
  something is off.
- Settings are kept in `%LOCALAPPDATA%\Meridian\settings.json`; errors go in a log beside it. Meridian has no
  telemetry.

## Build from source

You need the .NET 10 SDK. The release build also needs Visual Studio's *Desktop development with C++*.

```powershell
git clone https://github.com/djgene01/Meridian.git
cd Meridian
dotnet run --project src/Meridian      # a debug build
.\publish.ps1                          # the release build, in the Meridian folder
```

- `src/Meridian/Shell*.cs` hold what the shell knows and does, `Services` read the computer, `Ui` draws the bar and
  panels, and `Native` has the Windows calls.
- `bash tools/look.sh "wait 2; shot bar.png"` runs the debug build off screen and takes a picture, without touching the
  desktop. Put `MERIDIAN_SAMPLE=1` in front of it for made-up data.
- `tools/icon.py` draws the icon (needs Pillow).

## License

Meridian is released under the [MIT License](LICENSE).

It is built on [CushtyUI](https://github.com/Geevo/CushtyUI) by Geevo, which is MIT licensed and includes parts under
MPL-1.1. CushtyUI's license is in [`licences`](licences), and its third-party notices come with every download.
