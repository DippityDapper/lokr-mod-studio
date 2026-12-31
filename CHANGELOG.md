# Changelog

## 0.2.0: mods from servers, update notices and shaders of your own (2026-12-31)

To update from 0.1.0, download the new installer from the Releases page, run it and choose **Update**: it builds the
copy again (about as long as the first install) and keeps your mods, saves and Steam's Play choice.

- **Mods from servers:** the Mods screen (MODS on the title screen) now has **Installed**, **Browse** and **Servers**.
  Browse lists every added server's mods with their picture, author, version, size and what they need, marks the ones
  that carry C#, and DOWNLOAD fetches a mod, checks it against the server's list and leaves it off until you turn it
  on. Installed marks mods whose server has a newer version. The game's own server is there from the start; you can
  add others, and adding one (or browsing it the first time) warns you to add only servers you trust, since a mod's C#
  runs like any program. Anyone can run a server: it is plain files (`project/docs/modding/mod-servers.md`, made with
  `project/tools/mod-catalog.py`).
- **Update notices:** from this release on, the game's title screen (beside MODS) and Mod Studio's mods page tell you
  when a newer release is out, with a button to the Releases page. They ask GitHub at most once a day and never
  download or install anything; Mod Studio's Settings can switch its notice off.
- **Shaders of your own (content API 3.27):** an effect, a projectile, a particle layer or a character can use a shader
  or material from the mod's own bundle, with its colours and numbers set in the mod. In Mod Studio: **From your
  bundle** on the Effects screen; tutorial 57 builds one with Unity.
- **Building-block shaders, no Unity (content API 3.28):** the game's own shader made of stacked blocks (picture
  layers moving through it, dissolve, colour ramps, rim glow, brightness and pulse, masks, frames fading into each
  other, blends and warps) on effects, projectiles, particle layers and characters. In Mod Studio: **Building blocks**,
  each block a card you switch off, move, take out and tune, and six ready stacks (burning away, frozen edge, ghostly,
  flowing energy, shadow, heat haze); tutorial 58. A block the game can't use is reported and left out, never an
  error.
- **Fixes and polish:** Undo right after giving a character much bigger art brings the old art back as it was; the
  quick fight plays effects' sounds and follows 2× and 4×; files dragged onto Mod Studio from Windows' Explorer are
  taken; a mod imported before imports again over its earlier import; the installer waits and tries again when
  Windows briefly holds a file it moves (antivirus scans); a flipbook's harmless note is no longer shown as a warning.
- **The tutorials:** 58 written tutorials, 29 of them also guided inside Mod Studio.
- **Known limits:** as in 0.1.0 (Windows is the tested system; the installer isn't signed; a Steam update of the game
  needs a new release), except that mods now come from servers too. The game's own server has no mods yet.

## 0.1.0: the first testers' release (2026-12-30)

The first release handed out: **LoKR Moddable** (the modded game, built on your computer from your own Steam copy of
Legends of Kingdom Rush) and **LoKR Mod Studio** (the modding program), made in one go by one installer.

- **What you need:** Legends of Kingdom Rush from Steam, on Windows 10 or 11 (tested), or on Linux with the game running
  through Steam's Proton and Python 3.8 or later; about 6 GB of free disk space; an internet connection the first time
  (the installer downloads the tools its builder needs, each checked by its length and SHA-256).
- **Installing:** download `lokr-moddable-installer.exe` (Windows) or `lokr-moddable-installer` (Linux) from the
  Releases page and run it (`mod-studio/docs/tutorials/01-install.md`). It makes the moddable copy with Mod Studio in
  it, sets Steam's Play to start it in developer mode (so Mod Studio connects) and adds the shortcuts; running it again
  updates or uninstalls, keeping your mods. Your Steam game, its saves and Steam Cloud are left as they are.
- **The modded game:** mods from its own `Mods` folder, the Mods menu with each mod's settings, the developer menu (the
  key under Esc: cheats and tools, in every game), live reload while Mod Studio is open, and the **Report a bug** button
  in the options window.
- **Mod Studio:** characters (heroes and enemies) from your own art (Aseprite, Krita, Photoshop, PNG frames or sprite
  sheets) or from the game's own, abilities written as a sentence or in full, effects, projectiles and particles,
  sounds, words and languages, enemy AI, C# of your own, test fights in the running game and a quick fight on its own
  stage, and **Share this mod**. Its own **Report a bug** is in Settings.
- **The Examples** (**Start from an Example**, from **New character**): Proto Blade, Proto Marksman and Proto Arcanist,
  heroes with their abilities and effects, plus a buff, an area ability, a shot, an effect and a sound, each copied
  into your mod with its art and playing at once.
- **The tutorials:** 56 written tutorials (`mod-studio/docs/tutorials/`), from installing to sharing a mod, 28 of them
  also guided inside Mod Studio (**Tutorials** at the top), showing where to click.
- **Known limits:** Windows is the tested system, Linux runs the game through Proton; the installer isn't signed, so
  Windows' SmartScreen asks first (More info, Run anyway); a Steam update of the game needs a new release before the
  builder can make the copy again; Mod Studio's own words are in English; mods are shared as zips by hand (mods from servers inside
  the game come later); Undo right after giving a character much bigger art can bring the old art back at half size
  (its **Hero size** puts it right).
- **Credits:** our own work is MIT licensed. The Examples' and tutorials' heroes are the Pixel Prototype Player pack;
  their effects are PVFX Foundry by Studio Deimos (CC0); Mod Studio's theme, the tutorials' Grub and the Examples'
  chime are Kenney's (CC0); the fonts are Noto Sans (SIL Open Font License) and DejaVu Sans Mono. All of them are in
  `THIRD-PARTY-NOTICES.md`.
