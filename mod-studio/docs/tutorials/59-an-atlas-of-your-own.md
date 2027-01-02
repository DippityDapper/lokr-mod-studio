# 59. An atlas of your own

## What you'll make

An **atlas** is the table players pick an adventure on: a polaroid for each adventure. You'll make one of your own,
**The Isles**: polaroids of the game's forest and mountain dragged into place, the forest showing the game's own forest
scene, the mountain drawn with a picture of Proto Blade, made bigger and kept locked until the forest is won, its brief,
its music and how far players zoom. Players switch to your atlas with the arrows at the top of the game's.

The game's own adventures are enough to try it: your atlas's polaroids start the game's adventures, or your mod's
own once it has some.

## Before you start

- A mod ([tutorial 2](02-first-mod.md)). In Mod Studio, **Tutorials**, **An atlas of your own** walks you through
  these steps in the program; its first step copies Proto Blade's Aseprite file
  ([`art/proto-blade.aseprite`](art/README.md)) into your mod's source folder for the picture.

## Your mod's adventures

1. On your mod's page, click **Adventures**. The page lists your mod's **Atlases**, its **Adventures** and its
   **Maps**. (Adventures open on the adventure screen, [tutorial 60](60-an-adventure-of-your-own.md); maps on the map
   screen, [tutorial 61](61-a-map-of-your-own.md).)
2. Click **New atlas…**. Type the name, `The Isles`; its id, `the-isles`, is made from it (it names the file,
   `atlases/the-isles.json`). Keep **Empty** (a plain surface with no polaroids yet, nothing of the game's) and click
   **Make it**. **A copy of the game's atlas** starts on a copy of the game's table with the game's five polaroids,
   each showing its own scene, and its camera's box instead.

   ![New atlas: The Isles typed, its id made from it, Empty picked](images/t59-new.png)

**An Example**, the third choice, makes a whole working set at once and saves it: **The Isles**, an atlas drawn on
isles in a sea (free art by Kenney, CC0), with two polaroids of adventures of your mod's own on a parchment map, each
drawn with a picture of its own and sized to its isle, the second kept locked until the first is won, and how far
players zoom set. Mod Studio makes the two adventures and
their map too ([tutorial 60](60-an-adventure-of-your-own.md), [tutorial 61](61-a-map-of-your-own.md)), with the
game's quests only, so the atlas plays in the game at once. Open its pieces to see how each is made.

![New atlas with An Example picked](images/t59-example-new.png)

![The Example atlas: the isles, The Trail and The Far Isle, the second unlocked by winning the first](images/t59-example.png)

## Replace the game's atlas

**Replaces the game's Linirea** (in the **New atlas** window, and in the atlas's settings) puts your atlas in the
game's atlas's place: Linirea isn't shown, yours is first and the game opens on it. Pick **A copy of the game's atlas**
to start from Linirea's polaroids, give it art of your own, and turn the switch on. The game's adventures keep their
progress. Keep a polaroid for each adventure players should still start: the checks name the ones you leave out.
On your own art, a game polaroid's scene shows only its moving figures (the game paints the scenery into its table),
so give it a picture of your own where that looks bare. Off, yours is a new atlas beside the game's.

## The atlas screen

The atlas opens on a board drawn as the game draws it: your atlas on its plain surface (or the game's table, or art of
your own), and the game's polaroids' parts, read from your copy of the game (never copied into your mod). Drag the
surface to look around, the wheel zooms, **Fit** shows the camera's box whole. Beside the board: the atlas's settings,
the picked polaroid's, and the checks.

3. Click **Add a polaroid…** and **Use** the forest. Its polaroid goes in the middle of the board, picked. A new
   polaroid is **empty**: it shows a plain card until it has a picture, as the game draws one, with the parts every
   polaroid has (the gold marker over it, the padlock while locked, the Continue sign during a run, the sparks as it
   unlocks). Add the mountain the same way.

   ![The Isles on its plain surface: the forest's and the mountain's polaroids, empty](images/t59-empty.png)

4. Drag them where you want them. Every change is one step of **Undo** (Ctrl+Z; **Redo**, Ctrl+Y).
5. Click the forest's polaroid. **Use the game's polaroid of…** shows one of the game's animated scenes on it: click
   **the forest** and the game's orc camp stands there. **None**, the first choice, keeps it empty. A look only gives
   the scene: the marker, the padlock, the sign and the sparks are on every polaroid, with a look or without, and a
   picture of your own is drawn in place of the scene.

## A picture of your own

6. Click the mountain's polaroid. Under **Pictures of your own**, beside **Its picture**, click **Picture…** and pick
   `proto-blade.aseprite` in your mod's `source` folder. Proto Blade stands where a polaroid's scene stands, playing
   his first animation, `Idle` (below), fitted into the polaroid whatever its pixel size, so a small pixel figure is as
   big as a large painting. A PNG, an Aseprite, a Krita or a Photoshop file works, or a folder of PNG frames; saving
   writes it into your mod, in `art/atlases/the-isles/`.
   - **While locked**: a picture of its own while the polaroid is locked; without one, its picture in grey.
   - **Once won**: a picture once its adventure has been won; without one, its picture.

