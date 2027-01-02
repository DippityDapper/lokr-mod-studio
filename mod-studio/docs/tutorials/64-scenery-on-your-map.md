# 64. Scenery on your map

## What you'll make

A map's **scenery** is what lives on it between the nodes: a windmill turning, a crow flying along a path, smoke from
a chimney, a brook you hear, an egg that shows only sometimes. You'll put an animated windmill of your own on a map,
move it, send a crow along a path, make the windmill do something when it is clicked (it bounces and, at the third
click, raises an event for your C#), try the click on the board, and make a **spawnable piece** a quest can put on the
map later.

Mod Studio builds each piece with the game's own code, on a live stage under the board: the frames play, the crow flies
its path, an effect runs, as they will in the game. The checks are the game's too.

## Before you start

- A map of your own ([tutorial 61](61-a-map-of-your-own.md)). An **Empty** map is the plainest start: a plain surface
  of our own, nothing of the game's map on it.
- Art for the windmill: an Aseprite, Krita or Photoshop file (its first animation), a folder of PNG frames
  (`0.png`, `1.png`, ...) or a single PNG for a still picture. In Mod Studio, **Tutorials**, **Scenery on your map**
  walks you through these steps in the program.

## A piece of scenery

1. Open your map on the map screen (Adventures, **Open** on its card).
2. Click **+ Picture** above the board and pick your windmill's art. The piece goes in the middle of the board,
   picked, named after the file (`windmill1`), and its card shows beside the board. An animated picture plays on the
   board as it will in the game. **+ Effect** picks one of your mod's effects or the game's; **+ Sound** a piece that
   only plays a sound (the board marks where it is).
3. Drag the windmill where it stands: its feet (the bottom middle of its picture) are its place. A drag is one step of
   **Undo**. The card also takes its place typed, its **size** (1 is the picture's own, at 100 pixels a map unit),
   **Flipped**, and how it is drawn among the pieces: **By its height** (the game sorts scenery, nodes and the party by
   how high they stand), or over or under those at its height.

   ![An animated windmill of our own on an Empty map, its card beside the board](images/t64-piece.png)

## A crow on a path

4. Add the crow's art with **+ Picture**, then on its card click **Give it a path** under **Moves along a path…**.
   Two diamonds appear on the board: the green one is where it starts. Drag them; **Add a point** adds one past the
   last. The crow follows the game's curve through its points, the curve the game draws roads with.
5. Give it a speed (map units a second) and what it does at its end: **Starts again**, **Turns back** or **Stops**.
   **Turns the way it moves** flips the picture as it turns.
6. Under **Plays…**, **Every few seconds** makes it fly once every 8 to 15 seconds, say, hidden between flights: the
   wait is picked between the two numbers each time. An animated picture played every few seconds plays once, then
   shows its first frame; an effect plays once.

   ![The crow's path: three points dragged on the board, the path drawn along the game's curve](images/t64-path.png)

## When clicked…

7. Pick the windmill. Under **When clicked…**: **It bounces**, **A sound…** (one of your mod's sounds or the game's),
   and what it looks like: **Looks the same**, **Plays a picture once…** (a picture of yours played once, then back)
   or one of its looks.
8. Type a name under **Counts the clicks as**, `mill`: each click adds one to the guild's count of that name, saved with
   the run, which quests read as a `guildInt`. Set **at 3 clicks** and, under **Once the count reaches 3**, what then
   happens: **Raises an event for your C#** (`millDone`: a `SceneryClickedEvent`), **Adds to an achievement** (its id),
   a sound, a bounce, a picture played or a look switched to.
9. Click **Try a click**, or **Try clicks** above the board and click the windmill on the board: it does what the game's
   click does. The bar says what happened: `Clicked 3 times; the counter mill is 3 of 3; its then happened; raised
   millDone`. Sounds play through Mod Studio's sound player; nothing is counted in a save.

   ![When clicked… in words, and a click tried on the board](images/t64-click.png)

## Shown sometimes, one of a group, hidden, looks

- **Starts hidden**: hidden until a quest's step shows it.
- **How often it shows each time the map loads**: 40% of the time, say. The game decides as the map loads, with the
  view's own random, never the run's, so a replay of a run stays the same.
- **One of a group…**: **+ New group**, then put eggs in it; at most one piece of a group shows each time the map loads,
  picked evenly among them, as often as the group's chance says.
- **Looks a quest can switch to…**: **+ A look…** gives the piece another picture under a name (`angry`); a quest's
  step, or a click, switches it to that look.

While you change the map every piece shows, even those the game hides at first or shows only sometimes: zoomed in,
their names on the board say so (`hidden at first`, `shown 40%`, `one of eggs`), as does the picked piece's.

## The checks

**What the game finds**, at the bottom of a piece's card, and the map's **Checks** say what the game's own rules find in
each piece: an unknown setting, a picture that isn't there, a click the game can't do. A piece with a problem is left out
of the map in the game (the rest of the map still loads), and its name on the board says so.

## Save

10. Click **Save** (Ctrl+S). Mod Studio writes the map's `scenery` and `groups` into `map.json`, and your pictures into
    the map's folder as the game reads them: a still as `<name>.png`, an animated one as a folder `<name>/` of frames
    `0.png` to `N-1.png` with a `flipbook.json`:

    ```json
    "scenery": [
    	{ "id": "windmill1", "picture": "MyMap_windmill", "position": [-3.5, 1.2], "click": { "punch": true, "counter": "mill", "times": 3, "then": { "event": "millDone" } } },
    	{ "id": "crow1", "picture": "MyMap_crow", "every": [8, 15], "position": [-6, 3], "path": { "points": [[0, 0], [4, 1], [8, 0]], "speed": 2, "loop": "back", "face": true } }
    ]
    ```

    A map with scenery needs the game's content API 3.31: saving raises your mod's `gameApi` when it does. The format is
    the game's `docs/modding/map-json.md` ("Scenery").

## A spawnable piece

A **spawnable piece** is a piece of scenery of its own, in `assets/scenario/<Name>/piece.json`, that a quest's or a
fight's step puts on the map by its name (a cart that arrives, flags on a camp). On the Adventures page, **Spawnable
pieces**, click **New piece…**, name it `MyCart` and **Make it**. The piece screen draws it at the middle of a board as
the game builds it, with the same card: a picture, a path, a click, looks. It has no id, place or group of its own: a
spawn gives it where it stands. **Save** writes `piece.json` and its pictures in its folder.

![A spawnable piece on its own screen](images/t64-spawnable.png)
