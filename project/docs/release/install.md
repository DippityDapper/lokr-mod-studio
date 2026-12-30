# Installing the modding tools (for modders)

Modders use the same **LoKR Moddable** as players: a moddable copy of your own Steam game (made on your computer,
reading mods from its `Mods` folder, keeping its own saves) with **LoKR Mod Studio**, the modding program, in it,
started by Steam's Play button in developer mode so Mod Studio's link to the running game works. Mods are folders of
JSON, images, sounds and C# (the modder's guide, [../modding/README.md](../modding/README.md)). Three ways to get it,
the first for nearly everyone:
- **the installer** (below): one double-click, on Windows or Linux;
- **the builder by hand** (`builder/lokr-game.py`): the same copy, run yourself;
- **the Unity build** (`builder/lokr-build.py`): the moddable game as a Unity project with its own player, for mods with
  asset bundles or scenes made in Unity.

## The installer

Players and modders run the same installer, the same way: [players.md](players.md) has every step (what you need,
running it, its two questions, what it changes, updating, uninstalling, what to do when it fails and where the logs
are). What matters for modders:

1. Keep **in developer mode** ticked (on Linux, answer yes to its Steam's Play question): Steam's Play then starts the
   game in developer mode, which Mod Studio's link needs (**Reload**, **Fight with it**, live changes). Developer mode
   also gives the game's own keys: F5 reloads the mods, F7 opens the console, F8 lists the mods' problems.
2. Start **LoKR Mod Studio**: its shortcut (on the desktop and in the Start menu on Windows, in the applications menu
   on Linux), the installer's **Open LoKR Mod Studio** (Windows), or `LoKR Moddable/play-studio.cmd` on Windows (or
   `game/lokr-mod-studio.exe` itself), `LoKR Moddable/play-studio.sh` on Linux. It opens on the copy's `Mods` folder.
3. Press **Play** in Steam, or Mod Studio's **Start the game** (which starts the copy in developer mode on Mod Studio's
   mods folder): Mod Studio's top bar shows the link as soon as the game is up. The **LoKR Moddable** shortcut starts
   the game without developer mode, so Mod Studio doesn't connect to it.
4. Mod Studio keeps its own settings, log and bug reports apart from the game's: in
   `AppData\LocalLow\LokrModding\LoKR Mod Studio` in your user folder on Windows, and on Linux in the same folder inside
   the game's Proton prefix.

Mod Studio's tutorial 1 ([01-install.md](../../../mod-studio/docs/tutorials/01-install.md)) walks through the same
install; tutorial 2 makes your first mod. How the installer works, and how to build it from this repository:
`installer/README.md` (the repository's `installer/` folder).

## By hand: the builder without Unity

`python builder/lokr-game.py` (`python3` on Linux) makes the same copy with only Python and the .NET SDK 10+ (no Unity,
no Unity account): the same code and content, the Steam game's own scenes, prefabs and art, a Windows game (on Linux
through Proton), with Mod Studio (`mod-studio/`) in it and its shortcut. For modders, build it with
`--steam-launch-option --dev` (or later `python builder/lokr-game.py steam-launch on --dev`, Steam closed): Steam's
Play then starts the copy in developer mode, so Mod Studio's link to it works; `python builder/lokr-game.py uninstall`
takes it all out again (your mods kept). Players' steps and the Steam launch option are in
[players.md](players.md) ("By hand: the builder, without the installer"); how it works, and what it can't do without
Unity (new prefabs or scenes, shaders, a native Linux player), in `project/tools/unityless/README.md`. Modders who make
asset bundles or scenes still need the Unity build below.

## The Unity build

What you get: the moddable game as a Unity project of Legends of Kingdom Rush, built from your own copy of the game,
that reads mods from a folder, with its player for your system.

### What you need

- Legends of Kingdom Rush from Steam, installed (Windows, or Linux through Proton). The builder reads your copy;
  nothing of the game is in this repository.
