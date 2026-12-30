# The no-Unity builder: developer notes

`tools/lokr-game.py` (in the release `builder/lokr-game.py`) makes the moddable game for players **without Unity**:
a separate, moddable copy of the player's own Steam game, with the reconstruction's code compiled by the .NET SDK's
C# compiler and its content written into the copy's data. Players run the LoKR Moddable installer (`installer/`,
which carries this builder and runs it with `--tools`: Python and the .NET runtime 10 are all it needs then), or run
the builder by hand with Python 3.8+ and the .NET SDK 10 or later. Player-facing steps: `docs/release/players.md`; the
steps themselves are in the builder's docstring. It started as a feasibility test (f4a28e0c9), summarised at the end.

## What it does

| Step | How | Notes |
|---|---|---|
| rip … apply | the Unity builder's own steps (`lokr-build.py`'s `Build`), the recipe's records limited to `Assets/Scripts/` and `Assets/Resources/` | ~13,000 records instead of ~52,000 |
| patcher | `dotnet build` of `patcher/` into `work/patcher` (`--artifacts-path`, so nothing is written into the repository); with `--tools DIR` the prebuilt `DIR/patcher/unityless-patcher.dll` checked instead, run with `dotnet` | AssetsTools.NET 3.0.0 from NuGet, pinned by `packages.lock.json` (`RestoreLockedMode`) |
| compile | `compile.py` (with `--tools`, `--csc DIR/csc/lokr-csc.dll`: see "Without the SDK" below): one merged `Ironhide.Legends.dll` (main + Rules, Data, Checks, FightView, Content, Content.Fights, ModTools, the two DOTween modules) and `Ironhide.Legends.Plugins.dll`, C# 8, the 2020.3 Standalone Windows defines | against **the game's own class libraries** (its `Managed/` mscorlib, System*, netstandard), so nothing is downloaded. The same member references as against the .NET Framework 4.7.2 reference assemblies (checked 2026-12-23; only System.IO.Compression's version differs: 4.0.0.0, as the game has it). Trap: the game's mscorlib has public types the reference assemblies don't (`System.Collections.Generic.CollectionExtensions`), so a name our code shares with one must be written in full (`Ironhide.Legends.Utils.CollectionExtensions.GetValueOrDefault`; CS0104 otherwise). `--framework DIR` still compiles against reference assemblies. |
| kv | `unityless-patcher kv`: the compiled `Ironhide.Legends.dll` loaded into the .NET process with Unity's logger switched off (`Debug.unityLogger.logEnabled = false`; the first `Debug.Log` would reach an engine call) and `ContentFileSystem.UseCoreOnly()` (the mods folder would ask `Application.persistentDataPath`), then `KeyValuesConversion` as `KeyValuesJsonCli` runs it | rebuilds the recipe's 1,085 KeyValues-made files byte for byte (their SHA-256 checked), so it replaces the Unity builder's `unity-kv` |
| copy | the game folder copied (reflink where it can; the BepInEx doorstop, `Mods/` and the Steam API library left out), our two DLLs and the Roslyn DLLs into `Managed/`, our own bundle (`own-bundle/Windows/lokr-modding`, Direct3D 11, or `LOKR_OWN_BUNDLE`; `docs/modding/shader-presets.md`) into `StreamingAssets/AssetBundles/Windows/`, `System.Runtime.dll` made (`facade`), the split assemblies' forwarders (`facades.py`, package 3: `Ironhide.Legends.FightView.dll` and the rest, forwarding to the merged DLL, listed in `ScriptingAssemblies.json`, so mods' bundles built with Unity find their scripts), `RuntimeInitializeOnLoads.json` regenerated (`rioloads`: the shipped entries of other assemblies plus our marked methods), then named (identity, marker) | an existing `game/Mods` is kept across rebuilds; without `steam_api64.dll` the copy can't reach Steam even if it ever asked; without our bundle (a note is printed) the shader presets are off |
| content | `sprite-sheets`: the index of the player's own `images` bundle's sprites that it keeps only inside a sheet (its container lists them under the sheet's name, so Unity can't load them by their own) into `Resources/builtin/spritesheets/images.json`; then `add-text`: every `.json/.txt/.bytes` under `Assets/Resources` becomes a TextAsset in `resources.assets`, registered in `globalgamemanagers`' ResourceManager (nested `resources/` folders under both paths); shipped TextAssets the project no longer has are dropped; then named again (`add-text` writes `globalgamemanagers` from the shipped one) | the index 2 s (2026-12-24: 3,882 sprites only in sheets, 1,489 loadable by name); ~1,900 files, 28 MB, under a second; the project's loose built-in assets (`Resources/builtin/`, package 3: the smoke test's own battlefield) come in with it |
| generate | the copy run windowless with `-lokr-generate DIR -lokr-generate-kinds FILE` (`GeneratedContent`): the 178 units' animation timelines (`AnimationTimelineExtractor` on the shipped `units` bundle's prefabs) and the sound group index (`GameSoundGroups.IndexText` on the `sounds` bundle's DynamicSoundGroup prefabs), which the Unity builder makes in the Editor (`builder/generated.json`), then `content` again | recipe builds only (the reconstruction's sources have them); each compared with generated.json's hash and counted (2026-12-24: 173 of the 179 files byte for byte, the index and 172 timelines; the other 6 timelines differ from the Editor's, not looked into) |
| patches | `apply-patches LIST GAME_DATA COPY_DATA` for `patches/patches.json`, then each `--patches` list | package 3's format and inventory: `patches/README.md` (no data patch is needed today; `check-patches` for a new game version) |
| identity | `identity`: the product name in `globalgamemanagers`' PlayerSettings and in `app.info` becomes `Legends Moddable`; `marker`: the game's own `ModdableGame.WriteMarker` writes `moddable-game.json` | see Saves |
| studio | Mod Studio (`mod-studio/packages/com.lokr.studio`: the release's, else the one beside the reconstruction, or `--studio DIR`; `--no-studio` leaves it out) put beside the game: `studio/compile-studio.py` compiles its Runtime into `work/build/Lokr.Studio.dll` (against the game's own class libraries, the merged DLL and Roslyn); `game/lokr-mod-studio.exe` (a copy of `legends.exe`) with its own data folder `game/lokr-mod-studio_Data` (see "Mod Studio in the copy" below), then its start checked (`-studio-check`, windowless, under the product `LoKR Mod Studio Smoke`, as the smoke step runs the game) | about 10 s; the game's own files are left as they were; runs again when Mod Studio's Runtime or tutorials change (their hash in `game-build-state.json`), with launch |
| smoke | the player smoke test (`-smoketest`, its own quick test fight from `Resources/builtin`) under the product `Legends Moddable Smoke`, `game/Mods` set aside; Linux: Proton in a fresh throwaway prefix, no sound, no Steam app id; Windows: the copy directly, the smoke profile removed after | |
| launch | `game/Mods` made; `play-moddable.cmd` (Windows) or `play-moddable.sh` (Linux: Proton in the game's own prefix) and `steam-launch.sh` (the Steam launch option's wrapper) written; Mod Studio's `play-studio.cmd` or `play-studio.sh` and `lokr-mod-studio.desktop` (with its icon, `lokr-mod-studio.png`), the game's `lokr-moddable.desktop` (Linux, with the game's own icon read out of its `legends.exe`), and the shortcuts, "LoKR Mod Studio" and "LoKR Moddable" (Windows: on the desktop and in the Start menu, made by PowerShell's `WScript.Shell`; Linux: the desktop entries in `$XDG_DATA_HOME/applications` as `lokr-moddable-studio.desktop` and `lokr-moddable-game.desktop`; `--no-shortcuts` skips them), noted in `game-build-state.json` (`shortcuts`) for `uninstall`; the launch option printed (`--dev` with ` -dev` at its end), set with `--steam-launch-option` or `lokr-game.py steam-launch on [--dev] [--replace]` | the installer runs this step through the builder too |
| tidy | the rip removed (2.5 GB); a later build that needs it rips again (under a minute) | `--keep-rip` keeps it |

