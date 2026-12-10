<div align="center">

<img src="docs/logo.png" width="120" alt="">

# Pinchdeck

**Launchpad for Windows.**<br>
Every app you have, one pinch away.

[![Download](https://img.shields.io/github/v/release/philip-automation/pinchdeck?label=Download&style=for-the-badge&color=7A5CFF&logo=windows11&logoColor=white)](https://github.com/philip-automation/pinchdeck/releases/latest/download/Pinchdeck.exe)

[![Build](https://img.shields.io/github/actions/workflow/status/philip-automation/pinchdeck/build.yml?label=build&color=2db56a)](https://github.com/philip-automation/pinchdeck/actions/workflows/build.yml)
![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-3f8cff)
[![MIT](https://img.shields.io/badge/license-MIT-ff7a9c)](LICENSE)
&nbsp;·&nbsp; [Русский](README.ru.md)

<img src="docs/pinch.webp" width="860" alt="Four fingers pinch on a touchpad and the screen turns into a grid of apps">

</div>

Pinch four fingers on the touchpad and the whole screen turns into one clean grid of your apps. Type a letter, press Enter, done. Spread your fingers and you are back where you were.

No touchpad? A click on the taskbar or <kbd>Win</kbd> <kbd>Alt</kbd> <kbd>A</kbd> does the same.

## Get it

1. **[Download Pinchdeck.exe](https://github.com/philip-automation/pinchdeck/releases/latest/download/Pinchdeck.exe)**. One file, about 340 KB.
2. Open it and press **Install**. No administrator rights, no restart.
3. Pinch.

<details>
<summary><b>Windows says it "protected your PC"?</b></summary>
<br>

That message appears for every new program without a paid signing certificate, and Pinchdeck does not have one. Choose **More info**, then **Run anyway**.

You don't have to take my word for it. Each release is built by GitHub from the code you see here, and you can check that your file is the one it built:

```powershell
gh attestation verify Pinchdeck.exe --repo philip-automation/pinchdeck
```

</details>

## What you get

<table>
<tr>
<td width="50%"><img src="docs/drag.webp" alt="An icon is dragged to a new place and the others make room"></td>
<td><h3>Your order</h3>Drag icons wherever you like and the others make room. Or leave it alone and everything stays sorted from A to Z.</td>
</tr>
<tr>
<td><img src="docs/search.webp" alt="Typing music leaves only the matching apps"></td>
<td><h3>Just start typing</h3>A letter or two is usually enough. It even understands you when the keyboard is in the wrong language: <code>сщву</code> finds Code.</td>
</tr>
<tr>
<td><img src="docs/new-app.webp" alt="A newly installed app appears in the grid with a blue dot"></td>
<td><h3>Always up to date, never cluttered</h3>Install something and it shows up by itself with a small blue dot. Uninstall it and it's gone. Uninstallers, readmes, help files and website links never get in.</td>
</tr>
<tr>
<td><img src="docs/apps.webp" alt="The list of apps with a switch next to each one"></td>
<td><h3>You have the last word</h3>Hide what you don't need. Add anything you do: a portable app, a game, a folder, a document.</td>
</tr>
<tr>
<td><img src="docs/glass.webp" alt="The launcher over three different wallpapers"></td>
<td><h3>Made of your own screen</h3>The glass takes its colours from whatever is behind it, so it fits every wallpaper. Labels stay readable on all of them.</td>
</tr>
</table>

## Make it yours

<img src="docs/settings.webp" alt="Settings: touchpad pinch, keyboard shortcut, start with Windows, icon size, language">

The gear in the corner has everything: turn the **pinch** on or off, pick your own **shortcut**, choose the **icon size** and one of nine **languages**.

| To do this | Do that |
| --- | --- |
| Open or close | Pinch or spread four fingers, <kbd>Win</kbd> <kbd>Alt</kbd> <kbd>A</kbd>, or click the icon |
| Find an app | Start typing, then <kbd>Enter</kbd> |
| Turn the page | Swipe with two fingers, scroll, or <kbd>Ctrl</kbd> <kbd>←</kbd> <kbd>→</kbd> |
| Hide, uninstall, run as administrator | Right-click an app |
| Add an app, file or folder | Right-click an empty spot, or drop it on `Pinchdeck.exe` |
| Keep it in the taskbar | Right-click Pinchdeck in Start, then **Pin to taskbar** |

## Good to know

**Is it private?** Yes. Pinchdeck has no code that goes online: no account, no telemetry, no update checks. Your settings are two small text files in `%LOCALAPPDATA%\Pinchdeck`.

**Which computers?** Windows 11, and Windows 10 from version 1903. It is developed and tested on Windows 11, so if you run 10, [tell me how it goes](https://github.com/philip-automation/pinchdeck/issues). The pinch needs a precision touchpad, which most laptops of the last years have.

**The pinch also minimizes my windows.** Windows has its own four-finger gestures. On Windows 11 Pinchdeck asks for those touches while the pinch is on and does the usual swipes itself. Should both still react, open Windows **Settings → Bluetooth & devices → Touchpad → Four-finger gestures** and set the swipes to **Nothing**.

**Does it keep running?** Yes, in the background, so that it opens at once. While it is hidden it uses next to no processor time and about 10 MB of RAM. The prepared icons and pictures (some 300 MB) are handed to Windows, which can move them out of the way when something else needs the space. A pinch does not open it over a game in exclusive full-screen mode.

**How do I remove it?** Like any app: **Settings → Apps → Installed apps → Pinchdeck → Uninstall**. Nothing stays behind.

## Build it yourself

You already have the compiler: it is part of Windows. No Visual Studio, no SDK, no packages.

```powershell
git clone https://github.com/philip-automation/pinchdeck
```

```powershell
.\pinchdeck\build.ps1 -Test
```

It is plain C# and WPF, about a dozen short files. [CONTRIBUTING.md](CONTRIBUTING.md) shows you around.

## Help it grow

Found a bug or miss something? [Open an issue](https://github.com/philip-automation/pinchdeck/issues). A clumsy translation? Every text is one line in [`src/Lang.cs`](src/Lang.cs).

And if Pinchdeck makes your day a little nicer, a ⭐ helps other people find it.

---

<sub>[MIT License](LICENSE). Not affiliated with Apple or Microsoft. Launchpad and macOS are trademarks of Apple Inc., Windows is a trademark of Microsoft. The apps in the pictures are made up.</sub>
