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
  art/isle_flag/0.png ...        an animated picture: a folder of frames (mod-assets.md, "Animated pictures")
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
	"zoom": [2.5, 5],
	"music": "my_isles_theme",
	"parts": { "marker": "isles_marker", "padlock": "isles_padlock", "sparks": false },
	"polaroids": [
		{ "id": "isle", "position": [-2.46, 0], "look": "mountain" },
		{ "id": "isle2", "position": [2.62, -0.86], "scale": 1.5, "art": "isle_flag", "unlockedBy": "isle" }
	]
}
```

- **`id`**: the atlas's id. Its file is `atlases/<id>.json`. Its name, shown between the arrows, is
  the text key `ATLAS_NAME_<id>` in the mod's `strings/`.
- **`replaces`** (content API 3.33): `"main"` puts this atlas in the game's atlas's place ("Replacing the
  game's atlas", below).
- **`order`**: its place among the atlases. The game's atlas (or the one replacing it) always comes first;
  the others follow by order, then by id.
- **`background`**: its art:
  - an image by name (a PNG or JPEG in the mod's `art/` or `assets/images/`);
  - `"game:table"`: a copy of the game's table, with its animated scenery (`:` is in no file name, so it never
    clashes with an image);
  - none: a plain surface of one colour (`AtlasConfig.PlainColor`), the size of the game's table.

  The game's own atlas is always its table (art in its patch is a warning and isn't used).
- **`pixelsPerUnit`**: how big the art is. 0 or none: as wide as the game's table (13.1 units). The
  game's table is drawn at about 310 pixels per unit.
- **Units:** positions, bounds and zoom are in the atlas scene's units, with `[0, 0]` at the middle
  of the atlas's art. The game's table is 13.1 by 5.65 units.
- **`bounds`**: `[minX, minY, maxX, maxY]`, the box the atlas's camera keeps inside. Without it,
  the art's own box.
- **`zoom`**: `[nearest, farthest]`, how near and how far the camera zooms, each the height of the
  camera's view in the atlas's units. The farthest is at most what the box shows (the camera never
  leaves the box), the nearest at most the farthest. Without it, as the game does: the farthest the
  box allows, the nearest that over 1.8. The atlas opens at the farthest; the mouse wheel zooms
  between them toward the pointer (every atlas, the game's own too), and two fingers pinch.
- **`music`**: the track the atlas plays, a mod's track (`assets/music/<name>.ogg`) or one of the
  game's songs (`mod-assets.md`, Music). Without it, the atlas's own song.
- **`parts`**: the atlas's own versions of the parts every polaroid has, each optional (below).
- **`polaroids`**: each polaroid, by the adventure it starts.

## A polaroid

- **`id`**: the adventure it starts (`adventures/<id>.json`). An atlas has one polaroid per
  adventure. The same adventure may be on two atlases; its progress is the adventure's, so both
  show it the same.
- **`position`**: `[x, y]`, where it stands on the atlas.
- **`look`**: none, or which of the game's polaroids' scenes it shows: `tutorial`, `forest`,
  `mountain`, `wasteland` or `silveroak` (the forest's is the orc camp). **Without a look it is
  empty**: its own pictures, else a plain stand-in (an outlined card, so it can be seen and
  clicked). Content API 3.30: before it, a polaroid without a look was drawn like the forest's; a
  file that relied on that names `"look": "forest"`.
- **The shared parts are on every polaroid**, empty or not: the marker over it (the gold arrow,
  and its hovered version), the padlock while it is locked (and its shake and drop as it
  unlocks), the Continue sign on the adventure of the run in progress, the glow and the unlock's
  sparks.
- **`scale`**: its size, 1 the game's, from 0.25 to 4 (outside is an error, drawn at the nearest
  end). Everything of it scales about its `position` (the middle of the polaroid, above its
  scene): its scene or pictures, marker, padlock, sign, glow, sparks and the area a click picks it
  by.
- **`art`**: a picture of its own, still or animated, drawn in place of its look's scene (or on an
  empty polaroid). It is fitted inside the picture box (`AtlasConfig.PictureBox`, 1.83 by 1.05
  units at scale 1, where the game's forest scene is drawn), its shape kept, whatever its pixel
  size: a 64-pixel drawing and a 2048-pixel one show the same size. Its bottom middle stands where
  the scene's box does (`AtlasConfig.PictureRect`).
  - **`lockedArt`**: the picture while it is locked. Without it, `art` in grey.
  - **`beatenArt`**: the picture once its adventure has been won. Without it, `art`.
- **`unlockedBy`**: an adventure that must be won before this one unlocks. Its adventure's own
  `unlockAchievement`, if it has one, must be done too.

## Pictures

A picture an atlas names (a polaroid's `art`, `lockedArt`, `beatenArt`, a part) is a still image
by name, or an animated picture: a folder of that name in the mod's `art/` or `assets/images/`
holding its frames `0.png` to `<N-1>.png`, with an optional `flipbook.json` (`fps`, 12 by default,
and `filter`), played in a loop (`mod-assets.md`, "Animated pictures"). A polaroid plays the
picture of the state it is in (locked, unlocking, unlocked), as the game's scenes do.

## The atlas's parts

```json
"parts": { "marker": "my_marker", "markerHover": "my_marker_lit", "padlock": "my_padlock", "continue": "my_sign", "sparks": false }
```

Each picture (still or animated) goes in the game's own holder for that part on every polaroid of
the atlas, so the game's motion plays on it: the marker's bob, the padlock's shake and drop. It
fills the holder's box with its shape kept, and the game's own pictures leave room round the
marker and sign in theirs (204 by 294 pixels), so leave some room in yours.

- **`marker`**: the marker over an unlocked polaroid (the game's gold arrow).
- **`markerHover`**: the marker while the pointer is over the polaroid or it is picked. Without
  it, the game's hovered marker, or `marker` when that is given.
- **`padlock`**: the padlock of a locked polaroid, and the one that drops as it unlocks. A locked
  polaroid that doesn't show a look's scene (an empty one, or one drawn with its own pictures)
  shows the padlock in the middle of its picture, where and as big as the game's padlock drops
  from (`AtlasPictures.PadlockBox`), until that padlock opens and drops in its place as it
  unlocks. Unlike the other parts it fills that box with its shape kept, still and dropping, so
  draw it without room round it. Without `padlock` it is the game's padlock; **`false`** means
  none: a locked polaroid is only its picture in grey, and no padlock drops as it unlocks. A
  look's scene has its padlock painted in, so a polaroid showing one keeps that.
- **`continue`**: the sign on the polaroid of the run in progress.
- **`sparks`**: `false` turns the unlock's sparks off (`true`, the default, plays them).

The game's atlas may have them too, in `atlases/main.patch.json`: they are on all its polaroids.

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
- **Live changes:** an atlas changed from Mod Studio (or with F5) is drawn again on the atlas where it is, on
  the page shown with the camera kept, once its unlock reveal or a window is closed. With a run left at the atlas
  to go on later, it waits until that run ends.

## Replacing the game's atlas

An atlas of a mod's own with `"replaces": "main"` takes Linirea's place, so every adventure can live on your map:

```json
{
	"id": "world",
	"replaces": "main",
	"background": "my_world",
	"polaroids": [
		{ "id": "tutorial", "position": [-3.9, 0.9], "look": "tutorial" },
		{ "id": "forest", "position": [-1.5, -0.7], "look": "forest" }
	]
}
```

- The game's atlas is not shown. This one is first and the one the game opens on. Its art, camera, zoom,
  music and parts are its own, like any atlas of a mod's (`atlases/main.patch.json` changes don't reach it).
- Polaroids of the game's adventures are its own: give one to every game adventure players should still start
  (`tutorial`, `forest`, `mountain`, `wasteland`, `silveroak`). An adventure keeps its progress, unlocks and
  achievements, since they belong to the adventure, not the atlas. One left out can't be started, and what
  unlocks by winning it stays locked; the checks warn about each. (A new save plays the tutorial by itself;
  its polaroid is for playing it again.)
- On your own art a `look` shows only the game scene's moving figures, since the game paints the scenery
  itself into its table: give a polaroid `art` of your own where that looks bare.
- Polaroids that mods add to the game's atlas (a patch) move onto the replacement, where they were placed, so
  their adventures stay reachable.
- Two mods replacing it: the one that loads later wins, the other's atlas is shown as another atlas, and the
  Mods menu tells the player (reorder them to choose).
- An atlas with no polaroids replaces nothing.

To start from Linirea itself, Mod Studio's atlas screen copies it ("Copy from the game"), with
`"background": "game:table"` (the game's table) and its polaroids; change what you like.

## Adding to the game's atlas

`atlases/main.patch.json` merges into the game's `main.json` (`README.md`, patches): polaroids
merge by `id`, so a new id adds a polaroid and an existing one changes it (moved, resized, drawn
like another look or with its own art). `"$remove": { "polaroids": ["forest"] }` takes one away.
A patch may give the game's atlas a `zoom` and `parts` too.

```json
{
	"polaroids": [
		{ "id": "isle", "position": [5.2, -1.6], "look": "mountain" }
	]
}
```

The game's file (`Resources/balance/atlases/main.json`) holds its five polaroids where the scene
has them, each naming its own look, and the camera's box. The game builds the atlas from the
scene's own table and polaroids, used in place where the data leaves them as they are. A polaroid
moved, added, resized or drawn with its own art is a copy of its look (an empty one a copy of the
forest's with its scene hidden). So without mods the atlas is exactly the shipped one.

## Text and images

- **The atlas's name:** `ATLAS_NAME_<id>` (the game's atlas is `ATLAS_NAME_main`, "Linirea").
- **A polaroid's brief** (the window that starts the adventure): its adventure's
  `ADVENTURE_BRIEF_<id>_TITLE` and `_DESCRIPTION`. A mod's own table can give a game adventure's
  brief new text (the Lab's "brief override").
- **The brief's picture and the save slot's** (the slot's is also the unlock card's):
  `Asst_MapPreview_<adventure>` and `Asst_SlotAdventure_<adventure>` (`mod-assets.md`). An
  adventure without its own shows its polaroid's `art` (an animated one's first frame), else the
  game's picture of its polaroid's look when it names one, else a plain stand-in: no game picture
  falls in for an empty polaroid or an adventure on no atlas. The content report says which
  (`../content-checks.md`, "Adventures at load").

## Checking

`tools/check-content.sh --mods <dir>` checks every atlas a mod adds or patches
(`ContentCheck.CheckAtlas`, `../content-checks.md`). It reports, in plain words:
- an adventure that doesn't exist;
- a picture (a polaroid's, a part's) or track that isn't there, and an animated picture whose
  frames don't read (one missing, two sizes, an unknown setting);
- art of the game's other than `game:table`;
- a `zoom` whose numbers aren't above 0, or whose nearest is farther than its farthest;
- a polaroid's `scale` outside 0.25 to 4;
- polaroids whose `unlockedBy` lead back to themselves, which could never unlock;
- an `unlockedBy` that is no adventure;
- what the file couldn't hold.

It warns of an atlas without polaroids (not shown), art on the game's atlas (always its table), a
farthest zoom more than the box shows on a 16:9 screen (the camera stops at the box), an empty
polaroid with no picture (drawn as the plain stand-in), a polaroid outside the camera's box, and
two polaroids on each other. As the game loads, an adventure a mod adds that is on no atlas (so
players can't start it) is a warning too (`../content-checks.md`, "Adventures at load").

## For tools

The rules a tool needs to draw an atlas as the game does are the game's own static methods, on
plain inputs (`AtlasConfig`, in the game's main assembly): `ZoomRange(Rect box, float aspect,
float[] zoom)` (the nearest and farthest view heights), `FitPicture(Vector2 pixels)` and
`PictureRect(Vector2 pixels, float scale[, Vector2 sceneFeet])` (a picture's size and place from
the polaroid's position), `ClampScale`, `Picture(string modRoot, string name)` (a picture by name
as files: a still image, or an animated picture's frames, rate and filter; `ModPictureFrames` in
the rules assembly, whose `Problem` says what is wrong with one), and the values `PlainColor`,
`PlainSize`, `PictureBox`, `SceneFeet`, `PictureOffset`, `MinScale`, `MaxScale`, `GameTable` and
`NearestByDefault`. Writing goes through `AtlasConfig.Write`, reading through `AtlasConfig.Parse`.
The padlock a locked polaroid shows is `AtlasPictures.LockedPadlock(polaroid)` on a copy of a look's
polaroid (a box at `AtlasPictures.PadlockBox`, in the polaroid's own units, holding the game's padlock),
whether it has one `AtlasConfig.Parts.NoPadlock`.

## Made in Mod Studio

Mod Studio's **Adventures** page (on a mod's page) makes atlases and changes the game's: the atlas screen draws the
atlas on the game's table (or its own art) with the game's polaroid looks, read from the game's bundles; polaroids are
dragged into place, given pictures of their own, unlocked by other adventures (drawn as arrows), named and briefed in
each language, and the camera's box is dragged by its corners. Saving writes `atlases/<id>.json` with the game's own
writer (`AtlasConfig.Write`), or for the game's atlas `atlases/main.patch.json` holding only what differs, the pictures
as PNGs in `art/atlases/<id>/`, a music file in `music/` and the texts in `strings/`. Its checks are the game's
(`AtlasConfig.Parse`'s problems and `AtlasConfig.Cycles`). The game's songs it offers are `ModMusic.GameSongs()`.
Since content API 3.30 the board also sizes each polaroid by a corner (`scale`), draws the zoom frames (`zoom`, for a
16:9, 16:10 or 21:9 screen, by `AtlasConfig.ZoomRange`), snaps the box's corners to the art and the frames to the box
(Ctrl places freely), starts a new atlas on the plain surface, leaves polaroids empty until a look is picked, reads a
polaroid's pictures still or animated from art files (written as the animated pictures above, fitted by
`AtlasConfig.PictureRect`) and gives the atlas its own parts; the adventure screen gives an adventure its brief and
save-slot pictures.
Tutorial: Mod Studio's [59, An atlas of your own](../../../mod-studio/docs/tutorials/59-an-atlas-of-your-own.md).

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
