# 1. Install Mod Studio and the game

## What you'll make

Two programs on your computer, made in one go by one installer: **LoKR Moddable**, a modded copy of your own Steam game
of Legends of Kingdom Rush, where you play and try your mods, and **LoKR Mod Studio**, where you make characters and
abilities. Both are built on your computer from your own Steam copy of the game, so nothing of the game is ever
downloaded or shared, and your Steam game, its saves and Steam Cloud are left as they are.

You install them once. After that, you start Mod Studio from its shortcut and get going (tutorial 2).

## Before you start

- **Legends of Kingdom Rush from Steam**, installed.
- **Windows 10 or 11**, or **Linux** with the game running through Steam's Proton. On Linux, start the game from Steam
  once and quit it, and have Python 3.8 or later (`python3`), which nearly every Linux system already has.
- **About 6 GB of free disk space** where the modded game goes.
- **An internet connection the first time:** the installer downloads the tools its builder needs.

No Unity to install, and on Windows no Python or .NET either: the installer gets what it needs into its own folder.

## Install

1. Download the installer from the Releases page of the `lokr-mod-studio` repository,
   https://github.com/DippityDapper/lokr-mod-studio/releases (the latest release, under Assets):
   **lokr-moddable-installer.exe** on Windows, **lokr-moddable-installer** on Linux.
