# Sharing a mod

A mod is one folder in the game's mods folder (its name is the mod's id), with a `mod.json` and the game's files for
everything you made. That folder is what players need.

1. Check its content (`tools/check-content.sh`, `project/docs/content-checks.md`, or developer mode's problems list,
   F8) and try it in the moddable game.
2. Set its **version** in `mod.json` (for example `1.0.0`, raised each time you share a new one). Players' saves note
   the version they were played with.
3. Zip the mod's folder (the folder itself, so the zip holds `<mod id>/mod.json` and the rest), and share the zip.
   Leave out a mod's sources (`source/` and `kit/`, which the game never reads) if you don't want to share them.
4. Tell players to install LoKR Moddable with its installer ([players.md](players.md)) and to unzip your mod into its
   `Mods` folder (`LoKR Moddable/game/Mods`; the installer's **Open the Mods folder** opens it), so the folder holding
   `mod.json` sits directly in `Mods`.

What `mod.json` says:
- `id`, `name`, `version`: your mod; the id is its folder's name and must stay the same between versions.
- `gameApi`: the content API version the mod was made with (the tools write it); the game says when a mod needs a
  newer one than it has.
- `dependencies`: ids of mods yours needs (each must be installed too), and `loadAfter`: mods yours goes after when
  they are there, so your patches of their content apply on top.
- `enabled`: `false` keeps it installed but off.
- `saveRenames`: ids your mod renamed since an earlier version, so saves made with that version keep working.

To try it as players will, put the mod's folder in `LoKR Moddable/game/Mods` and press Play in Steam. With Play in
developer mode (the installer's "in developer mode" tick, [install.md](install.md)) the game shows the mods' problems
(F8), reloads the mods without a restart after you change them (F5) and opens the debug console (F7).

A mod must not hold the game's own files (its art, sounds or data copied out of the game): make your own, or patch the
game's (`.patch.json`) and name its art by name, which the game loads from the player's own copy.
