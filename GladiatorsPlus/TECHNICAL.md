# Technical notes

Observed on the French release, exe 1.0.0 and 1.1.0, Windows 11 (build 26100).

## Versions

| File | Size | SHA-256 |
|---|---|---|
| `The Gladiators.exe` 1.0.0 | 1,376,256 | `4364b89cd7ba216aa19621410caf2f64235fe472973cdaa83a827e78b8a37c70` |
| `The Gladiators.exe` 1.1.0 (French) | 1,430,016 | `ce57d9e930561c3b06494025a4e21c0ce457eb0b291aa0225cad52520e57d84e` |
| `DataZPatch001.dat` (1.1 single player) | 3,121,889 | `7fe866bcdf311760e01c556768b4285f9a3c2e491d58978e5f9d0d1970a2b1a6` |
| `DataZPatch002.dat` (1.1 multiplayer) | 26,754,092 | `c6d6827eda52b5bbd71b25cb949ef477bbfe2006a04db9e45eb1670ee310c1e2` |

For any other exe, the version is read from the title of the start window (`The Gladiators (1.1.0)`, class
`TfmDelphiStartWindow`) and remembered with the exe's hash. 

**1.2 and serial numbers.** The French 1.2 exe (1,436,672 bytes, SHA-256
`043424e5dd6b57b59c5ad2b8236d8796a05b8951ac00c8a8b00fce45bf717adc`) checks the installed serial number at startup. When it
refuses the number, it frees its main object without leaving cleanly, which shows as an access violation at `0040360A`
instead of a message. A number accepted by 1.1 can be refused by 1.2. This is a licence check, so Gladiators Plus leaves it
alone. The French 1.2 has not been seen running yet; the Russian 1.2 has. The patch also adds `DataZPatch003.dat`, which makes the 1.1 exe crash: remove it
when going back.

**Changing version.** A version is an exe plus its set of `DataZPatch*.dat` files (one too many crashes an older exe). When the
launcher opens, it copies the exe to `_GladiatorsPlus\versions\<sha>` with `version.txt`: SHA-256, version, state (1 = its start
window appeared here, -1 = it stopped before that, 0 = not tried) and data files. The exes that official patches leave in `Old`
(1.0) and `Old2` (1.1) are offered too. A change copies the exe next to the game, checks its SHA-256, moves the data files to or
from `versions\donnees`, then replaces the exe. It undoes itself if a step fails, and `passage.txt` lets the next start complete
an interrupted one. An unlisted exe is taken for 1.2 when `DataZPatch003.dat` is there, unless it is identical to the one in `Old2`.
The 1.0 exe sometimes takes about 20 seconds to show its first window; the cause is not known.

## Install from CD (`Disque.cs`, `Installation.cs`)

The French (October 2002) and English (December 2002) discs use Inno Setup 3.0.1. `TheGladiators.exe` ends with the setup data: a
64-byte signature, then two blocks (CRC-32, compressed size, size, then 4 KB pieces with their own CRC-32; zlib). The first block
holds the file entries, the second one 41-byte locations: first disc, last disc, offset, size, compressed size, Adler-32, date,
version, flags. `TheGladiators-N.bin` starts with a 12-byte header (`idska32`); each file starts with `zlb\x1a` and is one zlib
stream that can go on to the next disc. Raw images have 2352-byte sectors, with the data at 16 (mode 1) or 24 (mode 2).
All seven files of each edition were compared with a normal installation: identical.
The installer's serial number test is not reproduced; the game does its own at each start.

`Cd.Examiner` checks a disc without installing: it unpacks the game program in memory, compares its SHA-256 with the known editions,
and reads the small files of disc 2 to make sure it belongs with disc 1. An unknown program is only described, never run.

The Japanese discs (Natsume, October 2003) use the same format. The Russian CD (Russobit-M, August 2003) uses Inno Setup 2.0.17 in a
single exe that also holds the data; its installer writes a serial number of its own to the registry, read here from the same entry.
The setup data is found through `Inno` + address at 0x30 of the exe, then the `rDlPtS02` address table.
`_GladiatorsPlus\numero.txt` keeps the number of each game folder; it is put back in the registry before a start. A number changed by
hand in the registry since the last start is kept instead. No number is written to the log.

The Russian exe is not packed and shows `TfmDelphiStartWindow_Unicode`, with the same drawn buttons as the English window.
The Japanese exe is packed. With a number it does not accept, it stops with an access violation at a changing address; without any
number, it closes with code 0.

If the last CD is missing and the game came from an `.iso`, `ImageIso.cs` mounts it with `OpenVirtualDisk` and `AttachVirtualDisk`
(virtdisk.dll), read-only and without administrator rights.

## d3drm.dll (`tiers/d3drm`)

It is shipped as `game-files\d3drm.dll` next to the launcher, which copies it beside the game after checking its SHA-256 (`Jeu.ShaD3drm`).
It is built with the static C runtime, so the player has nothing to install. If the file is missing but an older version of it is already
in the game folder, that one is kept. Since 0.8.1 it is a normal build (C runtime, `/GS`, version information); 0.8.0 had neither.
The figures below were measured with the 0.8.0 build of the same code.

