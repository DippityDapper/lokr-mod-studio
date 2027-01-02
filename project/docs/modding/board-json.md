# Battlefields in JSON

A fight's battlefield (an encounter template) can come from a mod:

```
Mods/my-mod/assets/templates/combat_myFight/board.json
```

The folder name is the encounter's id. A quest lists it like any shipped encounter
(`"encounters": ["combat_myFight"]`, `quest-json.md`), and the fight scene and headless fights load
it the same way. The battlefield is built when it loads, either from a shipped battlefield (its art,
size, props and cinematic positions) with the board.json's fight in place of that battlefield's, or,
with no `base`, as a battlefield of its own (below).

A board.json is only needed for a new board (other walkable hexes, props or starting units). To
play an existing battlefield with another script, rules or extra units, an encounter file alone
does it: `"battlefield": "combat_swampInvaders"` in `balance/encounters/.../combat_myFight.json`
(`encounter-json.md`, Battlefield). Several encounters can also share one board.json's battlefield
that way, each choosing one of its variants.

## Start from a shipped battlefield

```bash
tools/board-export.sh combat_swampInvaders Mods/my-mod/assets/templates/combat_myFight/board.json
```

This writes a shipped battlefield's variants, spawns, props and walkable hexes exactly. All 333
shipped battlefields rebuild identically from their export, and copies fight exactly like the
originals (`ModBoardsTests`).

## board.json

```json
{
	"base": "combat_swampInvaders",
	"script": "combat_swampInvaders",
	"variants": [
		{
			"name": "orcs",
			"heroes": [
				{ "position": [3.85, -6.32], "legend": true },
				{ "position": [2.75, -5.32] },
				{ "position": [3.3, -6.82] },
				{ "position": [3.3, -5.82] }
			],
			"enemies": [
				{ "unit": "OrcWarrior", "position": [7.15, -7.32] },
				{ "unit": "OrcWarrior", "position": [9.9, -5.82], "flipped": true }
			]
		}
	]
}
```

- **`base`**: the shipped battlefield whose art, size, props and cinematic positions it uses. Leave it
  out (or `""`) for a battlefield of its own.
- **`script`**: the encounter script it runs (`balance/encounters/<name>.json`, its cinematics and
  win and lose rules). The default is the battlefield's own name: with no such file, the default
  fight logic runs (win by defeating every enemy). A shipped script expects its own battlefield's
  cinematic ids, so borrow one only with its base.
- **`variants`**: the fights the battlefield picks from at random (each run picks one). Without
  it the base's variants stay. In each variant:
  - `heroes`: the party's spawn points (`position`, `legend: true` for the legend's, `flipped`).
  - `enemies`: each with a `unit` (a unit definition id), `position`, and `flipped` to face left.
    A spawn without `config` is an AI enemy (`unitGroup` BadSide, `isAI` True). `config` sets
    the spawn's settings instead (as exported), such as `cinematicIds`, `forcedStates`,
    `isCinematic`, `unitGroup` (`GoodSide` for an ally), `initiativeModifierCircumstance`.
  - `objects`: the props. Without it the base's props stay. With it, each names a `prefab`: one
    the base battlefield uses (the export lists them) or any of the game's scenery, from any
    region (`Forest_Deco_Generic_Rock_1x1_04`, `Arena_Deco_Generic_RockPillar_01`, ...: the
    prefabs of `Game/Scenery/`, the scenario bundle), with `position`, `flipX`, `config`, and
    `parent` (left out: the variant; `./path` inside it; `/` the battlefield; a path from it).
- **`background`**: a picture (`ground.png` in the battlefield's folder is `"background": "ground"`;
  Pictures, below: it may be animated) in place of the base's background art: the base's tiles are switched off and the image covers
  the area they covered, as wide as they were unless **`pixelsPerUnit`** is given, drawn where they
  were. The base's size, board and cinematic positions stay.
