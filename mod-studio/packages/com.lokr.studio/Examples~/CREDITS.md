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
  same effects' frames.
- **The chime and the sound card's speaker** are by Kenney (www.kenney.nl), CC0.
- **The map and atlas Examples' art** (`map/`, `atlas/`) is Kenney's too, CC0: parchment and ink drawings from the
  Cartography Pack, sea, sand and a palm from the Pirate Pack and the polaroid's hills from Background Elements Redux,
  as the archived Unity kit's Examples had them. Mod Studio paints the Example map's and atlas's pictures from them
  when one is made (the roads inked along the game's own curves), so only the parts are here.

- **The pictures of the map's scenery, the marker, the comic, the item, the achievement and the place to fight**
  (`scenery/`, `markers-and-comics/`, `items/`, `battlefields/`) were drawn for Mod Studio (the same as the tutorials'
  art): our own, free to use and change like the rest of Mod Studio.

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
| `icons/` | The abilities' icons (jade-edge, cyclone-slash, earthshatter, power-up, quickdraw, fan-the-hammer, orbital-strike, arcane-bolt, frost-nova, phoenix-flare, time-stop), each a frame of its effect on a dark tile | PVFX Foundry |
| `icons/chime.png` | A speaker (the sound's card) | Kenney Game Icons (audioOn, white) |
| `sounds/chime.wav` | A chime (the sound) | Kenney Interface Sounds (confirmation_002) |
| `map/parchment.png` | The Example map's parchment, its folds evened out | Kenney Cartography Pack |
| `map/rocksMountain.png`, `map/rocksTall.png`, `map/treePines.png`, `map/treePineLarge.png`, `map/lake.png`, `map/houses.png`, `map/tent.png`, `map/campfire.png`, `map/castle.png` | The Example map's ink drawings (from the pack's vector sheet, at 2.5 times the size of its largest PNGs) | Kenney Cartography Pack |
| `atlas/sea.png`, `atlas/sand.png`, `atlas/palm.png` | The Example atlas's sea, sand and palms | Kenney Pirate Pack |
| `atlas/picture.png` | The Example atlas's second polaroid's picture | Kenney Background Elements Redux (backgroundColorGrass) |
| `scenery/windmill/`, `scenery/crow/`, `scenery/cart.png` | The Example map's windmill whose sails turn (eight frames, clicked), its crow flapping along a path (four frames), and the cart the Example quest puts on the map | Drawn for Mod Studio (`tools/examples/make-scenery-tutorial-art.py`) |
| `markers-and-comics/camp.png`, `camp-burning/`, `camp-ashes.png` | The Example marker: a camp's tent, the tent catching fire (six frames), its ashes | Drawn for Mod Studio (`tools/examples/make-content-tutorial-art.py`) |
| `markers-and-comics/page1.png`, `page2.png`, `page2-left.png`, `page2-right/` | The Example comic's two pages and the two panels over the second (the right one a lantern flickering, four frames) | Drawn for Mod Studio (`tools/examples/make-content-tutorial-art.py`) |
| `items/oil/`, `items/star/` | The Example item's icon (a flask of lantern oil, its flame flickering, four frames) and the Example achievement's (a twinkling star, four frames) | Drawn for Mod Studio (`tools/examples/make-content-tutorial-art.py`) |
| `battlefields/dusty-ground.png`, `standing-stone.png`, `lantern/`, `leaves.png` | The Example place to fight's ground, its standing stone, a lantern whose light breathes (four frames) and the hanging leaves of its edges | Drawn for Mod Studio (`tools/examples/make-battlefield-tutorial-art.py`) |