The exe loads it dynamically and calls only `D3DRMVectorNormalize` and `D3DRMVectorRotate`; without the DLL it calls
address 0. The replacement was compared with Microsoft's DLL on 200,000 random cases: largest difference 2.4e-7.
It also does four things in the memory of the game process:

- **Heap.** The Borland runtime uses dlmalloc 2.6. Above 256 KB free at the top of the heap, `free` trims it, and the
  emulated `sbrk` can `VirtualFree` a region that still holds live objects. `trim_threshold` (state + 0x344) is set to
  its maximum. The state is found through the signature of `free`, required to match exactly once, and its factory
  values are checked before writing. 36 starts out of 36 without a crash, against about 1 crash in 6 before.
- **Window titles.** When a mode starts, the game calls `GetWindowTextA` on every window. For a window of the same
  process, Windows sends `WM_GETTEXT` and waits; DXGI's `DXGIWatchdogThreadWindow` does not answer once the game has the
  focus. For windows of another thread of the game, the import now goes to `InternalGetWindowText`, which returns the
  title kept by Windows. The game still sees every window and its real title.

- **Full screen** (option `P` of the `GLADIATORSPLUS` environment variable, set by the launcher). The game sets its window
  back to 1024x768 after creating the device. `Present` is followed, and the window gets the size of the screen again
  from the first frame, in the game's own thread. The launcher only steps in later if that failed.
- **Switches.** The heap and window title fixes are on by default, also without the launcher; options `m` and `t` turn them off.
- **Cursor** (option `C`). The game itself draws an animated glow around the pointer in the 32x32 image it gives to
  `SetCursorProperties`, so the glow is cut into a square. Only opaque pixels and their direct neighbours are kept; the
  game's surface is restored afterwards. A fully translucent cursor is left as it is.

Results are published in the names of three events: `GladiatorsPlus-tas-<pid>-<1 = applied>`,
`GladiatorsPlus-titres-<pid>-<imports redirected>` and `GladiatorsPlus-ecran-<pid>-<imports redirected>`. The launcher writes them in its log.

The game's CD check and anti-debugging code are left alone.

## dgVoodoo

- `VRAM = 256`: the game reads video memory as a signed 32-bit number.
- Keys are written section by section. An invalid value anywhere makes dgVoodoo ignore the whole file, silently:
  `VideoCard = internal3D` is valid in `[DirectX]` and not in `[Glide]`.
- `borderless, fullscreensize` is not enough when the game starts without the focus or in a window (it then goes to
  1030x797). The launcher checks the window every half second and gives it the size of the screen.
  It waits until the size has not changed for 2 seconds and the window answers: resizing it while Direct3D starts
  (window still at 646x509) crashed the game once with code 0xC000041D.
- Tested with 2.87.5, downloaded by the launcher: 12 borderless starts out of 12 without a crash, up to the main menu.
- In window mode the game has no frame, stays at the top left, and minimizes when it loses the focus.

## Start window and languages

The mode is chosen by position, because captions are translated: the visible `TButton` children, sorted from top to bottom,
are read me, single player, network, Internet, video, sound. The 2002 English demo has 5 (no Internet).
With fewer, nothing is clicked. The English program also
has `TfmDelphiStartWindow_VersionUS`, whose buttons are `TSpeedButton`: they have no window of their own, so the click is
posted to the form, at positions read from its resource (425 wide, one button every 48 pixels from 216). That second path has not
been tried on a running game.

If the game shows an access violation at `0040360A` before its start window, the launcher closes it and explains that the serial
number was probably refused. The check itself is not touched.

The last CD is recognised by `TheGladiators*.zog`. When no drive has it and no image is remembered, `AideDisque` asks for one.
An image is accepted if it has that file, 2048-byte sectors and the `.iso` extension; disc 1 is accepted when disc 2 is stored next to
it. The path is kept in `_GladiatorsPlus\disque.txt`. The game's own check is not touched.

## Saves (`Sauvegardes.cs`)

The save files were identified by reading the text in the Russian 1.2.0 program, the only one that is not packed: `dataGameStat.dct`
(progress), `dataCfg.dct` (options) and `*.sav` (saved games). Their folder is not known for certain, so `.sav` files are looked for in the whole game folder.

A copy is written to `_GladiatorsPlus\saves\copying.tmp`, flushed, read back and compared (SHA-256), then renamed in one step.
`list.txt` ends with the number of files, so an incomplete copy is never offered. Above 20 copies, the first to go are those whose progress
is also in a newer copy, because the game rewrites its options at each run.

Going back copies the present saves, writes `restore.txt`, prepares every file next to the real one, then swaps them. If a step
fails, the previous state is put back; after a power cut, the next start of the launcher completes it. Saves the copy does not know
are left in place. The tests stop the process at every step and check that nothing is lost.

## Report (`Rapport.cs`)

Paths are cut to the file name; the user name, computer name and serial number (with or without dashes) are replaced. The text is saved in
`_GladiatorsPlus\reports`. The launcher never sends it.

## Update indicator (`MiseAJour.cs`)

Bottom right of the window: green dot when GitHub answered and no newer release exists, orange when there is one (a click opens its
page), grey while checking, offline, turned off, or when no release has been published. "Up to date" is never shown without an answer
from GitHub. The launcher downloads nothing by itself. Automatic check: DISPLAY > UPDATES.