- **`floor`**: tiles laid on the base's floor, which is a Unity Tilemap of small cells (0.55 by
  0.5 units): `[{ "tile": "DeepWaterTile", "cells": [[14, -12], [15, -12]] }, { "image": "lava",
  "pixelsPerUnit": 200, "cells": [[9, -12]] }]`. Each part is one of the game's floor tiles by
  name, or an image of the battlefield's folder, and the cells (`[x, y]` of the base's floor
  tilemap) it covers. A game tile is set on its cells, and it and its neighbours pick their edges as
  the game's floors do. The tiles of one terrain set match each other's edges:
  - forest: `LightGrassTile`, `DarkGrassTile`, `SandTile`, `DarkDustTile`, `ShallowWaterTile`,
    `DeepWaterTile`;
  - Silveroak: `SOLightGrassTile`, `SODarkGrassTile`, `SOEarthTile`, `SOWaterTile`;
  - caves: `ClearCaveTile`, `DarkCaveTile`;
  - the tutorial: `TutorialGrassTile`, `TutorialDarkDirtTile`, `TutorialPathTile`.

  An image is drawn on its cells over the floor, centred on each cell at `pixelsPerUnit` (100 unless
  given; the game's floor tiles are 110 by 100 pixels at 200, one cell) on its `pivot` (`[0.5, 0.5]`
  unless given), and the base's tile under it is taken away. Its see-through pixels show what is
  under them (an image bigger than its cell over the next cells' tiles; on its own cell, the floor
  is gone, so cover it). Every cell must be one of the base
  floor's own (the builder names those that aren't). With a `background`, the base's floor is
  hidden, so the floor holds images only. Cells the floor doesn't list keep the base's tiles, and
  shipped battlefields have no `floor`. The fight draws a floor with tiles laid on it as its tilemap
  (the game draws its own floors as one mesh, which can't hold tiles of other sheets).
- **Props from images**: an `objects` entry with `"image": "stone"` (a picture, still or animated) in place
  of a `prefab` is drawn from that picture, layered in depth by its position as the game's props are, fading
  when a unit stands behind it,
  at `pixelsPerUnit` (100, the game's own sprites', unless given) on its `pivot` (`[0.5, 0]`, its
  bottom middle, unless given); `flipX`, `parent` and the other fields work as for a prefab.
- **`boards`**: the walkable hexes, one board for every background or one per background:
  `{ "width": 16, "height": 20, "walkable": [[q, r], ...], "blocked": [[q, r], ...] }`. Hexes it
  doesn't list keep the board's default. Without it the base's boards stay. A board's **`tags`** name
  sets of its hexes for the encounter's C# scripts (`Board.Tagged("plate")`, `encounter-json.md`,
  C# scripts): `"tags": { "plate": [[1, 3]], "door": [[4, 2], [4, 3]] }`.
- **`positions`**: named positions, `{ "startCameraPos": [6.6, -1.83], "dock": [2.2, -1.83] }`, in the
  battlefield's units: the cinematic positions its encounter's steps and scripts name
  (`cinematicPosition(#dock)`). One the base has is moved, one it hasn't is added.
- **Positions** are in the battlefield's units, as the export writes them. Copy them from the export
  and adjust; `check-content` plays the fight, so a unit on a blocked hex shows up there.

- **`things`**: named pieces with a state that the encounter's C# scripts read and change
  (`encounter-json.md`, Things):
  `{ "name": "door", "hexes": [[4, 2], [4, 3]], "blocks": true, "state": "shut", "script": "PlateDoor",
  "values": { "openedBy": "plate" }, "actions": [{ "id": "pull", "name": "Pull the lever", "icon": "lever",
  "cost": 1, "range": 1 }], "looks": [{ "state": "shut", "prefab": "Forest_Deco_Generic_Rock_1x1_04",
  "position": [5.5, -1.8] }, { "state": "open", "image": "door_open", "position": [5.5, -1.8] }] }`.
  - `name` (required, unique) and `hexes` (required: the hexes it stands on).
  - `blocks`: units can't stand on or walk through its hexes while it blocks.
  - `state`: its starting state; `hidden`: it starts hidden.
  - `script`: a C# class deriving `ThingScript`, with its `values`.
  - `actions`: what units can use on it.
  - `looks`: what the view draws for each state (a look with no `state` shows in every state): a
    `prefab` of the game's scenery (or the base's) or an `image`, a picture (with
    `pixelsPerUnit` and `pivot`, as props from images), at a `position`, `flipX` if flipped.

