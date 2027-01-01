<p align="center">
  <img src="https://raw.githubusercontent.com/djgene01/Meridian/main/docs/icon.png" width="96" alt="Meridian icon">
</p>

<h1 align="center">Meridian</h1>

<p align="center"><b>A clean, fast desktop shell for Windows 11, with themes from the past and widgets your AI agent can make.</b></p>

<p align="center">
  <a href="https://github.com/djgene01/Meridian/releases/latest"><img src="https://img.shields.io/github/v/release/djgene01/Meridian" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="MIT license"></a>
  <img src="https://img.shields.io/badge/platform-Windows%2011%20x64-0078d4" alt="Windows 11 x64">
</p>

<p align="center">
  <a href="https://github.com/djgene01/Meridian/releases/download/v1.2.0/meridian-promo-16x9.mp4"><img src="https://raw.githubusercontent.com/djgene01/Meridian/main/docs/meridian.webp" width="800" alt="Start menus in several of Meridian's themes; follow the link for the full video"></a><br>
  <a href="https://github.com/djgene01/Meridian/releases/download/v1.2.0/meridian-promo-16x9.mp4">Watch the full video</a> (29 seconds, made-up data)
</p>

<p align="center">If you like it, a star on GitHub helps others find it.</p>

Meridian puts its own bar, start menu, panels and desktop in place of the Windows ones while it runs, and gives them back
when it stops. It does not replace Explorer: file windows stay as they are, and the Windows desktop is still there
underneath, with its icons and wallpaper unchanged. It is one program written in C# on .NET 10, drawn with [CushtyUI](https://github.com/Geevo/CushtyUI) and compiled to native code.
Meridian is an independent project and is not affiliated with or endorsed by Microsoft.

