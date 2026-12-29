# Gladiators Plus

[![Download](https://img.shields.io/github/v/release/skw-1337/gladiators-plus?label=download&color=00b8c4)](https://github.com/skw-1337/gladiators-plus/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/skw-1337/gladiators-plus/total?color=555)](https://github.com/skw-1337/gladiators-plus/releases)
[![CI](https://github.com/skw-1337/gladiators-plus/actions/workflows/ci.yml/badge.svg)](https://github.com/skw-1337/gladiators-plus/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-555)](LICENSE)

**Play The Gladiators: Galactic Circus Games (2002) on Windows 10 and 11.** A free launcher and unofficial patch for the
real-time strategy game by Eugen Systems and Arxel Tribe: it fixes the crashes at start and the black screen, adds borderless
full screen, and installs the game from its original CDs.

**[Download the ZIP](https://github.com/skw-1337/gladiators-plus/releases/latest)**, extract it all, start `GladiatorsPlus.exe`. Nothing to install. You need your own copy of the game.

![The Gladiators launcher: single player, local network, Internet, fixes and display settings](docs/gladiators-plus.png)

**Français** : lanceur et patch non officiel pour jouer à The Gladiators sur Windows 10 et 11. Versions 1.0 et 1.1 testées.<br>
**Русский** : лаунчер и неофициальный патч для игры «Гладиаторы» (The Gladiators, Руссобит-М, 2003) на Windows 10 и 11. Русская версия 1.2 запускается.<br>
**日本語** : The Gladiators（2003年、ナツメ）を Windows 10 / 11 で動かすための非公式ランチャーです。日本語版は CD からインストールできますが、起動は未確認です。

[What it fixes](#what-it-fixes) · [Install](#install) · [Install from CD](#install-from-cd) · [Which case are you in?](#which-case-are-you-in) · [Languages](#languages) · [Windows warning](#windows-warning) · [Report a problem](https://github.com/skw-1337/gladiators-plus/issues)

## What it fixes

| Problem on a modern PC | Fix |
|---|---|
| Crash at start (access violation at address 0) | The game needs `d3drm.dll`, which Windows no longer ships. A small replacement, written from scratch, comes in the ZIP (`game-files`). |
| Random crash while loading (about 1 start in 6) | The game's memory manager gives back memory that is still in use. The replacement DLL turns that off, in memory only. |
| Black screen for 15 seconds or more after choosing a mode | The game asks every window for its title and waits for one of Windows' own that never answers. The title is now read without waiting. |
| Freeze at start without a Direct3D 8 wrapper | **dgVoodoo 2** (Direct3D 11), with 256 MB of video memory: the game reads more than 2 GB as a negative number. |
| The picture stays in a small window | Borderless full screen, checked while the game runs. |
| A flickering square around the mouse pointer | The game draws a glow that its small cursor image cuts off. It is removed; *FIXES > SQUARE CURSOR* brings it back. |
| Settings cannot be saved in `Program Files` | The launcher copies the game to a normal folder; the original installation is kept. |

No original game file is changed, unless you change version, which can be undone. Everything added can be removed from **FILES AND LOG**.

### Unofficial patch

The random crash, black screen and cursor fixes form an unofficial patch for 1.0, 1.1 and 1.2 alike. The **FIXES** page turns each one
on or off; they work in memory, so no original file changes. It is not the official 1.2: that patch only adds multiplayer
features (return to the menu, passwords, co-op maps...), and none of them are included here. The fixes have been seen working in 1.0, 1.1 and the Russian 1.2.

![Unofficial patch page: each fix can be turned on or off](docs/fixes.png)

### You can always go back

The launcher saves each version of the game it sees, in any language, and remembers which ones started on your PC. If a patch
does not start, the first page offers **BACK TO** the last good version. *change version* lists them all. Nothing is deleted,
and a change cut short is completed the next time the launcher opens. **Open the launcher once before you install a patch**, so
that your current version is saved.

### Made for playing without worries

- **Saves are protected.** Before each start, the launcher copies your saves if they have changed, and keeps the last 20 copies.
  **SAVES** lists them, and *GO BACK* returns to any of them. Your current saves are copied first, so this can be undone too.
- **The game's CD is easy to give.** If the last CD is missing, a window lets you choose its `.iso`. The launcher remembers it and
  opens it at each start.
- **CHECK ALL** shows a green or red light for everything the game needs. *REPAIR* fixes what can be fixed safely.
- **Three picture presets** in *DISPLAY*: Light PC, Balanced and Best. Your own mix stays available as Custom.

## Install

1. Install the game (your own copy). If its installer does not work, use **INSTALL FROM CD** in the launcher: see below.
2. Extract the whole ZIP into a folder and run `GladiatorsPlus.exe` from there (**never as administrator**). If the game is in `Program Files`, press **COPY THE GAME**: one click,
   it goes to `C:\Jeux` or `C:\Games`.
3. Optional: patch the *copy*. Open the launcher first, so that the current version is saved. Then in the patch installer, choose the folder shown at the bottom of the launcher.
   - **1.1 Multiplayer**, in your language. It already includes the 1.1 Single Player patch.
   - **1.1 to 1.2** is optional. It mostly adds online co-op, and it refuses some serial numbers that 1.1 accepts.
   - Saves made during a mission in 1.0 do not load in 1.1.
4. Click a mode.

The launcher shows the installed version and which patch is missing. dgVoodoo 2.87.5 is downloaded at the first launch
from its author's official release and checked against a pinned SHA-256.

`GladiatorsPlus.exe /jouer` starts the last mode directly.

### Install from CD

**INSTALL FROM CD** copies the game from your discs or their images (`.iso`, `.ccd`, `.cue`, `.img`, `.bin`, `.mds`), without running
the original installer. Choose disc 1; disc 2 is found when it is stored next to it. Every file is checked against the disc's
own checksums. The window also opens by itself when no game is found.

- The disc is checked as soon as you choose it, or with **CHECK CD**: the launcher says which edition it is, whether it was tested,
  and whether both discs go together. Nothing is installed or started. It cannot tell if your serial number will be accepted: only
  the game does that, when it starts.
- Type the serial number **printed on your box** (not needed for the Russian edition). The launcher only stores it where the game reads it: the game does the check.
  No number is supplied, and one accepted by an edition can be refused by another.
- The game still asks for its last CD, yours or its image. If you installed from an `.iso`, the launcher mounts it when you play.
  Otherwise it asks for the image once. Other image formats need a virtual drive program.
- All editions read their number from the same place in Windows. The launcher keeps one per game folder and puts the right one
  back before each start, so several editions can live side by side.
- Tested with the French, English, Russian and Japanese discs. For any other installer, the launcher says so and copies nothing.

## Windows warning

Windows or your antivirus may warn you about this program. It is new, few people have downloaded it yet, and it is not signed,
because a signing certificate costs money every year. Version 0.8.0 was flagged by Windows Defender as `Trojan:Win32/Wacatac.H!ml`.
I believe it is a false positive: names ending in `!ml` come from an automatic guess. The launcher was then reorganised to be easier
to check: the file the game needs is now visible in the ZIP instead of being stored inside the launcher.

You do not have to take our word for it:

- all the source code is in this repository;
- the SHA-256 of each file is on the [release page](https://github.com/skw-1337/gladiators-plus/releases/latest). To see the one of your
  download: `certutil -hashfile GladiatorsPlus-0.9.0.zip SHA256`;
- you can [build it yourself](#building) in a few seconds.

If the warning worries you, do not run it. A report in [Issues](https://github.com/skw-1337/gladiators-plus/issues) helps: antivirus name, detection name, version.

## Which case are you in?

The launcher recognises each case and shows what to do on its first page.

| Your game | What the launcher shows | What to do |
|---|---|---|
| Not found | The *Install from CD* window | Install it, or press **IT IS ALREADY INSTALLED** and choose its folder. |
| The wrong copy was found, or the game was moved | Another path at the bottom | *FILES AND LOG > CHANGE FOLDER*. |
| In `Program Files` | "Windows blocks saving..." | **COPY THE GAME**, then patch the copy. |
| 1.0 | "Version 1.0.0 + unofficial patch" | Play. The 1.1 Multiplayer patch, if it exists in your language, is optional. |
| 1.1, single player patch only | "(single player patch only)" | Fine for single player. Add the Multiplayer patch to play with others. |
| 1.1 | "Version 1.1.0 + unofficial patch" | Play. |
| 1.2, and it starts | "Version 1.2.0" | Play. Nothing to change. |
| A patch does not start | **BACK TO** 1.1 or 1.0 | One click. The other version is kept: *change version* brings it back. |
| 1.2, with no older version saved and no `Old` or `Old2` folder | "install the game again" | Reinstall, then only the 1.1 Multiplayer patch. |
| Went back by hand, and 1.1 crashes | **REPAIR** | One click moves `DataZPatch003.dat`, left over from 1.2. |
| Another language | "Unlisted version" | Play once: the version is read from the game. 1.2 is recognised by its files. |
| The last CD is missing | "The game needs its last CD" | Insert it, or press **CHOOSE THE DISC IMAGE** and pick your `.iso`. |

### Languages

| Version | State |
|---|---|
| French 1.0, 1.1 | Tested, all three modes. |
| English disc | Recognised. The code the random crash fix looks for is there, and its different start window is handled, but the game has not been seen running: on the test PC it crashes at startup, also with Microsoft's own `d3drm.dll`, at the same place as 1.2 when it refuses a serial number. |
| English demo (August 2002) | Not supported: it crashes at most starts, with or without the launcher's fixes. It was used to check that the mode is chosen when captions differ. |
| Russian (Russobit-M, 2003) | **Works.** It is version 1.2.0. Installed from its CD; single player, local network and Internet open, 11 starts out of 11, with every fix on. Its serial number is on the disc: the original installer records it, and so does the launcher, for this edition only. |
| Japanese (Natsume, 2003) | Installs from its two CDs. It needs the Japanese serial number on the back of its manual: with a number from another edition, it stops at startup. Not seen running yet. |
| Others | Not tested. The mode is chosen by the position of the buttons, not their text. If it is not chosen, click it in the game's own window. |

Reports are welcome: *FILES AND LOG > REPORT A PROBLEM* prepares a text to paste here. It leaves out your name, your folders and your
serial number, and it stays on your PC until you send it yourself. Changing version does not change the serial number check of either version.

## Building

`GladiatorsPlus\compiler.bat` makes the folder `GladiatorsPlus\build\GladiatorsPlus`, ready to use. The C# compiler that comes with Windows is
enough. If Visual Studio 2022 or its Build Tools are installed, their compiler is used instead, and the same compiler version always
gives the same file, byte for byte. `GladiatorsPlus\tester.bat` runs the tests, without any game file.
`GladiatorsPlus\tiers\d3drm\compiler.bat` rebuilds `d3drm.dll` (needs the C++ Build Tools). Technical notes: [`GladiatorsPlus/TECHNICAL.md`](GladiatorsPlus/TECHNICAL.md).

## See also

Other old games made playable again: [Nocturne Plus](https://github.com/skw-1337/nocturne-plus) (Terminal Reality, 1999) and
[Devil Inside Plus](https://github.com/skw-1337/devil-inside-plus) (2000).

## Credits and license

**dgVoodoo 2** by Dege: <https://github.com/dege-diosg/dgVoodoo2> (downloaded, not redistributed).
Made by skw-1337, [MIT license](LICENSE). The Gladiators is © its rights holders; no game data or art is included.