## Scenery

Content API 3.32. A battlefield has scenery of its own, the same pieces a map has (`map-json.md`, Scenery):

```json
"scenery": [
	{ "id": "lantern", "picture": "lantern", "position": [5.5, -0.9] },
	{ "id": "mist", "picture": "mist", "layer": "front", "path": { "points": [[0, -0.6], [11, -1.2]], "speed": 0.5, "loop": "back" } },
	{ "id": "embers", "effect": "emberSparks", "position": [1.65, -3.5], "layer": "ground" },
	{ "id": "idol", "picture": "idol", "position": [3.3, -2.5], "states": { "awake": "idol_glow" }, "group": "odd" }
],
"groups": { "odd": { "chance": 0.5 } }
```

- Each piece has a map piece's settings (`picture`, `effect`, `sound`, `position`, `scale`, `flip`, `depth`,
  `path`, `every`, `chance`, `group`, `hidden`, `states`), in the battlefield's units.
- **`layer`**: where it is drawn:
  - `"ground"`: on the ground, over the floor and under the units;
  - `"units"` (the default): among the units and props, by height. It fades when a unit stands behind it;
  - `"front"`: over everything on the battlefield.
- `depth` moves a piece in front of (above 0) or behind (below 0) what stands at its height.
- **No `click`**: in a fight a click picks a hex, so a piece with one is left out and named in the content report.
- What shows (`chance`, `groups`) is decided by each piece's own random, from the battlefield, the piece's id and
  the fight's seed. It never draws from the fight's random, so fights and replays stay the same.
- The encounter's steps show, hide and switch pieces by their `id` (`encounter-json.md`).
- A piece with a problem is left out and named in the content report. The rest of the battlefield still loads.

## Parallax

Pieces along the top and bottom edges of the view, drifting as the camera moves (the game's forest fights have
leaves and bushes there):

```json
"parallax": {
	"topFront": [{ "picture": "canopy" }, { "picture": "canopy", "flip": true }],
	"bottomFront": [{ "picture": "reeds" }]
}
```

- Four edges: `topBack`, `topFront`, `bottomBack`, `bottomFront`. The front ones drift faster and are drawn
  nearer.
- Each edge holds up to two pieces: the first at the battlefield's left end, the second at its right end
  (`null` for none there). A piece stands in its corner: a top piece hangs from the top edge, a bottom piece
  stands on the bottom edge. Its `position` moves it from there.
- A piece on an edge has `picture`, `effect` or `sound`, `scale`, `flip`, `position`, `path`, `every` and
  `chance`.
- An edge the file doesn't name is empty. `"parallax": "none"` has none at all.
- Without `parallax`, a copy of a shipped battlefield keeps its base's, and a battlefield of its own has none.

## Pictures

Every picture a board.json names (`background`, a prop's and a thing look's `image`, its pieces and their states)
is found by name:
1. in the battlefield's own folder, as `<name>.png` or a folder `<name>/` of frames;
2. then among the mod's pictures in `art/` or `assets/images/` (`mod-assets.md`, "Animated pictures");
3. then among the game's images.

A folder of frames `0.png` to `N-1.png` (with an optional `flipbook.json`: `"fps"`, `"filter"`) plays in a loop.
Floor images stay still: a floor cell holds one picture, so an animated patch of ground is a piece with
`"layer": "ground"`.

## A battlefield of its own

With no `base`, the battlefield is made from the board.json alone, at any size:

```json
{
	"base": "",
	"positions": { "startCameraPos": [6.6, -1.83] },
	"floor": [ { "tile": "SandTile", "cells": [[0, -1], [1, -1], [0, -2], [1, -2]] } ],
	"boards": [ { "width": 10, "height": 8, "walkable": [[q, r], ...], "blocked": [[q, r], ...] } ],
	"variants": [ { "heroes": [...], "enemies": [...], "objects": [...] } ]
}
```