![The bar along the bottom with the start menu and quick settings](https://raw.githubusercontent.com/djgene01/Meridian/main/docs/meridian.png)

*The Meridian theme: the start menu, quick settings and the bar. The apps and the data are made up.*

## What it does

| | |
|---|---|
| **Bar** | On every screen. Pinned and running apps, live window previews, virtual desktops, what is playing, tray icons, network, sound, battery and clock. Pinned apps that aren't open can go in a drawer. |
| **Start menu** | Finds apps, files, Windows settings and commands, works out sums (`12*7`) and conversions (`5 km in miles`) as you type, starts timers (`timer 10 tea`), and can hand a search to Google in your browser. |
| **Run window** | Win+R. Keeps the commands you run, so you can find and pin them; runs them as administrator when asked. |
| **Music** | Plays the songs in your Music folder, or one you choose, with search, shuffle and repeat. It only reads them. |
| **Desktop** | Your own files and shortcuts, with their pictures and names in the theme's style, on every screen. Open, drag, rename, cut, copy, paste and delete them, or drop files in from a file window. |
| **Wallpaper** | A drawn one for every theme, a picture of your own, a folder that changes by itself, or the same as Windows. A picture can be redrawn in the theme's colours, and each screen can have its own. |
| **Widgets** | Small panels on the desktop with live figures, made for you by an AI agent: ask for a currency converter and it appears. |
| **All windows** | Every open window, live, with your virtual desktops: add, switch and close them. |
| **Window zones** | Right-click an app on the bar to put its window in a half, a third, two thirds or a quarter of the screen. |
| **Quick settings** | Media, volume and outputs, volume per app, brightness, Wi-Fi, Bluetooth, microphone, dark mode, keep awake, lock and power. |
| **Load** | Processor, network, memory and drives, and a summary of the top 20 apps by processor or memory. |
| **Calendar** | A month view, timers that count down on the bar, and Meridian's own notices. |
| **Settings** | Twelve themes, their start menu and start button, names beside the icons, bar on one screen or all, which keys it takes, start with Windows. |

The amber mark along the inner edge of the bar is the time of day, from midnight on the left to midnight on the right.

## Themes

| Theme | Where it comes from |
|---|---|
| **Meridian** | The shell's own look, light or dark, with a choice of accent |
| **Phosphor** | A green text terminal, 1978 |
| **Amber** | An amber text terminal, 1983 |
| **One bit** | The first Macintosh, 1984 |
| **Four colours** | The Amiga's Workbench, 1985 |
| **Chiselled** | Windows 95 |
| **Harbour** | Windows 98 |
| **Meadow**, **Meadow olive**, **Meadow silver** | Windows XP, 2001, in three colours |
| **Lagoon** | Windows 7, 2009 |
| **Slate** | Windows 10, 2015 |

![The desktop, bar and start menu in all twelve themes](https://raw.githubusercontent.com/djgene01/Meridian/main/docs/themes.png)

Pick one in the settings; it changes at once, desktop and icons included, and each theme remembers its own wallpaper. The
themes are drawn from scratch after those systems and contain none of their files, pictures or fonts. Meridian is not
connected to the companies that made them.

**Start menus and start button.** Each theme brings its own menu: a search over every app, one column with submenus to
the side, two columns as in 2001 or 2009, or a list beside tiles. You can choose another menu for any theme, change the
word on the start button, or give it a picture of your own: a PNG, or a strip of three frames for rest, hover and pressed.

![The top 20 summary, the Run window and the music player](https://raw.githubusercontent.com/djgene01/Meridian/main/docs/more.png)

## Widgets and themes from an AI agent

<img src="https://raw.githubusercontent.com/djgene01/Meridian/main/docs/widgets.png" align="right" width="320" alt="A currency converter and a weather widget on the desktop">

Meridian has a [Model Context Protocol](https://modelcontextprotocol.io) (MCP) server built in, so an agent on your computer can make widgets and
themes for it. A theme of its own can choose the start menu, paint the start button (or give it a picture), and restyle
parts such as the bar and title strips, starting from one that comes with Meridian. Connect one, then ask in your own words:

> Create a currency converter widget in Meridian for me.

> Make me a calm dark green theme in Meridian, with an amber accent. I want to use it now.

The agent sees a picture of its work before it saves, and what it saves appears at once.

**To connect one,** open *Widgets and agents* in the settings and copy the line for your agent; it already has the right path in it.

| Agent | How |
|---|---|
| Claude Code | `claude mcp add --scope user meridian -- "C:\path\to\Meridian.exe" --mcp` |
| OpenAI Codex | `codex mcp add meridian -- "C:\path\to\Meridian.exe" --mcp` |
| Others that start local MCP servers | The `mcpServers` text from the settings |

Clients that only accept a web address, such as ChatGPT in the browser, cannot connect.

**What an agent can do through it:** list, preview, save and remove widgets and added themes, and choose the theme. The twelve
built-in themes cannot be changed. It gets no access to your files, windows or other settings.

**What a widget can do:** show text, figures, charts and lists; take input; and read public web addresses over https, at
most 60 times an hour each. It is a description that Meridian draws, not a program: it contains no scripts, and cannot reach
your files or your own network. A widget does send what its web address asks for to that site, which is named at the bottom of the widget.

Drag a widget to move it; right-click it for its menu. Removed widgets and themes go to a `removed` folder in
`%LOCALAPPDATA%\Meridian`.

<br clear="right">

## Download

You need Windows 11 (64-bit Intel or AMD). .NET is not needed. Both downloads are on the
[latest release](https://github.com/djgene01/Meridian/releases/latest).

- **Installer (recommended):** `Meridian-1.2.0-win-x64.msi`. It installs for you only, needs no administrator, adds a
  Start menu entry, and does not start Meridian unless you tick the box.
- **Portable:** `Meridian-1.2.0-win-x64.zip`. Extract it anywhere and run `Meridian.exe`.

Neither is signed, so Windows SmartScreen may warn the first time: choose *More info*, then *Run anyway*. The SHA-256 of
each download is in `SHA256SUMS.txt` on the release.

**Upgrading.** Run the newer installer. It closes the installed copy first; start Meridian again afterwards. Your
settings are kept. With the zip, quit the old copy, then extract and run the new one.

**Moving from the zip to the installer.** Quit the zip copy first. If it started at sign-in, turn *Start with Windows*
on again in the installed copy.

**To stop it,** press the Windows key, type `quit` and press Enter. The Windows taskbar comes back, also when Meridian is
ended in Task Manager.

**To uninstall,** use *Settings > Apps > Installed apps > Meridian*. For the zip, turn off *Start with Windows* if you
turned it on, quit, and delete the folder. Either way your settings stay in `%LOCALAPPDATA%\Meridian`; delete that
folder too if you don't want them.

## Keys

| Key | What it does |
|---|---|
| Windows key | Opens the start menu |
| Win+Tab | All windows |
| Win+R | The Run window |
| Enter / Ctrl+Enter / Ctrl+P | In the start menu: open / open as administrator / pin |
| Escape | Closes the open panel |

On the bar: click an app to open, minimise or bring it back, middle-click for another window, right-click for its menu,
drag to reorder. The Windows key, Win+Tab and Win+R can each be given back to Windows in the settings.

On the desktop: arrow keys or typing a name choose an icon, Enter opens it, F2 renames, Delete sends it to the Recycle
Bin, and Ctrl+A, X, C and V do what they do in a file window. Right-click for the rest.

## Good to know

- The first time, icons take the places they have on the Windows desktop. After that Meridian keeps its own, and moving
  them never changes the Windows desktop. Prefer the Windows desktop? Turn off *Meridian's desktop* in the settings.
- The files on the desktop are your real ones: what you rename, move or delete there is renamed, moved or deleted.
- Windows 11 (64-bit Intel or AMD) only.
- The installer and the program are not signed.
- The round start button stays inside the bar; it does not stand out above it.
- The Run window keeps your commands on this computer in plain text.
- Windows' own notifications are not collected in the calendar panel; they appear as usual.
- *Sign out*, *Restart* and *Shut down* ask first. *Sleep* acts at once.
- Timers last until Meridian is closed; they are not kept for the next start.
- Meridian is young, and has been tried on one computer with three screens. The power actions, the Wi-Fi, Bluetooth and
  brightness switches, and unplugging a screen while it runs have not been tested yet. Please open an issue if
  something is off.
- Memory use grows with the number of screens: about 550 to 600 MB with three.
- Settings are kept in `%LOCALAPPDATA%\Meridian\settings.json`; errors go in a log beside it. Meridian has no
  telemetry.

## Build from source

You need the .NET 10 SDK. The release build also needs Visual Studio's *Desktop development with C++*.

```powershell
git clone https://github.com/djgene01/Meridian.git
cd Meridian
dotnet run --project src/Meridian      # a debug build
.\publish.ps1                          # the release build, in the Meridian folder
.\installer\build.ps1                  # the MSI from that folder, in the release folder
```

The installer is built with [WiX Toolset](https://wixtoolset.org) 5.0.2 (MS-RL), which NuGet fetches for the build;
nothing is installed on your computer for it.

- `src/Meridian/Shell*.cs` hold what the shell knows and does, `Services` read the computer, `Ui` draws the bar and
  panels, and `Native` has the Windows calls.
- `bash tools/look.sh "wait 2; shot bar.png"` runs the debug build off screen and takes a picture, without touching the
  desktop. Put `MERIDIAN_SAMPLE=1` in front of it for made-up data.
- `tools/icon.py` draws the icon (needs Pillow).

## License

Meridian is released under the [MIT License](LICENSE).

It is built on [CushtyUI](https://github.com/Geevo/CushtyUI) by Geevo, which is MIT licensed and includes parts under
MPL-1.1. CushtyUI's license is in [`licences`](licences), and its third-party notices come with every download.
