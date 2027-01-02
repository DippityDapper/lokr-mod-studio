# Adventure maps in JSON

A mod adds an adventure map as a folder with a `map.json` and, optionally, its art:

```
Mods/my-mod/assets/scenario/MyMap/
  map.json      nodes and roads, scenery, how the map looks
  art.png       the map's art (optional)
  mill/         a picture of its own: frames 0.png, 1.png, ... (optional)
```

The game builds the map when it loads, from a shipped base map's pieces (node objects, road
logic, music, layering), and loads it by name like any shipped map. So an adventure uses it by
naming it: `"mapPrefab": "MyMap"` in its quest assigner (`balance/questsassigners/
questAssigner-<adventure>.json`). Both the map scene and headless runs use it.

## Replacing a shipped map

Name your map's folder after a shipped map (`assets/scenario/MapContentZogMapWIP/map.json`) and every
adventure that uses that map gets yours; nothing else changes. Keep the node ids the adventure's quest
assigner places quests on (exporting the shipped map gives you them), or change the assigner too
(`assigners/questAssigner-<adventure>.json`). The content report and check-content say what no longer fits.
Wins and unlocks are kept, as they belong to the adventure. A run already on the map whose party stands on a
node yours doesn't have is set aside in the save, and comes back when the mod is removed. Two mods replacing
one map: the later one's is used, and the Mods menu says so.

## Start from a shipped map

```bash
tools/map-export.sh MapContentZogMapWIP Mods/my-mod/assets/scenario/MyMap/map.json
```

This writes a shipped map's nodes and roads exactly. Every shipped map rebuilt from its export has
the same graph (`ModMapsTests`). Shipped maps: `MapContentZogMapWIP` (forest),
`MapContentMountains`, `MapContentWasteland`, `MapSilveroak`, `MapTutorial`, `MapTrollTavern`.

## map.json

```json
{
	"base": "MapContentZogMapWIP",
	"background": "art",
	"nodes": [
		{ "id": "start", "position": [-16.8, -0.5] },
		{ "id": "camp", "position": [-14, 0.4] },
		{ "id": "boss", "position": [-10, 1] }
	],
	"connections": [
		{ "from": "start", "to": "camp", "points": [[-16.8, -0.5], [-15.5, 0.2], [-14, 0.4]] },
		{ "from": "camp", "to": "boss", "intermediates": [0.3, 0.7] }
	]
}
```

- **`base`**: the shipped map whose pieces it uses (default `MapContentZogMapWIP`). Without
  `background` the base's art and decorations stay, and without `music` its music; only the nodes
  and roads are new.
- **`nodes`**: each map node, with its `id` and `position` (`[x, y]` in map units, `[x, y, z]`
  when depth matters). The quest assigner places quests by these ids, so its `nodes` and road
  lists must use them. Name the first node `start` and the last `boss`, or set the adventure's
  `startNode`/`bossNode` (`../content-checks.md`).
- **`connections`**: the roads.
  - `from`/`to` are node ids.
  - `points` is the road's curve through `[x, y]` points, from the `from` node to the `to` node.
    Without it, the road is straight between them.
  - `intermediates` places the in-between stops the party walks through, as fractions of the
    road (default one stop at 0.5); `[]` means none.
  - `curvature` (default 0.5), `samples` (default 5) and `closed` tune the curve. The export
    writes them only when a shipped road uses other values.
- **Which way the party walks:** the adventure's `mapOrientation` decides. `Horizontal` means the
  party moves toward larger x, `Vertical` toward larger y. With any other value, roads are one-way
  from `from` to `to`. A node with no road forward stops the run: `check-content --adventures`
  reports that as a stall.
- **`background`**: the name of an image in the folder. It replaces the base's art, at the base
  art's width and position unless `pixelsPerUnit` is set. The camera's bounds fit the new art.
  The base map's decorations (animated birds, smoke, easter eggs) go, unless
  `"keepDecorations": true`. The base's music stays unless `music` names another.
  - The camera can show a little past the art's edges, which forest hides with clouds. Extend your
    art a little past the outer nodes.
- **`music`**: the song the map plays in place of the base's, as an atlas's `music`: a track of
  the mod's (`assets/music/<name>.ogg` or `.wav`) or one of the game's songs (`krl_music_...`).
  A name with no track is a warning in the content report at load, and the base's music plays.
