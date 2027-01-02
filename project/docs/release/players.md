# Playing mods (for players)

Mods for Legends of Kingdom Rush play in **LoKR Moddable**: a modded copy of your own Steam game, made on your computer
by one installer. It plays every kind of mod, keeps its own saves (your Steam game's saves and Steam Cloud are never
touched), starts from Steam's Play button, and comes with **LoKR Mod Studio**, the modding program, beside it.

## What you need

- **Legends of Kingdom Rush from Steam**, installed.
- **Windows 10 or 11**, or **Linux** with the game running through Steam's Proton. On Linux, start the game from Steam
  once and quit it (Steam makes the game's Proton prefix the first time), and have Python 3.8 or later (`python3`),
  which nearly every Linux system already has.
- **About 6 GB of free disk space** where the modded game goes.
- **An internet connection the first time:** the installer downloads the tools its builder needs ("What it changes",
  below).

Nothing of the game is downloaded: everything is made from your own copy. You don't need Unity, and on Windows you
don't install Python or .NET yourself.

## Install

1. Download the installer from the Releases page of the `lokr-mod-studio` repository,
   https://github.com/DippityDapper/lokr-mod-studio/releases (the latest release, under Assets):
   - Windows: `lokr-moddable-installer.exe`
   - Linux: `lokr-moddable-installer`
2. Run it.
   - **Windows:** double-click it. It isn't signed, so Windows may say it protected your PC: choose **More info**, then
     **Run anyway**. It doesn't ask for administrator rights.

     ![Windows' SmartScreen after More info: Run anyway starts the installer](images/installer-smartscreen.png)
   - **Linux:** make it runnable (`chmod +x lokr-moddable-installer`, or "Allow executing as a program" in the file's
     properties), then double-click it (it opens a terminal) or run `./lokr-moddable-installer` in a terminal. It first
     asks `Install it (I) or quit (Q)? [I]`: press Enter.
3. It shows the game it found through Steam and asks two things:
   - **Where the modded game goes** ("Put the modded game in"): `LoKR Moddable` in your home folder
     (`C:\Users\<you>\LoKR Moddable` on Windows, `~/LoKR Moddable` on Linux), unless you choose another. On Windows,
     **Browse...** makes a `LoKR Moddable` folder in the folder you pick. It can't go inside the Steam game's folder. On
     Linux, keep it under your home folder, or Steam can't start it.
   - **Whether Steam's Play button starts the modded game**, in developer mode so LoKR Mod Studio connects to it: yes
     unless you say no. On Windows these are two ticks, **Steam's Play button starts the modded game** and **in
     developer mode, so LoKR Mod Studio connects to it**; on Linux one question, answered with Enter for yes. If you
     only play and never make mods, you can untick developer mode (it adds keys: F5 reloads the mods, F7 opens a
     console, F8 lists the mods' problems).

   Then choose **Install** (on Linux, your answers start it).

   ![The installer's first page: the game it found, where it goes, both ticks](images/installer-first-page.png)
4. It works for a few minutes the first time (about five on a fast computer), showing each step: getting the tools,
   unpacking its builder, then the builder's steps (from "Checking your game and the tools" through "Testing the copy
   with a quick fight" to "Tidying up"), then Steam's Play button. If it is stopped partway (on Windows, closing its
   window asks first), running it again goes on from where it stopped.
5. When it sets Steam's Play button and Steam is open, it asks you to close Steam (in Steam: Steam > Exit) and goes on
   by itself once Steam is closed: Steam writes its settings back when it quits, over a change made while it runs.
   **Skip** (on Linux, `S` and Enter) leaves Play as it was. If the game already has a launch option of yours in Steam,
   it asks before replacing it; uninstalling puts yours back.

   ![The work page waiting for Steam to close, with Skip](images/installer-steam-panel.png)

   ![The question when the game already has a launch option of yours](images/installer-replace-launch-option.png)
6. It ends with "Done. Press Play in Steam: it starts the modded game". On Windows its last page has **Open LoKR Mod
   Studio**, **Open the Mods folder** and **Close**; on Linux it says where Mod Studio and the Mods folder are.

   ![The last page on Windows](images/installer-last-page.png)

### What it changes

- **The modded game's folder** (`LoKR Moddable`):
  - `game/`: the modded copy (your game's files, without the library that talks to Steam, with the moddable game's code
    in), its `Mods` folder for your mods, and LoKR Mod Studio (`lokr-mod-studio.exe`);
  - `installer/`: the installer's downloads, the builder it carries, its log (`install.log`) and a copy of the
    installer itself;
  - `work/` (the builder's work files and logs), `tools/` (AssetRipper), the launchers (`play-moddable.cmd` and
    `play-studio.cmd` on Windows; `play-moddable.sh`, `play-studio.sh` and `steam-launch.sh` on Linux), and
    `lokr-install.txt`, the installer's record of what it did.
- **What it downloads**, into that folder only, each file checked by its length and SHA-256 before it is used: on
  Windows, Python 3.14.11's embeddable package (from python.org, about 12 MB) and the .NET runtime 10.0.16 (from
  Microsoft, about 35 MB); on Linux, the .NET runtime 10.0.16 (about 35 MB). Its builder downloads AssetRipper 2.0.0
  (the tool that reads your game's files, from its GitHub release), checked by its SHA-256 too.
- **Steam's launch option for Legends of Kingdom Rush** (in Steam: the game's Properties > General > Launch Options),
  set to start the modded game, only while Steam is closed. It is the only Steam setting it changes.
- **Shortcuts:** **LoKR Mod Studio** and **LoKR Moddable** (the modded game, without Steam) on the desktop and in the
  Start menu on Windows, in the applications menu on Linux.
- **Your Steam saves, copied over** (ticked unless you untick it; on Linux, answer `y`): on a first install, while the
  modded game has no saves yet, the installer copies your Steam game's saves into it (the newest of each slot, from the
  game's save folder or Steam Cloud's copy) and says so. Later installs and updates never touch the modded game's saves.
- **A note of where you installed it** (`%LOCALAPPDATA%\LokrModding\installer` on Windows,
  `~/.local/share/lokr-modding/installer` on Linux), so running the installer again finds it; on Windows also an entry,
  **LoKR Moddable**, in Settings > Apps.

It never changes your Steam game's folder, its saves or Steam Cloud.

## Play

- Press **Play** in Steam: it starts the modded game. The **LoKR Moddable** shortcut starts it without Steam (and
  without developer mode).
- The modded game keeps its own saves, apart from your Steam game's: it starts from your Steam saves if the installer
  copied them, else as a new game. Progress made in the modded game stays there: it is never written back to your Steam
  game, so going back to the plain game finds your Steam saves as you left them.
- **SYNC STEAM SAVES** later: on the slots screen (where you pick a slot), press **SYNC STEAM SAVES**. It warns first
  that it **wipes every slot in the modded game** and replaces them with your Steam saves, showing each slot's Steam
  save (its date, heroes, adventures won, achievements, a run in progress) against the modded game's. **WIPE AND SYNC**
  does it, after keeping a backup of the modded game's slots (in `SteamProgressBackups`, beside them); **PUT BACK**
  restores that backup; **CANCEL** changes nothing. Your Steam saves and Steam Cloud are only read. When it finds no
  Steam saves it says where it looked.
- While Play starts the modded game, your Steam game is still there as it was. To play it from Steam again, run the
  installer again and untick Steam's Play button (on Linux, answer `n`), or uninstall.

## The developer menu (cheats and tools)

Press the key under **Escape** (`` ` `` on a US keyboard; it is the same key on any keyboard, whatever it types) on any
screen: the **Developer menu** drops down from the top. Press it again, or **Escape**, to close it.

- It lists what you can do **on this screen** (in a fight: win it, heal or revive the party, kill a unit, spawn units,
  play the enemies too; on the map: reveal it, gold, items, recruits, shops, skip fights; on the atlas: unlock heroes
  and adventures, the arena), then the party, the run, your profile and the game (its speed, hiding the HUD for
  pictures, the language).
- `/` searches (Enter runs the best match), Up and Down pick a row and Enter runs it. The star keeps a row among your
  **favourites** at the top (they start with healing the party, winning the fight and the game's speed); your
  **recent** commands are under them. A short message at the bottom says what each command did.
- **Cheats change your save.** Rows tagged **changes your save** change the run or the profile you are playing, for
  good: there is no undo. Make a copy of your saves first if you care about them.
- Once you cheat, **Steam achievements and leaderboard scores are off until you quit the game** (the menu's bottom line
  says so); your profile still keeps its own achievements. An achievement you earn while cheating never reaches Steam,
  not even in a later game without cheats (reset it in the menu and earn it again to get it on Steam).
- The game's own old debug tools are gone: Ironhide's debug panel and the debug window's Ctrl+Shift+F1 to F4 keys
  (they opened for everyone). The menu has their useful parts, among them showing the fight's hexes, the frames a
  second, the fight's combat log and outlining text boxes, under The game. In developer mode F7 still opens the
  console.
- Rebind the key in the options window's **MOD SETTINGS** tab (**Developer menu**, under Game). Mods can add their own
  sections to the menu.

## Where mods go

Put each mod's folder in `LoKR Moddable/game/Mods` (on Windows, the installer's **Open the Mods folder** opens it). A
mod is a folder with a `mod.json` in it: unzip a mod you downloaded so that the folder holding `mod.json` sits directly
in `Mods` (`Mods/a-mod/mod.json`, not `Mods/a-mod/a-mod/mod.json`). Then start the game.

The title screen's **MODS** button lists the mods: select one to switch it off or on (from the next start). It shows the
folder too (**Change** picks another, **Open folder**, **Use default**).

## Updating

Run the installer again: the newer one after a new release, or the copy it keeps in `LoKR Moddable/installer/`. It finds
the modded game where you put it and offers **Update** (on Linux: `Update it (U), uninstall it (R) or quit (Q)? [U]`).

![Run again on Windows: Update, Uninstall or Close](images/installer-update-uninstall.png)
Updating makes again only what changed and keeps your mods; your answer for Steam's Play button stays as it was unless
you change it. If the modded game or Mod Studio is open, it asks you to close them and waits.

**Told of a newer release** (from the release after 0.1.0): the modded game's title screen (beside the MODS button) and
Mod Studio's mods page say when a newer release is out, for example "LoKR modding 0.2.0 is out (you have 0.1.0)", with
**Open the Releases page** (it opens in your browser only when you press it) and **Not now** (hidden until a newer one).
Then download that release's installer and choose **Update**. Nothing is ever downloaded or installed by itself.
To know, the game and Mod Studio each ask GitHub's list of releases at most once a day: an ordinary request that sends
nothing about you, your game or your mods; offline, they quietly say nothing. Mod Studio's Settings > Updates turns its
check off. The copy knows its own release from `game/release-version.txt`, which the installer writes.

## Uninstalling

Run the installer again (the copy in `LoKR Moddable/installer/` will do) and choose **Uninstall** (on Linux: `R`, then
`y`). With Steam closed (it asks and waits), it:
- puts Steam's Play button back (to your own launch option, if it replaced one);
- removes the modded game, its shortcuts and launchers, the installer's downloads and its own folder, its note and (on
  Windows) its entry in Settings > Apps;
- keeps your mods in `LoKR Moddable/game/Mods` (the folder goes too when it holds none).

On Windows, the **Uninstall** of LoKR Moddable's entry in Settings > Apps opens the installer on its uninstall
question.

![The uninstall question](images/installer-uninstall-question.png)

The modded game's saves and settings stay, as a game's saves do: on Windows in
`AppData\LocalLow\IronhideGameStudio\Legends Moddable` in your user folder (Mod Studio's in
`AppData\LocalLow\LokrModding\LoKR Mod Studio`); on Linux in the same folders inside the game's Proton prefix
(`steamapps/compatdata/1904860/pfx/drive_c/users/steamuser/`).

## When something goes wrong

The installer says what stopped it, in its window or its terminal. Fix that and run it again: it goes on from where it
stopped.

- **"Legends of Kingdom Rush wasn't found in Steam's libraries":** install it from Steam. On Windows, **Find the game's
  folder...** takes the folder holding `legends.exe`; on Linux, run
  `./lokr-moddable-installer --game "<the game's folder>"`.
- **"The game's Proton prefix isn't there yet"** (Linux): start the game once from Steam, quit it, and run the
  installer again.
- **"Python 3.8 or later is needed"** (Linux): install `python3` with your system's package manager.
- **"... couldn't be downloaded from ..."**, or **"the download of ... isn't the pinned file"**: check your internet
  connection and run it again (a wrong file is deleted, never used).
- **"The modded game or Mod Studio is still open"**: close them; it goes on by itself.
- **Steam's Play button wasn't set** (Steam stayed open, or you kept your own launch option): run the installer again
  with Steam closed, or start the game with the **LoKR Moddable** shortcut.
- **"The build stopped at ..."**: the builder stopped at the step it names, and its last words, saying why, follow
  (all of them are in the log it names, `LoKR Moddable/installer/install.log`). Two you may meet at the first step
  ("check"):
  - "... GB free where the workspace goes; it needs about 6": free some space, or choose another folder;
  - "the game is a build this repository isn't made for": your game isn't the Steam build this release was made for
    ([versions.md](versions.md)).

### Where the logs are

- **The installer and its builder:** `LoKR Moddable/installer/install.log` holds everything both printed; the builder's
  own step logs are in `LoKR Moddable/work/logs/`.
- **The modded game:** `Player.log` in `AppData\LocalLow\IronhideGameStudio\Legends Moddable` on Windows (on Linux,
  inside the game's Proton prefix, as above). A mod's problems are listed there (lines from the mod loader) and on the
  title screen's MODS menu.
- **Mod Studio:** `Player.log` in `AppData\LocalLow\LokrModding\LoKR Mod Studio`.

### Reporting a bug

The options window's **BUG REPORT** button (in the pause menu too) opens **Report a bug**. Write what happened, and if
you'd like an answer, a Discord name or an email. The list shows exactly what goes with it: always a summary (the
game's and the mods' versions, your system, where you were in the game) and the game's logs; the mod list and a
screenshot unless you untick them; your save file and the mods' own files only if you tick them. **Send** puts the
report on the LoKR modding report server (`lokr-reports.dippd.app`), where the people making the mod tools read it; it
is kept there for 180 days, then deleted, and the game shows the report's id so you can mention it. The server keeps a
salted hash of your internet address (to limit how many reports come from one place), never the address. Nothing
leaves your computer until you press Send: **Save only** just writes the zip (in `reports/` in the game's settings
folder), and **Look at it first** writes it and opens its folder, so you can see what would go. Either way you can send
that zip to whoever made the mod the problem is about.

### Mods

- **Turning a mod off:** the title screen's MODS button lists the mods; select one to switch it off or on (from the
  next start). Or set `"enabled": false` in its `mod.json`, or move its folder out of `Mods`.
- **A save played with a mod:** removing that mod can leave the save using things that are gone; put the mod back to
  continue it.

## Other ways

### By hand: the builder, without the installer

The installer runs the repository's builder, `builder/lokr-game.py`, which you can run yourself (for example to choose
its steps).

What you need: Python 3.8 or later (on Windows from python.org, "Add python.exe to PATH" ticked), the .NET SDK 10
or later (free, no account: https://dotnet.microsoft.com/download; on Windows `winget install Microsoft.DotNet.SDK.10`),
about 6 GB of free disk space and an internet connection the first time (it downloads AssetRipper, the Roslyn compiler
and its data tool's library, each checked by hash). On Linux, start the game from Steam once first.

1. Get the `lokr-mod-studio` repository (its Releases page's source zip, unzipped, or
   `git clone https://github.com/DippityDapper/lokr-mod-studio`).
2. Quit the game and run, in a terminal in that folder:
   ```
   python builder/lokr-game.py
   ```
   (`py` also works on Windows; `python3` on Linux). It finds the game through Steam and builds the copy into
   `LoKR Moddable` in your home folder (`--out "<folder>"` for another; on Linux keep it under your home folder, or
   Steam can't start it). If it stops, run the same command again: it goes on from where it stopped. It puts Mod Studio
   in the copy too, with the shortcuts (`--no-shortcuts` makes none; `--no-studio` leaves Mod Studio out).
3. Put mods in `LoKR Moddable/game/Mods` (each mod a folder with its `mod.json`).
4. Play it: `LoKR Moddable/play-moddable.cmd` on Windows (or `game/legends.exe` itself),
   `LoKR Moddable/play-moddable.sh` on Linux. For Steam's Play button, let the builder set the game's launch option,
   with Steam closed: `python builder/lokr-game.py steam-launch on` (`--dev` for developer mode; `off` takes it out
   again; `status` shows it and whether it is in developer mode). Or set it yourself (in Steam: the game > Properties >
   General > Launch Options) to the line the builder prints at the end:
   `"<...>\LoKR Moddable\game\legends.exe" %command%` on Windows, `"<...>/LoKR Moddable/steam-launch.sh" %command%`
   on Linux. While it is set, Play starts the moddable copy; clear it to play your Steam game as before.
5. Uninstalling: `python builder/lokr-game.py uninstall` (Steam closed): Steam's Play put back, the shortcuts and the
   copy's files removed, your mods kept.

After updating the repository, run the builder again (your `Mods` folder is kept). A Steam update of the game would need
a new version of this repository: the builder names your game's build and stops on one it isn't made for.

### The Unity build

The moddable game as a Unity project, with its own player, is for modders who make asset bundles or scenes in Unity:
[install.md](install.md), "The Unity build".
