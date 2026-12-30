# Atlases in JSON

The atlas is the screen a player picks an adventure on: a table with a polaroid for each adventure.
It is built from data. The game's own atlas is `main`, and a mod can add
polaroids to it or add an atlas of its own:

```
Mods/my-mod/
  atlases/main.patch.json        polaroids added to the game's atlas
  atlases/isles.json             an atlas of the mod's own
  art/isles_table.png            its art (any image the game loads by name)
  art/isle_polaroid.png          a polaroid's own picture
  strings/en.json                ATLAS_NAME_isles, the adventures' briefs
```

With more than one atlas, arrows at the top of the atlas switch between them, showing each atlas's
name. Without mods nothing changes: the game's atlas is its scene exactly (`AtlasPlayTests`).

## An atlas

```json
{
	"id": "isles",
	"order": 1,
	"background": "isles_table",
	"pixelsPerUnit": 0,
	"bounds": [-6, -2.6, 6, 2.6],
	"music": "my_isles_theme",
	"polaroids": [
		{ "id": "isle", "position": [-2.46, 0], "look": "mountain" },
		{ "id": "isle2", "position": [2.62, -0.86], "art": "isle_polaroid", "unlockedBy": "isle" }
	]
}
```

- **`id`**: the atlas's id. Its file is `atlases/<id>.json`. Its name, shown between the arrows, is
  the text key `ATLAS_NAME_<id>` in the mod's `strings/`.
- **`order`**: its place among the atlases. The game's atlas always comes first; the others follow
  by order, then by id.
- **`background`**: its art, an image by name (a PNG or JPEG in the mod's `art/` or
  `assets/images/`). Without it, the atlas is drawn on a copy of the game's table, with its
  animated scenery.
- **`pixelsPerUnit`**: how big the art is. 0 or none: as wide as the game's table (13.1 units).
- **Units:** positions and bounds are in the atlas scene's units, with `[0, 0]` at the middle of
  the atlas's art. The game's table is 13.1 by 5.65 units.
- **`bounds`**: `[minX, minY, maxX, maxY]`, the box the atlas's camera keeps inside. Without it,
  the art's own box.
- **`music`**: the track the atlas plays, a mod's track (`assets/music/<name>.ogg`) or one of the
  game's songs (`mod-assets.md`, Music). Without it, the atlas's own song.
- **`polaroids`**: each polaroid, by the adventure it starts.

## A polaroid

- **`id`**: the adventure it starts (`adventures/<id>.json`). An atlas has one polaroid per
  adventure. The same adventure may be on two atlases; its progress is the adventure's, so both
  show it the same.
- **`position`**: `[x, y]`, where it stands on the atlas.
- **`look`**: which of the game's polaroids it is drawn like: `tutorial`, `forest` (the default),
  `mountain`, `wasteland` or `silveroak`. The look gives its figure, its signs (the gold arrow,
  the run-in-progress sign), its padlock and its sparks.
- **`art`**: a picture of its own, drawn in place of the look's figure. It stands where the
  figures stand: its bottom middle on the polaroid's spot, at its own pixels per unit (100 unless
  its settings file says otherwise). The look's signs, padlock and sparks stay.
  - **`lockedArt`**: the picture while it is locked. Without it, `art` in grey.
  - **`beatenArt`**: the picture once its adventure has been won. Without it, `art`.
- **`unlockedBy`**: an adventure that must be won before this one unlocks. Its adventure's own
  `unlockAchievement`, if it has one, must be done too.

## Unlocks and progress

- A polaroid is locked until its adventure is unlocked: its `unlockAchievement` (the game's
  adventures unlock each other this way) and every `unlockedBy` naming it.
- Once it unlocks, the atlas shows the adventure's unlock card and the polaroid's unlock (its
  padlock opening, the camera panning to it) the next time the atlas opens. An unlock seen while
  another atlas was shown plays when the polaroid's atlas is next shown. The arrows wait while a
  polaroid unlocks.
- **Won** means a run of the adventure was won (the victory screen). Every win is kept in the save,
  per adventure. The game's adventures also count as won when their victory achievements are done
  (saves from before wins were kept).
- **Progress is the save's.** Another save has its own. A save keeps a removed mod's adventures'
  wins and seen unlocks aside and has them again when the mod is back.
- After a run, the atlas opens on the atlas of the run's polaroid, else on the one last shown since
  the save was loaded. Loading a save opens the game's atlas.

## Adding to the game's atlas

`atlases/main.patch.json` merges into the game's `main.json` (`README.md`, patches): polaroids
merge by `id`, so a new id adds a polaroid and an existing one changes it (moved, drawn like
another look or with its own art). `"$remove": { "polaroids": ["forest"] }` takes one away.

```json
{
	"polaroids": [
		{ "id": "isle", "position": [5.2, -1.6], "look": "mountain" }
	]
}
```

The game's file (`Resources/balance/atlases/main.json`) holds its five polaroids where the scene
has them, each looking like itself, and the camera's box. The game builds the atlas from the
scene's own table and polaroids, used in place where the data leaves them as they are. A polaroid
moved, added or drawn with its own art is a copy of its look. So without mods the atlas is exactly
the shipped one.

## Text and images

- **The atlas's name:** `ATLAS_NAME_<id>` (the game's atlas is `ATLAS_NAME_main`, "Linirea").
- **A polaroid's brief** (the window that starts the adventure): its adventure's
  `ADVENTURE_BRIEF_<id>_TITLE` and `_DESCRIPTION`. A mod's own table can give a game adventure's
  brief new text (the Lab's "brief override").
- **The brief's picture and the save slot's:** `Asst_MapPreview_<adventure>` and
  `Asst_SlotAdventure_<adventure>` (`mod-assets.md`).

## Checking

`tools/check-content.sh --mods <dir>` checks every atlas a mod adds or patches
(`ContentCheck.CheckAtlas`, `../content-checks.md`). It reports, in plain words:
- an adventure that doesn't exist;
- an image or track that isn't there;
- polaroids whose `unlockedBy` lead back to themselves, which could never unlock;
- an `unlockedBy` that is no adventure;
- what the file couldn't hold.

It warns of an atlas without polaroids (not shown), a polaroid outside the camera's box, and two
polaroids on each other.

## Made in the kit

The kit makes atlases as prefabs: the atlas prefab's art is a sprite, its
polaroids are child objects placed in the scene, shown locked, unlocked or beaten, with their
unlocks drawn as arrows and the camera's box as a rectangle. Saving it writes this file and its
images: an image the mod has already (the same name and pixels) stays where it is, others go to
`art/atlases/<prefab>/`.

An atlas written as files becomes a prefab with the Mods window's **Make prefabs** (AB17c):
`atlases/<id>.json` an atlas of its own, `atlases/main.patch.json` an addition to the game's atlas.
Each keeps its file as it is, written again in the kit's style only when it says the same. For the
kit to take it, a file sits in `atlases/` at the mod's root, is named by its id, and names images
the mod has.

The kit's importer (LoKR Kit > Import...) writes these files from the prototype Lab's atlas
projects (AB23m).