In the reconstruction itself (no `recipe/` beside `tools/`) the builder takes the code and content from the committed
files (`git archive HEAD`; placed again when HEAD changes); `--sources DIR` takes them from a checkout's working tree
(placed again when its files change: a hash of what is placed, so a run with nothing changed does nothing). Either way
the recipe steps are skipped. `--steam DIR` finds the game (and its Proton) through that Steam folder instead of this
system's; a `--game` folder outside every library keeps its own library (`steamapps/common/../..`) when it is in one.

## Without the SDK: the installer's prebuilt tools (C3)

`--tools DIR` (the installer passes its payload's `tools/`) runs the builder's two .NET tools prebuilt, on the .NET
runtime 10 alone: `DIR/patcher/unityless-patcher.dll` (the data tool, framework-dependent) and `DIR/csc/lokr-csc.dll`
(`csc/`: csc's command line, response files and all, read by Roslyn's own `CSharpCommandLineParser` and compiled by the
Roslyn the copy carries for mods' C#, Microsoft.CodeAnalysis.CSharp 3.3.1, with the desktop assembly identity
unification csc uses, so the game's references to `System, Version=2.0.0.0` unify with the game's own 4.0.0.0). The
check step then wants the runtime (`dotnet --list-runtimes`), not the SDK; `compile.py`, `compile-studio.py` and
`facades.py` take `--csc lokr-csc.dll` (a `.dll` is run with `dotnet`). `DIR/csc` also holds the ten Roslyn DLLs
`roslyn.json` pins, so `--roslyn-from DIR/csc` spares the NuGet fetch.

Measured (2026-12-27, the c12 proof's sources): Roslyn 3.3.1 compiles the game with 0 errors (3.9 s; the SDK's
compiler 2.4 s), the same public types (2,309 and 176) and the same assembly, type and member references as the SDK's
compiler but four `Nullable<T>.GetValueOrDefault(T)` calls the newer compiler lowers `??` into (and a compiler-made
iterator's name); the copy built with it passes its smoke test and Mod Studio's check (`installer/test-steam.sh`).
Trap found by that test: `-out:` must be quoted in the response file (`compile.py`), or a workspace path with a space,
the default `LoKR Moddable` among them, splits there (with the SDK's compiler too).

## Uninstall

`lokr-game.py uninstall [--out DIR] [--steam DIR] [--delete-mods] [--yes]`: Steam's Play put back (only an option
starting this workspace's copy; one it replaced with `steam-launch on --replace`, kept in `game-build-state.json` as
`launchOptionsBefore`, is put back, and its `.lokr-backup` files removed), the shortcuts the launch step noted (and the
known ones starting something in the workspace) removed, then only the workspace's own files (`WORKSPACE_FILES`: the
copy, `work/`, the fetched AssetRipper in `tools/`, the launchers, desktop entries and icons, the state), keeping
`game/Mods` unless it is empty or `--delete-mods`; the folder goes when nothing is left. Exit 3 (like `steam-launch`)
when Steam runs and Play must be put back; 4 from `steam-launch on` when the game has another launch option (left as
it is unless `--replace`).

## Mod Studio's icon

`studio/make-icon.py` draws it (our own art, pure Python: a shield on the theme's blue with a paintbrush across it) into
`studio/lokr-mod-studio.ico` (32-bit bitmaps at the nine sizes a Unity 2020.3 player's exe holds: 256 to 16) and
`studio/lokr-mod-studio.png` (256). The studio step writes the .ico's images over `lokr-mod-studio.exe`'s own icon
images in place (`icons.py set`: the same sizes and depth, so each is exactly as long and nothing in the file moves;
`legends.exe` has no signature), so its window, taskbar button and shortcuts show it; the Linux desktop entry uses the
PNG. `icons.py png EXE SIZE OUT` reads an exe's icon out (the game's own, for its desktop entry).

## Saves: the copy's own

- The copy's product name is `Legends Moddable` (the Unity-built moddable player's too), so Unity keeps its saves,
  `PlayerPrefs` and log in `LocalLow/IronhideGameStudio/Legends Moddable` and the registry key
  `Software\IronhideGameStudio\Legends Moddable`, never the Steam game's (`.../Legends`). Unity reads the name from
  PlayerSettings (in `globalgamemanagers`, which has no type trees: `identity` finds the company and product strings
  `app.info` names and rewrites that object) and from `app.info`; both are changed.
- The moddable-game marker makes `PlatformManager` give the copy the dummy services (no Steam API start, so no Steam
  Cloud, achievements or Steam restart), as on the Linux player.
- The Steam game's Cloud saves are written only through the Steam API (`remotecache.vdf`: root 0, `slot_*`), which
  the copy never starts.
- `save-check.sh COPY LOG` proves it: a throwaway copy of the game's real Proton prefix; the real save folder, the real
  registry key and Steam's cloud folders for the game hashed before and after a smoke run of the copy in that prefix;
  PASS when none changed and the copy wrote its own folder (2026-12-24, the copy built from the release: PASS, the
  smoke test passing in it; the Steam install's 168 files hashed the same before and after the build).

## Sprites kept only in sheets

The project's rebuilt bundles hold every sprite as an asset of its own (`Assets/Game/Images/Sprites/...`, each `.asset` labelled
with its bundle), so `AssetBundleManager.LoadAsset<Sprite>("images", name)` finds any of them by name. The Steam game's shipped
`images` bundle keeps many only inside a sheet: the status icons (`Asst_EncounterModifierIcons_Burn` and the rest) are sprites of
the `encounteruimodifiericons` sheet, listed in its container under that name only. The game itself draws them through its sprite
lists (the fight's `UnitCombatModifierIcons` in `scenario`), which work in both; a lookup by the sprite's own name (Mod Studio's
stage, the content checks) found nothing in the copy (the Mod Studio-without-Unity test's orange squares). Now the builder writes
the index (`content`, above) and `AssetBundleManager` falls back to it for a sprite its bundle doesn't have by name
(`ShippedSpriteSheets`: the sheet's sub-assets loaded once, the sprite kept); a game built with Unity has no index, so nothing
changes there. The player smoke test's `status icons` step checks it in the fight: every icon of the fight's list found by name,
and a Burn status put on a unit showing its icon in the fight.

## Mods' C# in the copy

Roslyn's `System.Runtime.CompilerServices.Unsafe.dll` references `System.Runtime`, which the shipped game doesn't have
(the Unity-built player gets Unity's facade). Without it mods' C#
fails (`The type initializer for 'System.MemoryExtensions' threw an exception`). `facade` makes our own: an assembly
`System.Runtime` 4.1.0.0 with the public key of the game's own `System.Drawing.dll` (token b03f5f7f11d50a3a, as the
reference asks), forwarding every type the game's `netstandard.dll` forwards to mscorlib, System, System.Core and
System.ComponentModel.Composition (1,940; Unity's facade forwards 292 of them). Nothing is copied: it is generated
from the player's own files. Checked with the C# fixture mods (`ModsCSharp/good`, `uses-good`, `ModsExtend/extend`):
3 assemblies compiled, `[ModInit]` ran once, the extension types registered.

Trap: the game's shipped class libraries are stripped (UnityLinker: parts of Reflection.Emit are gone, for one),
unlike the Unity-built player's. Our code compiles against them, so whatever it uses is there; a mod using a stripped
API fails to compile in the copy (as in the Steam game) where it works in the Unity-built player.

## Steam

- Windows: the launch option `"<out>\game\legends.exe" %command%` (Steam starts the copy; the original's path is
  passed on as an argument and ignored).
- Linux: `"<out>/steam-launch.sh" %command%`: Steam's command (reaper, the Steam Linux Runtime, Proton) with the
  game's `legends.exe` swapped for the copy's, so the copy runs in the game's own Proton prefix (its own saves there).
  Keep the workspace under the home folder, which the Steam Linux Runtime's container sees. Proton's verb before the
  game, `waitforexitandrun`, becomes `run`: `waitforexitandrun` first waits for every program in the prefix to end
  (`wineserver -w`), so with Mod Studio open (`play-studio.sh`, the same prefix) Play would start nothing until Mod
  Studio closed (found in the c12 proof). With `run` the game joins the prefix's running wineserver. Tried outside
  Steam (the wrapper given the command Steam builds, Mod Studio already running in a copy of the prefix: the game
  started and Mod Studio connected); not tried through Steam itself, where the game runs inside the Steam Linux
  Runtime's container and Mod Studio outside it.
- Developer mode (modders; C2 of the testers' plan): `--dev` (the builder) or `steam-launch on --dev` adds ` -dev` at the
  end of the option (`"...\\legends.exe" %command% -dev`, `".../steam-launch.sh" %command% -dev`): after Steam's command,
  so the copy gets it on both systems (on Linux the wrapper passes it on with the rest). Play then starts the copy in
  developer mode and Mod Studio's link connects (the default port, 47615). `on` without `--dev` puts the plain option
  back (both are the builder's own, so either replaces the other); `status` says which is set ("the moddable copy, in
  developer mode", "... not in developer mode", "another launch option", none).
- `lokr-game.py steam-launch on|off|status` writes the option into each Steam user's `localconfig.vdf`
  (`UserLocalConfigStore/Software/Valve/Steam/apps/1904860/LaunchOptions`): only that line, a backup beside it, only
  with Steam closed (Steam writes its settings back when it quits), never over another launch option (`off` removes
  only ours). The AE7 installer doesn't do this: it installs the loader into the real game and doesn't know where a
  copy is; the builder that makes the copy sets it.
- Tested on made-up `localconfig.vdf` files and a made-up Steam command (`tools/tests/test_lokr_game.py`), never on
  this machine's Steam settings; a launch through Steam itself wasn't tried.

## Testing

- `python3 -m unittest tools/tests/test_lokr_game.py`: Steam discovery (through a Steam folder given too), the launch
  option edit (developer mode too; Steam closed only when something changes; another option said, replaced with
  `--replace` and put back), the wrapper, Mod Studio in the copy (its package found, its data folder linked, when its
  step runs again, its launchers, desktop entry and shortcuts, its icon written over its program's), the game's desktop
  entry with its icon, `--tools` (the prebuilt tools run with `dotnet`), the `--sources` stamp, and `uninstall`;
  `tools/tests/test_export_release.py`: what of Mod Studio the release ships, and the installer's source in its own
  `installer/`. The installer's own tests: `installer/README.md`.
- `tools/lokr-game.py --out DIR` (or `--sources .`): the whole build and its smoke step; `--from STEP --until STEP`.
- `run-copy.sh COPY LOG [SECONDS] -- ARGS`: a copy through Proton, headless and silent, Unity's log to LOG
  (`LOKR_RUN_PREFIX` runs in a given prefix, `LOKR_DISPLAY` on a given virtual display); `save-check.sh COPY LOG`.
- Mods' C#: `run-copy.sh COPY LOG 400 -- -batchmode -nographics -smoketest -smoketest-mods -mods 'Z:\...\mods'`
  with the three C# fixture mods in that folder: the `mod C#` step passes (the next, `mod assets`, needs fixtures
  that aren't there).
- `unityless-patcher scripts|layouts|resources|bundle|bundle-find|bundle-set|objects|dump|events|fields`: inspecting
  the player's data and checking our code against it (package 3: `patches/README.md`).
- `tools/own-bundle.sh check`: the patcher's `own-bundle-check` lists every object of our own bundle (both platforms,
  into `own-bundle/<platform>/contents.txt`) and fails on anything of the game's (`docs/modding/shader-presets.md`).
- Never edit `run-copy.sh` while a run of it is going: bash reads it as it goes.

## The feasibility test (2026-12-23, f4a28e0c9)

- Every MonoBehaviour/ScriptableObject class the shipped data uses exists in ours. Of the 90 game scripts in the
  type-tree-less player files (`level0`, `sharedassets0`, `resources.assets`), 89 have the shipped serialized layout;
  `SaveGameScriptableHolder` differs (its 2 instances are never loaded). Bundles carry type trees, so changed layouts
  read safely there (`layouts` checks this).
- What the code depends on: content and text JSON (done, `add-text`); the startup list (done, `rioloads`); field
  changes of objects in bundles (easy, `patch`); objects in type-tree-less files (medium: code instead); new loose art
  and sounds (the game loads them as mod files); new prefabs and split or new scenes (hard without Unity: content and
  code instead, packages 2 and 3); shaders (not possible without Unity, not needed: the copy uses the shipped D3D
  shaders); a native Linux player (not possible: the copy is the Windows game, through Proton on Linux); extraction
  repairs (not needed: the copy uses the shipped data).
- Remaining non-fatal errors in the copy: the split screens scenes `krlegendsfightscreens`/`krlegendsmapscreens` aren't
  in the shipped `scenes` bundle (package 2), and `Can't remove Button (Script) because UIToggleButtonStatusImages
  depends on it` (a known problem: harmless).

For players: a separate moddable Windows copy of their own game, started from Steam by a launch option pointing at
it (Windows directly; Linux through Proton, e.g. a small wrapper; not tried here). Legal: as today's builder, it is
made on the player's machine from their own install (code decompiled + our recipe, content converted from their
files); nothing of the game is shipped.

## Mod Studio in the copy

The builder's `studio` step puts Mod Studio (`mod-studio/packages/com.lokr.studio`, its interface all code) into the copy
beside the game, as its own program: `game/lokr-mod-studio.exe`.

- **Its own program and data folder.** Unity finds a player's data in `<program name>_Data`, so `lokr-mod-studio.exe`
  (a copy of `legends.exe`, 650 KB) reads `game/lokr-mod-studio_Data`: the game's data folder's files as hard links
  (155 of them, nothing copied; a copy where the file system can't link, e.g. FAT), but its own `app.info`,
  `globalgamemanagers`, `resources.assets`, `ScriptingAssemblies.json`, `RuntimeInitializeOnLoads.json` and
  `moddable-game.json` (copied, then written: a link would write through to the game's). Its own: `Managed/Lokr.Studio.dll`
  and its line in `ScriptingAssemblies.json`, the startup list with its marked methods (`rioloads` with the three DLLs),
  `resources.assets` with the game's content and Mod Studio's text (every `.json`/`.txt` of its `Runtime/Resources`:
  `StudioText`, `StudioTheme/theme.json`, `StudioTutorials`) by `add-text`, its theme's pictures, fonts and sounds loose
  in `StreamingAssets/StudioTheme` (`StudioTheme.LooseFolder`), and the written tutorials in `game/docs/tutorials`
  (`TutorialFiles` looks beside the program). The game's data folder isn't changed: no Mod Studio code or text in it.
  About 50 MB more on disk (the two own `resources.assets` and `globalgamemanagers`).
- **Its own name: window, settings, prefs, log.** `identity DATA PRODUCT COMPANY` names its data folder
  `LokrModding/LoKR Mod Studio`, as the Unity-built program is named. Unity takes the window's title from it ("LoKR Mod
  Studio"), and its settings folder (`LocalLow/LokrModding/LoKR Mod Studio`: `studio-settings.json`, `reports/`,
  `Player.log`), its PlayerPrefs (registry `Software\LokrModding\LoKR Mod Studio`) and its temporary cache (mods' compiled
  C#) are its own, never the game's `Legends Moddable` ones; on Linux inside the game's Proton prefix.
- **Started by its name.** `StudioInGame` takes the game's player over when its product is the program's (or with
  `-studio`, which the builder's check uses under a throwaway name): the game's first scene is put away before anything in it starts and the program's `Studio` scene
  made in its place. The window is sized 1600x900, windowed, on the first start only (its own PlayerPrefs remember that,
  `lokr-studio-window-sized`); later starts keep the size and mode Unity remembers. With `-studio-check` it logs
  `STUDIO_CHECK PASS` (or `FAIL` and what is missing: the theme's pictures, fonts and sounds, its English text, the
  tutorials, the game's abilities) and quits with exit code 0 or 1: the builder's check.
- **Its mods folder.** The first time (no folder chosen yet) it opens the copy's own `game/Mods` (made when missing) and
  remembers it. In the copy its "own folder", where mods can't go, is only its data folder (`ModsFolders.OwnFolderOf`),
  and the copy's game comes first among the games (`ModsFolderPlaces.Game`): its Mods folder first in the suggestions,
  and the game its Start the game starts (`legends.exe -dev -mods ...`, from the same folder).
- **Mods' C#.** Mod Studio's stage and checks read abilities with the game's rules, whose registry compiles the loaded
  mods' C# on first use (`ContentRegistry` → `ModScripts.EnsureLoaded`), in Mod Studio's process as in the game's:
  Roslyn and the `System.Runtime` facade are in `Managed/` (linked from the game's), and the compiled assemblies are
  cached in Mod Studio's own temporary folder.
- **Launchers.** `play-studio.cmd` (Windows) and `play-studio.sh` (Linux: Proton in the game's own prefix, as
  `play-moddable.sh`) beside the game's, and its shortcut: on Windows "LoKR Mod Studio" on the desktop and in the Start
  menu (PowerShell's `WScript.Shell`, pointing at `game\lokr-mod-studio.exe`), on Linux `lokr-mod-studio.desktop` in the
  workspace, copied into the applications menu. Double-clicking `lokr-mod-studio.exe` itself works too.

```bash
tools/lokr-game.py --out $OUT --studio <mod-studio>/packages/com.lokr.studio    # or without --studio: ../mod-studio
$OUT/play-studio.sh                                                             # Mod Studio, in the game's prefix
LOKR_EXE=lokr-mod-studio.exe tools/unityless/run-copy.sh $OUT/game $LOG 300 -- -batchmode -capture $DIR   # headless pictures
```

(`legends.exe -studio` no longer opens Mod Studio in the builder's copy: its code is only in its own data folder.)

Proof (2026-12-27, c12; fix/c12-builder with main e83975ba0, Mod Studio 011d252 + c12): the builder end to end from
the Steam install into a fresh workspace with Mod Studio, `--dev` (125 s: the studio step 8 s with its check
`STUDIO_CHECK PASS`, the game's smoke test PASS); Mod Studio's 168 capture screens through Proton, windowed 1600x900,
against the Unity-built Linux player's of the same code: 150 within 2 % of pixels, the rest the "Start the game" button
(the copy finds its game) and Windows paths; started from `play-studio.sh` in hands lanes at 1920x1080 and 2560x1440
(its title, the copy's Mods folder, its own settings, prefs and log, 1600x900 windowed on its first start and as left
after), the game started by its Start the game, by the Steam wrapper with `-dev` while Mod Studio ran, Reload mods and
Fight with it with a mod's character, a mod's C# action compiled and run on Mod Studio's stage; the whole program end to
end with the copy's game (`-capture-game-e2e`, both through Proton in one prefix): every step, no exception. Through
Proton on Xvfb the windowed game stays on its splash video (before c12 too); headless (`-batchmode`) it plays.

The first test (2026-12-23, f4a28e0c9, `make-studio-copy.sh`, since replaced by the builder's step): `-studio` on
`legends.exe` with the studio in the game's own data folder; all 35 capture screens matched the Unity-built program's
(Proton, D3D11, headless; 38 s with Proton's start); sprites from PNG, Noto Sans as TextMeshPro SDF fonts made at
runtime, both Ogg sounds; differences then: the status icons (found by name since 2026-12-24, "Sprites kept only in
sheets") and a darker hex tile.