## An animated picture

A polaroid's pictures can move, as characters' art does. An Aseprite file plays its first tag (Proto Blade's `Idle`),
a Krita file its animation or first storyboard scene, a Photoshop file its first group, a folder of PNG frames
(`0.png`, `1.png`, ...) its frames; a PNG on its own is a still picture. The board plays it in the state shown.

- **Frames a second**, under the picture: the art's own rate as drawn (12 for PNG frames). Type another to play it
  faster or slower.
- **Sharp pixels**: on for pixel art (Mod Studio tells it as it does for characters' art), so each pixel stays a sharp
  square; off, the picture is blended.

Saving writes an animated picture as the game reads one: a folder named after the picture,
`art/atlases/the-isles/the-isles_mountain_art/`, holding its frames `0.png` to the last and a `flipbook.json` with
its rate (and `"filter"` when Sharp pixels differs from your mod's), played in a loop. Where the game shows one picture
only (the adventure's brief and save slot, when it has none of its own), it shows the first frame.

## Its size

7. With the mountain picked, its box shows on the board with a blue corner: drag the corner out to make the polaroid
   bigger, or type a size under **Its size** (`1.3`: a third bigger; 1 is the game's size, 0.25 to 4). Everything of it
   grows with it: its picture or scene, its marker, padlock, signs and sparks. **The game's size** goes back to 1.

## Unlocked by

8. With the mountain picked, under **Unlocked by**, click **Pick…** and **Use** the forest. The mountain stays locked
   until the forest is won, and the board draws an arrow from the forest to it. An adventure that isn't on this atlas
   is said under the polaroid. The adventure's own unlock (the game's chain after the tutorial) must be done too.

   ![The mountain picked: Proto Blade as its picture, unlocked by winning the forest](images/t59-board.png)

## Its brief and its name

9. Type the brief's title and what players read in it before they start: the window a click on the polaroid opens.
   The atlas's **name**, at the top of the column, shows between the arrows. **Writing in** writes them in another
   language ([tutorial 52](52-languages-recruits-and-replaced-sounds.md)).

## Music, the camera's box, how far players zoom, its art

10. **Pick a song…** lists the game's songs and your mod's tracks; the play button beside one plays it, **Use** picks
   it. **Your own file…** plays an OGG or WAV of yours (copied into your mod's `music` folder when you save). **The
    atlas's own song** goes back to the game's.
11. **The camera's box**: players can scroll the atlas only inside it. Drag its corners on the board, or click **Fit to
    polaroids**; **The art's box** goes back to the art's own. Its corners snap to the art's edges as they come near
    (within a few pixels on screen), so a box the art's size is easy to make; hold **Ctrl** to place a corner freely.
12. **How far players zoom**: players zoom the atlas with the mouse wheel or a pinch. Inside the box the board draws
    two screen-shaped frames: the outer one, **Zoomed out**, is the most of the atlas players see at once; the inner
    one, **Zoomed in**, is as close as they can come. Drag a frame's corner to change it (it snaps to the box's edges).
    The frames are drawn for a 16:9 screen; **16:10** and **21:9** show other screens (a wider one sees more across).
    **As the game does** goes back to the game's own: out as far as the box allows, in to 1.8 times closer.

    ![The zoom frames inside the camera's box, the mountain made bigger](images/t59-zoom.png)

13. **Its art**: a new atlas is a **plain surface** of one colour, the game's table's size. **Picture…** draws your
    atlas on a picture of yours; **The game's table** draws it on a copy of the game's table, **A plain surface** goes
    back. Picture… says what size of picture matches the game's table: about 4096 × 1765 pixels, about 310 pixels to one
    of the atlas's units. Drag the green corner of your art on the board to size it (the polaroids keep their size), or
    type **How big** in pixels per unit (0: as wide as the game's table); under it the column says what that makes:
    its size in the atlas's units, about how many polaroids fit across and how sharp it is beside the game's table.
    The game's own atlas is always drawn on its table.

## The polaroids' parts

Every polaroid has the same parts, whatever it shows: the **marker** over it once it is unlocked (the game's gold
arrow), the marker **while pointed at**, the **padlock** over it while it is locked, which shakes, opens and drops as
it unlocks, the **Continue sign** on the adventure of the run in progress, and the **sparks** as it unlocks. Your
atlas can draw them its own way, on all its polaroids.

- Under **The polaroids' parts**, each part is **The game's** until you click **Picture…** beside it and pick your
  art, still or animated, as for a polaroid's picture: the padlock of the tutorials' art
  (`atlas-parts/padlock`, a folder of six frames, [`art/`](art/README.md)) or its `marker.png`. The game puts it in
  its own holder for that part, so the game's motion plays on yours: the marker's bob, the padlock's shake and drop
  as it unlocks. It fills the holder keeping its shape; the game's own marker and sign leave room round them, so leave
  some in yours. The padlock fills the place the game's padlock drops from, in the middle of the polaroid, so draw it
  without room round it. **The game's** goes back to the game's.
- Without a marker for **while pointed at**, the marker you drew is used, else the game's.
- The padlock has a third choice, **None**: a locked polaroid shows only its picture in grey, and no padlock drops as
  it unlocks (saved as `"padlock": false`).
- **Sparks when a polaroid unlocks**: untick it for no sparks.
- **Show as** shows them: **Locked** the padlock in the middle of each locked polaroid drawn with a picture of your
  own or empty (a look's scene has its padlock painted in, as the forest's locked camp shows), **Unlocked** the marker,
  **In a run** the Continue sign. The padlock's drop plays in the game as a polaroid unlocks (**Try in game**,
  **Replay unlocks**).

  ![The polaroids' parts: a padlock and a marker of your own, the sparks off](images/t59-parts.png)

They are saved in the atlas's file as `parts`, with their pictures in `art/atlases/the-isles/`:

```json
"parts": { "marker": "the-isles_part_marker", "padlock": "the-isles_part_padlock", "sparks": false }
```

The game's own atlas can have them too, in its patch (below): they are then on all its polaroids.

## As players see it

14. **Show as**: **Unlocked**, **Locked** (as a new player sees it: the forest's locked scene with its padlock, Proto
    Blade in grey with the padlock on him on the mountain), **Won** or **In a run** (the Continue sign on each
    polaroid, as on the adventure of a run in progress).

    ![Shown as Locked](images/t59-locked.png)

## Check and save

15. **Checks**, at the bottom of the column, says in the game's own words what it would leave out of your atlas,
    polaroids whose unlocks lead back to themselves (they could never unlock) and an empty polaroid with no picture
    yet; **Show** picks the polaroid.
16. Click **Save**. Mod Studio writes your atlas with the game's own writer:

    ```json
    {
    	"id": "the-isles",
    	"bounds": [-3.9, -2.3, 3.6, 1.8],
    	"zoom": [2, 4],
    	"polaroids": [
    		{ "id": "forest", "position": [-2.4, 0.3], "look": "forest" },
    		{ "id": "mountain", "position": [2.1, -0.8], "scale": 1.3, "art": "the-isles_mountain_art", "unlockedBy": "forest" }
    	]
    }
    ```

    its name and briefs in `strings/en.json` (`ATLAS_NAME_the-isles`, `ADVENTURE_BRIEF_mountain_TITLE`), and the
    picture as `art/atlases/the-isles/the-isles_mountain_art.png`. The format is the game's
    `docs/modding/atlas-json.md`.

Leaving the screen keeps your changes until you save them: the atlas's card on the Adventures page says so.

## Try it in the game

With the moddable game running in developer mode (the Game button says it is connected), click **Try in game** on the
atlas screen. It works on a test profile (**Test profiles…** switches the game to one), so your own saves are never
changed. Unsaved changes go to the game first: you don't need to save to try them.

- **Show it**: the game goes to its atlas and turns to your atlas's page, as its arrows do.
- While the game is connected, each change goes to it at once. Drop a polaroid somewhere else and it moves in the
  game too, as soon as nothing is open over the game's atlas (a window, the unlock reveal). The note under the board's
  tools says what the game did.
- **Wins and unlocks**: **Win its adventures** counts each polaroid's adventure as won, as a real win does, and opens
  the atlas again: the game plays what the wins unlock (the mountain, once the forest is won). Click the unlock
  through in the game, or with **Click through** beside the Game button, and your page shows the mountain open.
  **Win it** and **Not won** do it for one polaroid; **Replay unlocks** plays again the unlocks of those unlocked.
- **Check it**: the game's own check of your atlas as the game has it now. **Check in the game**, under **Checks**,
  asks for the same and lists what it finds there.

Start one of its adventures from its polaroid in the game, or from Mod Studio: the adventure screen's **In the game**
([tutorial 60](60-an-adventure-of-your-own.md)) plays it (a seed, a difficulty, a party) or from a node of its map.
The Game panel follows the run: **This run** lists the run's start and each node reached.

## Change the game's own atlas

On the Adventures page, **Change the game's atlas** opens the game's atlas the same way. Move its polaroids, add your
mod's adventures to it, take one off: Mod Studio saves only what differs, as `atlases/main.patch.json`, so the game's
own atlas stays as it is for everything you didn't change, and taking your mod away gives it back whole. A patch
moving the forest's polaroid holds only that:

```json
{
	"polaroids": [
		{ "id": "forest", "position": [-1.5, -0.5] }
	]
}
```