- **`bounds`**: `[minX, minY, maxX, maxY]` in map units, the box the map's camera keeps inside
  (its pan limits; its widest zoom fits it). Without it the camera keeps the base's box, or the
  box of the map's own art. Each min must be below its max.
- **`zoom`** (content API 3.31): `[nearest, farthest]`, how near and far the camera zooms, as the
  height of its view in map units at its closest and at its farthest, like an atlas's
  (`atlas-json.md`). The farthest is capped so the view stays inside the box. Without it the map
  zooms as the game's maps do: out to its box, in to half that. The mouse wheel zooms every map
  toward the pointer; two fingers still pinch.
- **`plain`** (3.31): `true` draws a plain surface of our own (the atlas's parchment colour) over
  the map's box (its `bounds`, else the base art's area) in place of the base's art, with none of
  the base's scenery. It takes no `background` or `keepDecorations`.
- **`roads`** (3.31): roads the game draws along each connection's curve. Without it nothing is
  drawn, as the shipped maps paint their roads into their art. See "Roads".
- **`scenery`** and **`groups`** (3.31): the map's own scenery. See "Scenery".

## Scenery

A map's `scenery` is a list of pieces, drawn among the nodes and sorted by height:

```json
"scenery": [
	{ "id": "mill", "picture": "mill", "position": [-12, 1.5], "scale": 1.2,
	  "click": { "sound": "creak", "punch": true, "play": "mill_fast", "counter": "mill", "times": 5,
	             "then": { "achievement": "myMod_miller", "event": "millDone" } } },
	{ "id": "crow", "picture": "crow_fly", "every": [8, 15],
	  "path": { "points": [[-15, 3], [-10, 4], [-5, 3]], "speed": 2, "loop": "back", "face": true } },
	{ "id": "smoke", "effect": "chimneySmoke", "position": [-11, 2] },
	{ "id": "brook", "sound": { "name": "water", "every": [4, 9] }, "position": [-9, 0] },
	{ "id": "ghost", "picture": "ghost", "position": [-6, 1], "group": "eggs", "hidden": true,
	  "states": { "angry": "ghost_red" } }
],
"groups": { "eggs": { "chance": 0.4 } }
```

- **What it shows:** a `picture` (a still image or an animated picture, below), or an `effect`
  (the mod's `fx.json` effect, else one of the game's), or only a `sound`. A piece with a
  picture or an effect may have a sound too.
- **`id`**: its name. Quests show, hide and switch a piece by it. Two pieces can't share one.
- **`position`**: `[x, y]` in map units, where its feet stand (the bottom middle of its picture).
- **`scale`** (1), **`flip`** (`true`: drawn left to right), **`depth`**: a whole number. 0 (the
  default) sorts it by height among the map's scenery, nodes and party; above 0 draws it over all of
  those at 0, below 0 under them all. Something the party walks on (a bridge, a road, rubble) takes a
  depth below 0: left at 0 it hides a party standing higher up than its bottom edge.
- **`path`**: it moves along a curve, the same curve the game draws roads with.
  - `points` are `[x, y]` from its `position` (map units when it has none). It needs two or more.
  - `speed` is map units a second (1).
  - `loop` says what happens at the end: `"restart"` (the default) starts again at the first
    point, `"back"` turns back, `"none"` stops there.
  - `curvature` (0.5) shapes the curve. `face: true` turns the picture the way it moves.
- **`every`**: seconds between plays, a number or `[least, most]` (a wait picked between them
  each time). Without it the piece plays on and on. With it:
  - an animated picture plays its frames once, then shows its first frame until the next play;
  - a piece on a path runs it once and is hidden between runs (with `"back"` it comes back the
    next time);
  - an effect plays once.
- **`sound`**: a sound's name (the mod's `assets/sounds/`, or one of the game's). It plays when
  the piece shows and at each play. Or `{"name": ..., "every": [least, most]}` plays it on its own
  timer.
- **`chance`**: 0 to 1, whether it shows each time the map loads (1, the default: always).
- **`group`**: a group in the map's `groups`. At most one piece of a group shows each time the map
  loads, picked evenly among them, by the group's `chance` (1: one always shows). A piece in a
  group takes no `chance` of its own.
- **`hidden`**: `true` starts it hidden until a quest shows it.
- **`states`**: `{"name": "picture"}`, looks a quest switches it to. `default` is its own
  picture.