2. Run it.
   - **Windows:** double-click it. It isn't signed, so Windows may say it protected your PC: choose **More info**, then
     **Run anyway**. It doesn't ask for administrator rights.

     ![Windows' SmartScreen after More info](images/t01-smartscreen.png)
   - **Linux:** make it runnable (`chmod +x lokr-moddable-installer`, or "Allow executing as a program" in the file's
     properties), then double-click it (it opens a terminal) or run `./lokr-moddable-installer` in a terminal. It first
     asks `Install it (I) or quit (Q)? [I]`: press Enter.
3. It shows the game it found through Steam and asks two things:
   - **Where the modded game goes** ("Put the modded game in"): `LoKR Moddable` in your home folder, unless you choose
     another (on Windows, **Browse...** makes a `LoKR Moddable` folder in the folder you pick). On Linux, keep it under
     your home folder, or Steam can't start it.
   - **Whether Steam's Play button starts the modded game, in developer mode so LoKR Mod Studio connects to it:** keep
     both ticks on Windows, **Steam's Play button starts the modded game** and **in developer mode, so LoKR Mod Studio
     connects to it**; on Linux, press Enter for yes. Developer mode is what lets Mod Studio connect to the running game
     ([tutorial 21](21-link-to-the-game.md)).

   Then choose **Install** (on Linux, your answers start it).

   ![The installer's first page: the game it found, where it goes, both ticks](images/t01-first-page.png)
4. It works for a few minutes the first time (about five on a fast computer), showing each step: getting the tools
   (on Windows Python 3.14.11, about 12 MB, and on both the .NET runtime 10.0.16, about 35 MB, each checked by its
   length and SHA-256), unpacking its builder, then the builder's steps, which fetch AssetRipper, build the modded copy
   and Mod Studio from your game and test the copy with a quick fight ("Testing the copy with a quick fight").
5. When it sets Steam's Play button and Steam is open, it asks you to close Steam (in Steam: Steam > Exit) and goes on
   by itself once Steam is closed. If the game already has a launch option of yours in Steam, it asks before replacing
   it (uninstalling puts yours back).

   ![Waiting for Steam to close](images/t01-steam-panel.png)
6. It ends with "Done. Press Play in Steam: it starts the modded game (in developer mode, so LoKR Mod Studio connects to
   it)." You now have:
   - the modded game in `LoKR Moddable/game`, with its own `Mods` folder;
   - **LoKR Mod Studio** in the same folder, with a shortcut: on the desktop and in the Start menu on Windows, in
     your applications menu on Linux (and **LoKR Moddable**, the game without Steam and without developer mode).

   ![The last page on Windows: Open LoKR Mod Studio, Open the Mods folder](images/t01-last-page.png)

## Start Mod Studio

7. Start **LoKR Mod Studio** from its shortcut (on Windows, or the installer's **Open LoKR Mod Studio** button).
   Without a shortcut: `LoKR Moddable/play-studio.cmd` on Windows (or `LoKR Moddable/game/lokr-mod-studio.exe` itself),
   `LoKR Moddable/play-studio.sh` on Linux.

   A window called **LoKR Mod Studio** opens, on the modded game's own **Mods** folder (tutorial 2).

8. Press **Play** in Steam to start the game. In developer mode, Mod Studio's top bar shows the link as soon as the game
   is up ([tutorial 21](21-link-to-the-game.md)). Mod Studio's **Start the game** button starts it in developer mode
   too.

Mod Studio keeps its own settings (the mods folder, the language, saved play tests), its log and its bug reports apart
from the game's: in `AppData\LocalLow\LokrModding\LoKR Mod Studio` in your user folder on Windows, and on Linux in the
same folder inside the game's Proton prefix (`steamapps/compatdata/1904860/pfx/drive_c/users/steamuser/`).

## Update and uninstall

Run the installer again: the newer one after a new release, or the copy it keeps in `LoKR Moddable/installer/`.

From the release after 0.1.0, you are told when a newer one is out: Mod Studio's mods page (and the game's title screen,
beside **MODS**) says, for example, "LoKR modding 0.2.0 is out (you have 0.1.0)", with **Open the Releases page** (your
browser opens it only when you press it) and **Not now** (hidden until a newer one). Download that release's installer
and choose **Update**. Nothing is downloaded or installed by itself. To know, Mod Studio asks GitHub's list of releases
at most once a day: an ordinary request that sends nothing about you or your mods. **Settings > Updates** turns it off.

![Run again: Update, Uninstall or Close](images/t01-update-uninstall.png)

- **Update** makes again only what changed and keeps your mods. Close the modded game and Mod Studio first (if they
  are open, it asks and waits).
- To switch Steam's Play button back to your Steam game, untick it (on Linux, answer `n`) and update.
- **Uninstall** (on Linux: `R`, then `y`), with Steam closed: Steam's Play button put back, the modded game, Mod
  Studio, the shortcuts and the installer's files removed, your mods in `LoKR Moddable/game/Mods` kept. On Windows,
  the **Uninstall** of LoKR Moddable's entry in Settings > Apps opens the installer on that question.

Everything the installer changes, and where it keeps things: `project/docs/release/players.md` in the `lokr-modding`
repository ("What it changes").

## If something goes wrong

- **The installer stops:** it says what stopped it; fix that and run it again, and it goes on from there. When the
  builder stops it names the step and shows the builder's last words, saying why; all of them are in
  `LoKR Moddable/installer/install.log`, its step logs in `LoKR Moddable/work/logs/`.
- **It can't find the game:** install it from Steam. On Windows, the window's **Find the game's folder...** button
  takes the folder holding `legends.exe`; on Linux, `./lokr-moddable-installer --game "<the game's folder>"`.
- **"The game's Proton prefix isn't there yet"** (Linux): start the game once from Steam, quit it, and run the
  installer again.
- **Steam's Play button wasn't set** (Steam stayed open, or you kept the game's own launch option): run the installer
  again with Steam closed.
- **Mod Studio says "Not running" while the game runs:** the game isn't in developer mode (the **LoKR Moddable**
  shortcut starts it without). Start it from Mod Studio's **Start the game**, or run the installer again with "in
  developer mode" ticked and press Play in Steam.
- **No shortcut:** the launchers (`play-studio.cmd`, `play-studio.sh`) are always in `LoKR Moddable`.

## Without the installer

The installer runs the repository's builder, which you can run yourself with Python 3.8+ and the .NET SDK 10
(`project/docs/release/players.md`, "By hand: the builder, without the installer"): in the repository's folder, with
Steam closed, `python builder/lokr-game.py --steam-launch-option --dev` (`py` also works on Windows; `python3` on
Linux). Later, with Steam closed, `python builder/lokr-game.py steam-launch on --dev` sets Play in developer mode,
`steam-launch off` puts it back, `steam-launch status` says which is set, and `uninstall` takes it all out again.

*Working on Mod Studio itself?* It can still be built with Unity from its own folder (`mod-studio/tools/build-studio.sh`,
Linux, Unity 2020.3.18f1); the program is the same.

## Where next

[Your first mod](02-first-mod.md).
