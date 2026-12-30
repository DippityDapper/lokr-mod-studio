# tools/archive

Tools for work that is finished. They are kept as a record and are not expected to run as they are.

- `luaconv/`: the Lua-to-JSON/C# converters from workstream K (`convert_quests.py`,
  `convert_encounters.py`, `convert_config.py`, `convert_data.py`). Their input, the game's Lua
  content, was removed in K7 (2026-10-18) and exists only in
  `../../backups/pre-k7-scripts-and-lua-2026-10-17.tar.zst`. They run again since 2026-11-16 for
  old mods' Lua: they find the game's helper sources wherever the assembly
  split put them, and the C# they emit uses today's names (`AbilitiesHelper`, `TextOf`; the K7
  renames). Every Lua file of the Official Pack converts. The mod
  kit's importer runs `convert_quests.py` and `convert_encounters.py` on old mods' Lua, with
  `--class-prefix` naming the hook classes after the mod (AB23c).
- `lua-inventory.py`: the K1 inventory of the Lua content (`../../docs/modding/lua-inventory.md`).
- `kit/`: what only the Unity mod kit used, archived with it on 2026-12-27 (Mod Studio replaces the kit,
  which stays readable in `../../../archive/mod-kit` as Mod Studio's feature reference): the tools project's generator
  (`make-tools-project.py`, its slices `tools-project/ported.json` and its tests `tests/test_make_tools_project.py`),
  the build lanes of the reconstruction and the kit (`lane.sh`) and the base game import's first trial (`ad0-trial/`).
  Their paths assume they ran from `tools/` beside a `mod-kit/`.