- **`boards`** (required, one board): its `width` and `height` in hexes give the battlefield's size.
  A hex is 1.1 units wide and a row 0.5 down, as on the game's battlefields, so a 10 by 8 board is
  11 by 4 units, and the fight's camera keeps to that area. A `background` picture that reaches past the board
  widens it: the camera keeps to the picture, and frames the fight as on the game's battlefields. Make the picture
  at least 11 by 6.2 units (the game's view) or the camera comes nearer to fit inside it.
- **The floor** is a grid of the game's cells over the board (0.55 by 0.5 units, two a hex across,
  cells `[0, -1]` to `[2 × width - 1, -height]`), drawn as nothing until `floor` lays the game's
  tiles or images on it, or a `background` image covers it.
- **Props** are any of the game's scenery or images of the folder; **`positions`** names its
  cinematic positions (it has none until you give them).
- It has one variant, `main`, until `variants` gives its own.
- `TestFixtures/ModsBoard/new-board/assets/templates/combat_fixtureOwnGround/board.json` is an
  example: sand with two cells of its own lava, a forest rock and an arena pillar.

## Made in the kit

A battlefield is a prefab in the mod's sources (`source/battlefields/<name>/<name>.prefab`): start
one from a shipped battlefield in the Templates window (LoKR Kit > Templates, Battlefields), or from
the kit's Empty or Example one (Assets > Create > LoKR > Battlefield, with a folder of the mod's
sources selected). Its
variants, their spawns and props are child objects: drag a spawn in the scene to move it, and the
battlefield is shown as the fight sets it up. Its own art is images dropped into its folder: its
background on its root, a prop's image on the prop. Saving it writes
`assets/templates/<name>/board.json` in the format above, as the exporter writes it, with its images
beside it; the inspector's "Check it" runs the game's builder on it. A mod's existing `board.json` folders become prefabs with the Mods window's "Make prefabs of
its ...".

Its floor is painted with Unity's Tile Palette. The inspector's "Paint the floor" copies the base's
floor to a `Floor` child (a Grid and Tilemap laid out as the base's, drawn just in front of it) and
opens the Tile Palette on the kit's palette of the game's floor tiles, a row per terrain set, with
the floor as what it paints. Its own images become tiles the Unity way: create a palette in the mod's
sources (Tile Palette, Create New Palette), drag PNGs in, and Unity makes a tile of each (draw a
cell's worth: 110 by 100 pixels imported at 200 pixels per unit, or 55 by 50 at the kit's 100).
Saving exports the cells that differ from the base's as `floor`, with the images beside board.json.
A cell erased shows the base's tile again. A tile that is neither the game's nor an image's (a tile
of a sliced sheet, a rule tile) is named in the checks, and so is a floor copied from another base:
"Copy the base's floor again" keeps what was painted. Assets > Create > LoKR > Battlefield > Example painted
floor is a sample: the swamp with a sand path and two rune stones of an image of
its own.

## Checking

```bash
tools/check-content.sh --mods default --encounters combat_myFight --quests MyQuest
```

`--encounters` builds the battlefield and fights it headless with every side under AI.
`--added` finds every battlefield a mod adds. `--mods` alone reports broken ones (no base and no
board, a prop that is neither the base's nor the game's scenery, a bad board, a floor tile the game hasn't, a floor cell off the base's floor)
and names each piece of scenery left out (an unknown setting, a `click`, a `layer` that isn't one, a picture that
isn't there, a `group` not in `groups`, a parallax edge that isn't one).

## Limits

- A based battlefield keeps its base's size and camera; a battlefield of its own sets its size by its
  board. A battlefield prefab in a `templates` bundle (`mod-bundles.md`) can also be a `base`.
- Floor images are whole images, one per tile: a sheet sliced in Unity's Sprite Editor isn't taken
  yet. A tile's rotation and flip in the Tile Palette aren't kept.
