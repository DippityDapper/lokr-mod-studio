# Adventure maps in JSON

A mod adds an adventure map as a folder with a `map.json` and, optionally, its art:

```
Mods/my-mod/assets/scenario/MyMap/
  map.json      nodes and roads
  art.png       the map's art (optional)
```

The game builds the map when it loads, from a shipped base map's pieces (node objects, road
logic, music, layering), and loads it by name like any shipped map. So an adventure uses it by
naming it: `"mapPrefab": "MyMap"` in its quest assigner (`balance/questsassigners/
questAssigner-<adventure>.json`). Both the map scene and headless runs use it.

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
  `background` the base's art, decorations and music stay; only the nodes and roads are new.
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
  `"keepDecorations": true`. The base's music stays.
  - The camera can show a little past the art's edges, which forest hides with clouds. Extend your
    art a little past the outer nodes.
- **`bounds`**: `[minX, minY, maxX, maxY]` in map units, the box the map's camera keeps inside
  (its pan limits; its widest zoom fits it). Without it the camera keeps the base's box, or the
  box of the map's own art. Each min must be below its max.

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

This checks that the assigner's map loads (and, for a mod map, that its `map.json` builds), warns
about assigner nodes the map lacks, and plays a short headless run on the map. `--mods` alone
builds every mod map and reports a broken one (an unknown setting, a road to a missing node, a
missing image) without starting the game.

## Limits

- Nodes look like the base map's; their markers come from the quests on them.
- Hand-placed in-between nodes aren't supported (no shipped map uses them); in-between stops are
  generated along the roads.
- The art is one image. Animated scenery is a map prefab in a `scenario` bundle (`mod-bundles.md`),
  which can also be a map.json `base`.
