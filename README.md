# Trixie

**Early access, version 2.0.0.0.** An HTML, CSS and TypeScript editor for Windows.
Write pages, drop in ready-made elements, preview instantly, and open the live result on your phone.

<!-- Add a screenshot here: ![Trixie](docs/screenshot.png) -->

Full guide with every feature, shortcut and tip: [docs/Trixie-2.0.0.0-alpha-Patch-Notes.pdf](docs/Trixie-2.0.0.0-alpha-Patch-Notes.pdf)

## How it works

A website is a few HTML pages that share **one CSS file**. Each HTML page gets its own tab, and a single stylesheet tab holds every style. Insert buttons drop HTML at your cursor and add the matching CSS to the shared stylesheet once, never twice.

## Features

- **Code editor:** HTML and CSS highlighting, line numbers, auto-complete, auto-close tags, auto-indent, word wrap, zoom shown as a percentage
- **Pages and projects:** one tab per HTML page, one shared CSS file, open a whole folder, save one or all
- **Insert panel:** navbars (dark and light), grids and column rows, cards, sliders, carousels, lists
- **Preview:** built-in WebView2 preview (F12)
- **Live server:** a Python server shows a temporary copy of your site to a phone or tablet on the same Wi-Fi. It updates and reloads on every keystroke, even before you save, and follows the HTML tab you are editing
- **Diagnostics:** Python runs inside the app and checks your HTML and CSS automatically as you type
- **Interface:** sliding side, settings and bottom panels, status light for the server, settings that are remembered

## Shortcuts

| Keys | Action |
|---|---|
| Ctrl+S | Save the current file |
| Ctrl+Shift+S | Save all files |
| Ctrl+Alt+X | Open a file |
| Ctrl+Shift+A | Open a project folder |
| Ctrl+H / Ctrl+Shift+H | Next page / previous page |
| Ctrl+G | Show the CSS tab |
| Ctrl+Alt+Z | Slide the insert and settings panels |
| Ctrl+Alt+D | Slide the bottom panel |
| F12 | Preview, or return to the editor |
| Ctrl+Alt+A | Remove extra div tags |
| Ctrl+Space | Auto-complete |

Only Ctrl+Z, Ctrl+C and Ctrl+V are left to the editor itself.

## Requirements

- Windows 10 or 11
- To build: the **.NET 11 SDK** and Visual Studio 2022 or newer with the ".NET desktop development" workload
- **Python 3** for diagnostics and the live server. Trixie finds it automatically. If there is none, it offers to install the latest with winget (needs winget, which comes with current Windows)
- The WebView2 runtime (included with current Windows and Edge)

## Build

```
git clone <this repository>
cd Trixie-final
dotnet build
```

Or open `Trixie-final.slnx` in Visual Studio and press F5. NuGet packages (WebView2, pythonnet, Scintilla.NET) restore automatically.

## Live server

Press F12 once to start it. Open `http://localhost:8080/` on this PC, or `http://<your-pc-ip>:8080/` on a phone on the same Wi-Fi. The port can be changed, and the server switched off, in the Settings panel.

## Known limitations (early access)

- Nothing is saved automatically, so unsaved work can be lost if the app crashes
- The phone server only works on the same network
- The install-Python-if-missing path is new and lightly tested; if it fails, install Python from python.org and restart
- Python.NET may not support the very newest Python release yet
- If you stop the app from Visual Studio, an old Python server can be left running; Trixie closes it on the next start

## Sample website

`website-sample/` holds a small example site (home and about pages with one shared stylesheet) built with Trixie.

## License

MIT, see [LICENSE](LICENSE).
