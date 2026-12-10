# Contributing

Thanks for having a look! Small and focused changes are the easiest to say yes to.

## Build and try

```powershell
.\build.ps1 -Test
```

This makes `bin\Pinchdeck.exe` with the C# compiler that ships with Windows and runs the tests. That compiler speaks **C# 5**, so no `$"..."`, `?.` or `out var`.

To try your build without installing it, start `bin\Pinchdeck.exe` and choose **Run without installing**. If another copy is running, end it first with `Pinchdeck.exe --quit`.

## Where things are

| File | What it does |
| --- | --- |
| `src/Program.cs` | Start, command line, talking to the copy that is already running |
| `src/LauncherWindow.cs` | The launcher: opening, closing, pages, mouse, keyboard, menus |
| `src/SettingsSheet.cs` | The settings |
| `src/Tile.cs`, `src/Styles.cs` | One icon; the look of everything else |
| `src/Model.cs` | What counts as an app, search, saved order |
| `src/Catalog.cs` | Reads the list of apps and their icons from Windows, the glass background |
| `src/Gestures.cs` | Decides what four fingers are doing. No Windows calls, easy to test |
| `src/Touchpad.cs` | Reads the fingers from the touchpad |
| `src/WindowsGestures.cs` | Keeps Windows' own four-finger gestures out of the way |
| `src/Setup.cs` | Install, update, uninstall |
| `src/Lang.cs` | All texts |

## Common changes

**An app is missing, or junk gets in.** The rules are in `Classifier` in `src/Model.cs`. Please add a line to `Classify()` in `tests/Tests.cs` with the name and the target of the shortcut.

**A translation.** One line per text in `src/Lang.cs`, one column per language. The tests check that nothing is missing. For a new language also add its code and name at the top.

**The pinch is not recognized, or fires by accident.** Set `debug=1` in `%LOCALAPPDATA%\Pinchdeck\settings.txt` and restart Pinchdeck. Every touch with four fingers then leaves one line in `log.txt`, in millimetres. Those lines are exactly what a good bug report needs. They contain no keystrokes and no app names.

## The pictures

They are drawn by the real launcher with made-up apps, so they never show anybody's computer.

```powershell
python tools\make_wallpapers.py art; .\build.ps1 -Demo; .\bin\Pinchdeck.Demo.exe art frames; python tools\make_media.py frames docs
```