- Unity 2020.3.18f1, installed through Unity Hub (sign in to the Hub with your own Unity account; the Personal
  licence is enough). Linux and Windows editors both work. On Linux, add the "Windows Build Support (Mono)" module in
  the Hub too: players' Steam game is the Windows one, so a mod's asset bundles must be built for Windows as well
  (`project/docs/modding/mod-bundles.md`), and `tools/build-windows.sh` needs it. On
  Windows, "Linux Build Support (Mono)" does the same for Linux players of the moddable game (optional).
- Python 3.8 or later (on Windows from python.org, "Add python.exe to PATH" ticked; the Microsoft Store alias that
  only opens the Store doesn't count).
- About 40 GB of free disk space and an internet connection the first time (the builder fetches AssetRipper 2.0.0 from
  its GitHub release and the Roslyn compiler from NuGet, each checked by hash).

### Building

From a clone of this repository:

```
python builder/lokr-build.py --game "<the game's folder>" --out "<an empty folder>"
```

(`py` also works on Windows; `python3` on Linux.) The game's folder is the one holding `legends.exe`: on Windows usually
`C:\Program Files (x86)\Steam\steamapps\common\Legends of Kingdom Rush`, on Linux
`~/.local/share/Steam/steamapps/common/Legends of Kingdom Rush`. If Unity Hub put Unity somewhere else, add
`--unity "<path to the Unity executable>"`.

The builder works in steps (check, rip, place, apply-rip, convert, apply, roslyn, unity-kv, apply-kv, bundles,
generate, verify, player), noting each one done in the workspace's `build-state.json`. A first build takes up to two
hours, mostly Unity importing. If it stops, run the same command again: it goes on from the step that failed
(`--from STEP` runs again from that step).

When it is done the workspace holds:
- `reconstructed-project/`: the moddable game. Its player for your system, built and smoke-tested by the last step:
  `reconstructed-project/builds/windows/legends.exe` on Windows (double-click it), `builds/linux/legends.x86_64` on
  Linux. Its mods go in the `Mods` folder next to it (its title screen's MODS menu can pick another folder). It keeps
  its saves and settings apart from the Steam game's ("Legends Moddable"). You can also open
  `reconstructed-project/ExportedProject` in Unity 2020.3.18f1 and play it in the editor.

### Building the player again

After changing the moddable game's project, build its player again with
`python reconstructed-project/tools/build-player.py` (`python3` on Linux; Unity closed): `bundles`, `player`,
`smoke` (the player run windowless through the game's screens), `smoke-mods` (the same with the project's example
mods), or `all` (bundles, player, smoke). On Windows the smoke tests run only where the moddable player has no saves
yet, since they start a fresh profile (and remove it after); `--profile-ok` runs them anyway. On Linux,
`tools/build-windows.sh` builds the Windows player too, and smoke-tests it through Proton.

### After updating this repository

Run the builder again on the same workspace (the same command): it notices that the repository changed, places its
files again and runs the steps after that again. A Steam update of the game needs a new version of this repository
(the recipe is made for one game build): the builder's check step names your game's build and stops on one it isn't
made for.

### Troubleshooting

- "the game's folder": `--game` must be the folder with `legends.exe` and `legends_Data/` in it.
- "Unity 2020.3.18f1 not found": install exactly that version through Unity Hub (from Unity's download archive, the
  Hub link of 2020.3.18f1), or give `--unity`.
- A download fails on Windows with a certificate error: the builder falls back to Windows' own `curl.exe`; if both
  fail, check your internet connection or proxy.
- `apply-rip` stops with "AuxiliaryFiles/path_id_map.json lines ... aren't the game's as the recipe knows them": your
  builder is older than 2026-12-16 and the game is on a drive that lists files in another order (ext4, most Linux
  systems). Update this repository (`git pull`) and run the same command again; the rip isn't redone.
- `verify` names files that aren't as they should be: run again with `--from place`; if they still aren't, open an
  issue naming them and your game's build (the check step prints it).
- Unity must not have the workspace's project open while the builder runs a Unity step.