- **`click`** (a piece with a picture or an effect): what a click on it does, in this order:
  - `sound`: plays a sound;
  - `punch`: `true` makes it bounce;
  - `state`: switches it to one of its states;
  - `play`: plays a picture (or one of its states) once, then goes back;
  - `counter`: a name. Each click adds 1 to the guild's count of that name, saved with the run,
    which quests read as a `guildInt` (`quest-json.md`). With `times` (1) and `then`, once the
    count reaches `times`, `then` happens: any of `sound`, `punch`, `state`, `play`,
    `achievement`, `event`;
  - `achievement`: adds 1 to an achievement's progress, by its id;
  - `event`: raises a `SceneryClickedEvent` with that name for mod C#
    (`GameEvents.On<SceneryClickedEvent>`). Every click raises one; `name` is the click's
    `event`, or null.
  A click that counts or raises an event is saved in the run's choices, so a replay repeats it.

What is shown each load is the view's own random, never the run's, so headless runs and replays
stay the same. A piece with a problem (an unknown setting, a picture that isn't there) is left out
and named in the content report. The rest of the map still loads.

### Pictures

A piece's picture (and its states', and a click's `play`) is found by name:
1. in the map's own folder, as `<name>.png` or a folder `<name>/` of frames;
2. then among the mod's pictures in `art/` or `assets/images/` (`mod-assets.md`, "Animated
   pictures");
3. then among the game's images.

An animated picture is a folder of frames `0.png` to `N-1.png`, all one size, with an optional
`flipbook.json` (`"fps"`, 12 by default, and `"filter"`). It plays in a loop. Pictures are drawn
at 100 pixels a map unit at scale 1 (the forest map is about 40 units wide).

### Spawnable pieces

A folder `assets/scenario/<Name>/` with a `piece.json` is a piece a quest or a fight can spawn by
its name. It has the same settings as a map's piece, without `id` (its folder's name),
`position` (where it is spawned) and `group`. Its pictures are found in its own folder first.

## Roads

```json
"roads": "plain"
"roads": { "picture": "dirt", "width": 0.45, "tile": 1 }
```

- `"plain"` draws our own ink line (0.1 map units wide). An object without a `picture` draws the
  ink at its `width`.
- A `picture` (still or animated) is tiled along each road at `width` (0.45) map units across.
  One copy covers `tile` map units along the road. By default that is its own shape at that
  width.
- `"road": false` on a connection draws no road there. The party still walks it.
- Roads are drawn over the map's art and under its scenery and nodes.

## Made in the mod kit

A map can be made as a prefab in the mod kit: its nodes and roads are
objects, placed and dragged in the Scene view over the base map's art and scenery, its roads drawn
as the game curves them with their in-between stops named as the game names them (`from-to`,
`from-to-1`, ...; an adventure's assigner places quests on those names too). Saving it writes this
folder. The kit's Templates window (LoKR Kit > Templates, Maps) has every map of the game's to
start from, Assets > Create > LoKR > Map the kit's Empty one (start and boss, no roads) and Example
one (start, a camp, the boss), and a mod's map folders become prefabs with the Mods window's "Make prefabs" action.
Its camera bounds are a rectangle in the Scene view: switch on "Own camera bounds" in the map's
inspector, or press "Fit the camera bounds to its nodes", then drag the rectangle's corners.

## Checking

```bash
tools/check-content.sh --mods default --adventures myAdventure
```

This checks that the assigner's map loads (and, for a mod map, that its `map.json` builds), that
the adventure's start and boss nodes are on it, warns about assigner nodes the map lacks, nodes
with no road forward and a boss out of reach, and plays a short headless run on the map. The game
says the same as it loads, as warnings in the content report (`../content-checks.md`, "Adventures
at load"). `--mods` alone builds every mod map and reports a broken one (an unknown setting, a
road to a missing node, a missing image; a `music` with no track is a warning) without starting
the game. It also names each piece of scenery left out (an unknown setting, a picture that isn't
there, a `group` not in `groups`) and each broken `piece.json`.

## Limits

- Nodes look like the base map's; their markers come from the quests on them.
- Hand-placed in-between nodes aren't supported (no shipped map uses them); in-between stops are
  generated along the roads.
- The art is one image (or a plain surface). Its scenery is the map's own `scenery`, or the
  base's kept with `keepDecorations`. A map prefab in a `scenario` bundle (`mod-bundles.md`) can
  also be a map.json `base`.
