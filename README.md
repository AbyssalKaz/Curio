[README.md](https://github.com/user-attachments/files/36574475/README.md)
# Curio

A desktop icon organiser for Windows. Keep your desktop clear most of the time, and see everything you have at a glance when you want to.

Curio draws its own icon layer over the wallpaper. Icons can be sorted into groups, such as Games, Launchers, Work, etc. and you switch between them from a interactive bar at the top of the desktop.

![Curio on the desktop](docs/screenshots/desktop.jpg)

| | |
| --- | --- |
| ![Sorter](docs/screenshots/sorter.jpg) | ![Game completion](docs/screenshots/completion.jpg) |
| The sorter, for putting icons into sets | Achievement progress and completion for every game |
| ![Folder](docs/screenshots/folder.jpg) | ![Sets](docs/screenshots/sets.jpg) |
| Folders open in a frosted glass popup | Hover the line at the top to switch sets |

[Download the latest release](https://github.com/AbyssalKaz/Curio/releases/latest)

## Features

**Sets and placement**
- Any number of sets, each with its own icons and sort order
- Free placement right up to the screen edges, or snap to a grid
- Optional alignment while dragging: icons line up with their neighbours and keep even gaps. Hold Shift to place freely
- Line up selected icons in an even row, column or block
- Folders that open with a smooth popup, optionally on hover
- Undo, automatic backups, lock icons in place, double-click the desktop to hide everything

**Look**
- Frosted glass panels, themes and a highlight colour
- A banner of the app under the pointer in the top-left corner, with the game's logo
- Change any app's icon, logo and background, from SteamGridDB, Steam or your own files
- The full Windows right-click menu alongside Curio's own

**Games**
- Works with [Game Hub](https://github.com/AbyssalKaz/GameHub): new games show up by themselves, and playtime and recently played are shared
- Tracks playtime for every game, even when Game Hub is closed
- Completion tracking with marks on icons (in progress, finished, 100%) and a completion window
- Achievement progress read from Steam's own files and from games' local save files, with lists from Steam for games bought elsewhere and built-in lists for some games that aren't on Steam
- Your own goals for games with no achievements, or paste a list from a website
- Nine progress bar styles

## Requirements

- Windows 10 or 11, with .NET Framework 4.8 (built in)
- [Visual Studio Build Tools](https://visualstudio.microsoft.com/downloads/#build-tools-for-visual-studio) with the ".NET desktop build tools" workload, to compile

## Getting started

1. Download or clone this repository.
2. Build it:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   ```

3. Run `bin\Curio.exe`. It installs itself to `%LOCALAPPDATA%\Programs\Curio` and can start when you sign in.

Opening a newer `Curio.exe` replaces the running one and keeps your layout. Your settings are kept in `%APPDATA%\Curio`.

## Privacy

Curio only goes online to look up artwork and achievement lists, and only sends a game's name or Steam number. Turn both off in Curio settings. A SteamGridDB key is read from Game Hub's settings when present and is sent only to SteamGridDB.

## Notes

Windows Defender may flag a freshly built, unsigned Curio as a false positive. If it does, you can [report it to Microsoft](https://www.microsoft.com/wdsi/filesubmission).


## Credits
User Interface was created using Claude, an AI model made by Anthropic.
Functions & Backend of Curio was written almost entirely by Nympth/AbyssalKaz (Repo Host)

## License

MIT
