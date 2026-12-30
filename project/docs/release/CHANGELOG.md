# Changelog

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
