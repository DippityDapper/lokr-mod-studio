# The LoKR Moddable installer

One double-click makes the modded game for players and modders alike: a
moddable copy of the player's own Steam game (its own saves, its `Mods` folder) with LoKR Mod Studio in it, made by
the same builder a modder runs by hand (`tools/lokr-game.py`, in the release `builder/lokr-game.py`), which it carries.
Players' steps: `docs/release/players.md`; modders': `docs/release/install.md`.

## What it does

- **Finds Steam and the game** through Steam's own library list (`steamapps/libraryfolders.vdf` and the game's
  appmanifest): on Windows through the registry's Steam folder, on Linux Steam's native, Flatpak and Snap folders
  (`--steam FOLDER`, `--game FOLDER`). On Linux the game must have been started once (its Proton prefix).
- **Asks only what it must:** where the modded game goes (default `LoKR Moddable` in the home folder, or where it was
  installed before) and whether Steam's Play button starts it (default yes, in developer mode so Mod Studio's link
  connects; `--no-play`, `--no-dev`). On Windows a window; on Linux questions in a terminal (double-clicked, it opens
  one); `--yes` asks nothing.
- **Gets what the builder needs** into its own folder (`<workspace>/installer/tools`), each download checked by its
  length and SHA-256 before it is unpacked, and never again once there (`fetch.json`; an entry without both is never
  fetched): on Windows Python's official embeddable package; on both the .NET runtime 10 (not the SDK). On Linux the
  system's `python3` (3.8 or later) runs the builder. The builder itself fetches AssetRipper (pinned in
  `tools/lokr-build.py`). `pin-fetches.py list` lists every file fetched; `pin` pins them (it downloads them
  once); `check` checks them again.
- **Unpacks the builder it carries** (`payload.zip`: the release's `builder/`, `recipe/`, the parts of `project/` the
  builder reads, Mod Studio's runtime package and tutorials, and the builder's two .NET tools prebuilt with the Roslyn
  DLLs) into `<workspace>/installer/payload`, again only when it changed.
- **Runs the builder** (`lokr-game.py --tools payload/tools --roslyn-from payload/tools/csc --steam ...`) with its steps
  shown as they go (its `STEPS` and `== step` lines), everything it prints in `<workspace>/installer/install.log`. If
  it stops, the installer shows the step and its last few lines, and running it again goes on from the step that failed.
- **Sets Steam's Play** (`lokr-game.py steam-launch on --dev`) once Steam is closed: when Steam runs (exit 3) it asks
  the player to close it and waits, with Skip.
- **Shortcuts:** the builder's launch step makes them, recorded for uninstalling: **LoKR Mod Studio** (its own icon,
  `tools/unityless/studio/lokr-mod-studio.ico`, written over its program's) and **LoKR Moddable** (the game), on the
  desktop and in the Start menu on Windows, in the applications menu on Linux.
