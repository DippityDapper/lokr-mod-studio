# The Examples' art and sounds

Mod Studio's Examples (**Start from an Example**) use these files, which are copied into your mod's `source/examples/`
when you make an Example. None of the game's art is here. **Share this mod** puts the credits below in the README it
writes into a shared mod (`README-<mod id>.txt`) when an Example's art is in it.

- **The heroes** are the **Pixel Prototype Player** pack: its licence lets it be modified, or used personally and
  commercially, with no credit required. We credit it anyway, with thanks. Only the poses the Examples play are here,
  put together into new files.
- **The effects** are from **PVFX Foundry** by Studio Deimos (pvfx.deimos.studio), released under Creative Commons Zero
  (CC0 1.0, http://creativecommons.org/publicdomain/zero/1.0/): free for any project, no credit required. As the pack
  suggests: *VFX from PVFX Foundry by Studio Deimos*. Each look's frames are cut from its sheet, put in one box round
  the point it shows at, at the size drawn (Mod Studio draws them with Sharp pixels). The abilities' icons were made from the
  same effects' frames for the Pixel Prototype showcase.
- **The chime and the sound card's speaker** are by Kenney (www.kenney.nl), CC0.

`tools/examples/make-example-art.sh` makes the folder again from the packs (this file is kept as it is).

| File or folder | What | From |
|---|---|---|
| `proto-blade.aseprite` | Proto Blade, the melee hero, as one Aseprite file (96 × 84, one layer, Body): tags Idle, Walk, Attack, Spin, Slam, Cast, Hurt, Dodge, Victory and Die, each frame's time as drawn | Pixel Prototype Player (`player.aseprite`: idle, run, idle_transition, die; `player_combat.aseprite`: attack_01, combo_01_attack_04, ground_slam, punch_03, guard_impact, guard) |
| `proto-marksman/` | Proto Marksman, the ranged hero, as PNG frames: a folder per animation (Idle, Walk, Attack, Cast, Signal, Hurt, Dodge, Victory, Die), frames numbered from `0.png` | Pixel Prototype Player (its frame folders: idle, run, combat_gun_fire, combat_gun_reload, look_up, idle_transition, roll, combat_gun_aim, die) |
| `proto-arcanist.png`, `proto-arcanist.json` | Proto Arcanist, the magic hero, as a sprite sheet and its data as Aseprite exports them (packed and trimmed, JSON Hash with its tags: Idle, Walk, Attack, Cast, Nova, Pull, Hurt, Dodge, Victory, Die) | Pixel Prototype Player (`player.aseprite`: idle, walk, crouch, interaction_pull, idle_transition, front_flip, look_up, die; `player_combat.aseprite`: punch_02, punch_01) |
| `cards/` | The heroes' gallery cards: a pose each, four times as big | Pixel Prototype Player (combat_guard, combat_gun_aim, combat_punch_02) |
| `effects/jade-spark/` | Jade Edge's and Cyclone Slash's hit | PVFX Foundry `impacts/hit-spark` (venom) |
| `effects/cyclone/` | Cyclone Slash's cast | PVFX Foundry `melee/whirlwind-cyclone-slash` |
| `effects/ground-slam/` | Earthshatter's hit | PVFX Foundry `impacts/ground-slam` |
| `effects/power-aura/` | Power Up's cast (the buff) | PVFX Foundry `status/power-up-aura` (venom) |
| `effects/tracer/` | Quickdraw's and Fan the Hammer's projectile | PVFX Foundry `scifi/bullet-tracer` |
| `effects/bullet-hit/` | Quickdraw's and Fan the Hammer's hit | PVFX Foundry `scifi/bullet-impact` |
| `effects/orbital-beam/` | Orbital Strike's hit | PVFX Foundry `scifi/orbital-strike-beam` |
| `effects/arcane-bolt/` | Arcane Bolt's projectile (the shot) | PVFX Foundry `projectiles/arcane-bolt-flight` |
| `effects/arcane-burst/` | Arcane Bolt's hit (the effect) | PVFX Foundry `explosions/arcane-burst` |
| `effects/frost-nova/` | Frost Nova's cast | PVFX Foundry `ice/frost-nova` |
| `effects/fire-burst/` | Phoenix Flare's hit (the area ability) | PVFX Foundry `projectiles/fireball-impact` |
| `effects/time-stop/` | Time Stop's cast | PVFX Foundry `arcane/time-stop` |
| `icons/` | The abilities' icons (jade-edge, cyclone-slash, earthshatter, power-up, quickdraw, fan-the-hammer, orbital-strike, arcane-bolt, frost-nova, phoenix-flare, time-stop), each a frame of its effect on a dark tile | PVFX Foundry, made for the Pixel Prototype showcase |
| `icons/chime.png` | A speaker (the sound's card) | Kenney Game Icons (audioOn, white) |
| `sounds/chime.wav` | A chime (the sound) | Kenney Interface Sounds (confirmation_002) |
