# lokr-mod-studio

Modding tools for Legends of Kingdom Rush: a moddable version of the game, built on your machine from your own
copy of the game.

This is a fan project. Ironhide Game Studio know of it, and it contains none of their code, art, sounds, data or
text: the builder makes those on your machine from your copy of the game.

It has these parts:
- the LoKR Moddable installer (`installer/`, built for each release: `lokr-moddable-installer.exe` for Windows,
  `lokr-moddable-installer` for Linux on the Releases page): one double-click makes the modded game, a moddable copy of
  your Steam game with its own saves, sets Steam's Play button to start it and adds LoKR Mod Studio's shortcut;
  running it again updates or uninstalls;
- the builder (`builder/`) the installer runs: `builder/lokr-game.py` makes that copy without Unity, also by hand
  (Python and the .NET SDK); `builder/lokr-build.py` makes the moddable game's Unity project, with its player for
  Windows or Linux, from your copy of the game;
- Mod Studio (`mod-studio/`), the modding program: make characters, abilities and effects, try them on its own stage
  and in the running game; the builder compiles it into the moddable copy, with its own shortcut.

Start here:
- Players: download the installer from this repository's Releases page and run it, then see
  `project/docs/release/players.md` (where mods go, updating, uninstalling; the builder by hand).
- Modders: the same installer (Mod Studio's first tutorial, `mod-studio/docs/tutorials/01-install.md`, walks through
  it); `project/docs/release/install.md` (the installer, the builder by hand, the Unity build), then the modder's guide
  (`project/docs/modding/README.md`: every kind of content as files in a mod's folder), and
  `project/docs/release/sharing.md` to share what you made.
- Versions and changes: `project/docs/release/versions.md`, `CHANGELOG.md`.

Licence: MIT (see LICENSE), for this repository's own work. What the installer carries and fetches of others' work,
under their own licences, is listed in THIRD-PARTY-NOTICES.md.