- **Copies the Steam saves once** (unless `--no-steam-progress`, the window's box unticked or the terminal's question
  answered `n`): on a first install, while the copy's save folder (`LocalLow/IronhideGameStudio/Legends
  Moddable`, under the user's profile on Windows, in the game's Proton prefix on Linux) has no slots, it copies the
  newest of each slot from the Steam game's save folder beside it and Steam Cloud's copy (`<Steam>/userdata/*/1904860/
  remote`), by the save's own timestamp (`src/SteamSaves.cs`); the Steam side is only read, and a copy with saves is
  never written. The game's SYNC STEAM SAVES (its slots screen) does the same later, wiping the copy's slots after a
  dated backup.
- **Records** what it did in `<workspace>/lokr-install.txt` (the game, Steam's folder, Play, what it fetched), notes the
  workspace (`%LOCALAPPDATA%\LokrModding\installer\workspace.txt`, `$XDG_DATA_HOME/lokr-modding/installer/workspace.txt`),
  copies itself into `<workspace>/installer/`, and on Windows adds **LoKR Moddable** to Apps and features (uninstalling
  there runs that copy with `--window uninstall`: the window, on its uninstall question).
- **Ends** with "Press Play in Steam", LoKR Mod Studio's shortcut, and buttons to open Mod Studio or the Mods folder.
- **Run again:** updates (the builder rebuilds what changed; `game/Mods` is kept), or uninstalls. The copy names its
  release in `game/release-version.txt` (the builder's identity step, from the release's `builder/release-version.txt`),
  so the game's title screen and Mod Studio tell players when a newer release is out (`docs/release/players.md`,
  "Updating"); a local test build names none and never asks.
- **Uninstall** (`lokr-game.py uninstall --yes`, Steam closed first): Steam's Play put back (only an option starting
  this workspace's copy), the shortcuts and the workspace's own files removed (the copy, `work/`, the launchers, the
  fetched AssetRipper; nothing else in the folder), `game/Mods` kept unless empty (`--delete-mods`); then the
  installer's own folder, record, note and Apps and features entry. It never changes the Steam game or its saves.

```
lokr-moddable-installer [install|uninstall|status] [--out FOLDER] [--game FOLDER] [--steam FOLDER] [--no-play]
                        [--no-dev] [--no-shortcuts] [--no-steam-progress] [--delete-mods] [--yes] [--console] [--steam-wait SECONDS]
                        [--python PATH] [--fetches FILE]
```

`--python` and `--fetches` are for tests (another Python; another list of downloads, e.g. pinned to files served from
127.0.0.1). `LOKR_STEAM_PROCESS_NAMES` (comma-separated, read by the installer and the builder) names the processes
that mean Steam runs, so tests' made-up Steam doesn't wait for the machine's own.

## The choices (measured 2026-12-27)

- **Python:** the builder's ~2,900 lines of Python (lokr-game.py, lokr-build.py, recipe.py, rip.py, convert-rip.py,
  compile.py, facades.py, compile-studio.py, the Lua converters) stay; rewriting them would need re-proving every step.
  Windows gets the official embeddable package (about 11 MB, stdlib only, which is all the builder uses); Linux has
  Python 3 already (SteamOS too).
- **.NET:** the compile step runs on the Roslyn the copy already carries for mods' C# (Microsoft.CodeAnalysis.CSharp
  3.3.1), through `tools/unityless/csc` (lokr-csc: csc's command line read by Roslyn's own parser, the desktop assembly
  identity unification csc uses): the game's code compiled with 0 errors, the same 2,309 + 176 public types and the
  same assembly, type and member references as the SDK's compiler but for the newer compiler's
  `Nullable<T>.GetValueOrDefault(T)` lowering (3.9 s against 2.4 s). The builder's data tool (`unityless-patcher`)
  can't move to .NET Framework 4.7.2 without a rewrite: it uses System.Text.Json (whose .NET Framework dependencies
  aren't even in this machine's NuGet cache), AssemblyLoadContext and records, and its `kv` step runs the game's own
  converters inside it, proven byte for byte on .NET 10. So both tools ship prebuilt (framework-dependent) and run on
  the .NET runtime 10 (about 32 MB; the SDK would be about 290 MB), with no NuGet either.
- **The builder:** carried inside the installer, so the installer and the builder are always the same version, nothing
  of ours is fetched (a GitHub source zip isn't hash-stable), and updating is downloading the new installer. The
  release's payload is about 60 MB (the recipe 34 MB); a local test payload 31 MB.
- **AssetRipper:** the builder fetches it from its GitHub release as before, checked by its pinned SHA-256.
- **The installer itself:** Windows: .NET Framework 4.7.2 (part of Windows 10 1803 and later and Windows 11), a
  Windows Forms window, 34 MB with a local payload. Linux: self-contained .NET 8 in one file (69 MB with a local
  payload; .NET 10's Linux host pack isn't in this machine's NuGet cache, so it can't be built here without a download).

## Building

`build.sh [RELEASE_DIR]` packs the payload (`pack-payload.py`), builds the data tool and lokr-csc in Release, and makes
into `out/` `lokr-moddable-installer.exe` (Windows) and `lokr-moddable-installer` (Linux). In the release, `installer/`
sits at its top and builds from it. In this reconstruction, without an argument, it makes a **local test build**
holding the reconstruction's own sources (the game's code among them: `LOCAL-ONLY` in its payload; never share it), so
the installer runs the builder with `--sources`; `LOKR_STUDIO` names Mod Studio's repository when it isn't beside this
one (worktrees). The Roslyn DLLs come from `LOKR_ROSLYN`, the reconstruction's `Assets/Plugins/Roslyn`, or (a release)
NuGet, each checked against `roslyn.json`.

## Testing

- `tests/`: unit tests (xunit, `dotnet test installer/tests/LokrInstaller.Tests.csproj`): downloads (served from
  127.0.0.1: checked, unpacked, not fetched again, the wrong file refused and deleted, an unpinned entry never
  requested, a tar.gz keeping its program's mode), the payload (unpacked once, again when it changes, nothing outside its
  folder), the record and the note, finding the game, Steam's process names, the copy seen running, the builder's
  command line, its steps read from its lines with the runtime on its PATH, step titles for every builder step.
- `test.sh`: the Linux build on made-up Steam libraries, quickly: no game, no prefix, unpinned and wrong downloads
  (refused, nothing kept), a made-up game (the runtime fetched, the builder unpacked and stopped at the game, said so),
  run again (nothing fetched or unpacked), status, uninstalling the started install; Steam's settings untouched.
- `test-steam.sh`: the real game through reflink copies in a made-up Steam library (a copy of this machine's Steam users'
  `localconfig.vdf`), the .NET runtime served from 127.0.0.1 (made from this machine's own), a process standing for
  Steam: install (the real build with its smoke test and Mod Studio's check, Play set once "Steam" closed, Mod Studio's
  icon and shortcuts, the record), run again (nothing rebuilt, a mod kept), uninstall (Steam's settings, the applications
  folder, the note and the game copy as they were; only the mod left).
- `test-proton.sh`: the Windows build through Proton (Wine's Mono for .NET Framework), in a throwaway prefix: the game
  found through a Steam folder on Windows paths, the Windows download and unpacking code with made-up Python and
  runtime zips served from 127.0.0.1, the payload unpacked, the builder's command line and its stop, the window
  captured.
- The Windows build on Windows, with the real downloads: the testers' plan's T4 (C4) in the Windows VM.
