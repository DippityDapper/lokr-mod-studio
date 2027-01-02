# 61. A map of your own

## What you'll make

A **map** is where an adventure's run is walked: its nodes, the roads between them and the stops along them, drawn
on one of the game's maps or a picture of your own. You'll copy the game's forest map, **MyForest**, move a node, add
one and connect it with a road that bends and has a stop, fit the camera's box, choose how far players zoom and how the
game draws the roads, check it and save it.

Mod Studio draws the map with the game's own code: the game's art is read from your copy of the game (never copied
into your mod), the roads follow the curve the game's builder makes, the stops are named as the game names them, and
the checks are the game's.

## Before you start

- A mod ([tutorial 2](02-first-mod.md)). In Mod Studio, **Tutorials**, **A map of your own** walks you through these
  steps in the program.

## A new map

1. On your mod's page, click **Adventures**, then **New map…** on the **Maps** card.
2. Type the name, `MyForest`. Adventures name the map they are on by it (their quest assigner's `mapPrefab`), and it
   names the map's folder, `assets/scenario/MyForest/`. A name the game's own maps have is refused: your map would
   take that map's place in every adventure on it.
3. Keep **A copy of a game map** with the forest and click **Make it**. The copy starts with every node and road of
   the game's forest map, as the game's export writes them. **Empty** starts with a start and a boss node on a plain
   surface of our own, the roads drawn as plain ink and no scenery: nothing of the game's map shows (empty means
   empty). **Empty, on a game map's art** starts the same two nodes on a game map's art and scenery instead, with no
   roads drawn; **Change…** picks that map, or the one a copy is made of (**More of the game's maps** lists the game's
   older ones too). **An Example** makes and saves the Example map under the name typed (`TrailMap` when none
   is): a start, a camp and a boss on two winding roads, built on the game's tutorial map, drawn on parchment with the
   roads inked along the game's own curves and mountains, forests, a lake and a castle round them (free art by Kenney,
   CC0), with scenery of its own ([tutorial 64](64-scenery-on-your-map.md)): a windmill whose sails turn, which gives
   the miller, an achievement made with it, after five clicks, and a crow flying a path.

   ![New map: MyForest, a copy of the game's forest map](images/t61-new.png)

   ![New map with An Example picked](images/t61-example-new.png)

   ![The Example map: parchment, the roads inked along the game's curves, the camp picked](images/t61-example.png)

## Replace a game map

With **A copy of a game map** picked, turn **Replaces the game's …** on: the map keeps the game's name, so every
adventure on that map uses yours, with nothing else to change. Keep the node ids the adventures' quests are placed
on (the copy has them). Off, yours is a new map beside the game's.

## The map screen

The map opens on a board drawn as the game draws it: the forest's art and scenery, the roads as lines along the
path a party walks, the stops as small dots on them, an arrow on each road the way a party goes forward, and the
camera's box. Drag the map to look around, the wheel zooms, **Fit** shows the camera's box whole. Beside the board:
what you picked, the map's settings, and the checks.

4. Drag a node. Its roads' ends follow it, and the roads bend along the game's curve. Every change is one step of
   **Undo** (Ctrl+Z; **Redo**, Ctrl+Y).
5. Click a node to pick it: its id (adventures' quest assigners name nodes by it), its place in the map's units to
   type, the roads that reach it.
6. Click **Add a node**. `node1` goes in the middle of the board, picked; drag it where you want it.

   ![node1 added and picked on the board](images/t61-board.png)

## A road with a bend and a stop

7. With `node1` picked, click **Connect to another…** in the column, then click a node near it on the board. A
   straight road joins them, picked. (**Connect…** above the board does the same for the picked node; Escape stops.)
8. Click **Add a bend**. A diamond appears on the road: drag it, and the road follows the game's curve through it.
   A double click on the picked road adds a bend where you clicked. **Straighten** takes every bend off, **Turn
   around** swaps the road's two ends.
9. Under **Stops along it**, **+** and **−** set how many stops the road has. A party stops there between the two
   nodes, and an adventure's quest assigner can put quests on a stop by its name, which the game makes from the road's
   two nodes: `node1-woods1`, then `node1-woods1-1`. Drag a stop along its road to move it, or type where it is (a share
   of the way from the road's first node). A road with no stops given has the game's one, in the middle.

   ![A road from node1 with a bend and two stops](images/t61-road.png)

## The camera's box

10. The game's camera keeps inside this box. Click **Fit to the nodes**, or drag its corners on the board. **The
    game's box** goes back to the forest's.

## How far players zoom

Inside the camera's box the board draws two frames the shape of a screen: the outer one is the most of the map players
see zoomed all the way out, the inner one as close as they can zoom in (the mouse wheel zooms toward the pointer, two
fingers pinch; a quest's camera step keeps inside the same range). Drag a frame's top right corner to change it: it
snaps onto the box's edges as it comes near (hold Ctrl or Alt to place it freely), and never goes past what the box
allows. **The frames are drawn for a screen of** 16:9, 16:10 or 21:9: a wider screen sees more across. **As the game
does** takes your range off: out as far as the box allows, in to twice as close. It is written as map.json's `zoom`,
`[nearest, farthest]`, the heights of the view in the map's units.

![The zoom frames inside the camera's box](images/t61-zoom.png)

## Roads the game draws

The game's own maps paint their roads into their art, so a map of yours on its own art or a plain surface shows only the
party's path dots unless the game draws its roads. Under **Roads the game draws**, in the map's section:

- **None**: nothing is drawn, as on the game's maps.
- **Plain ink**: a line of our own along each road's curve, under the scenery and the nodes (give its width).
- **Your picture…**: a picture of yours (still or animated) tiled along each road at a width; one copy covers as many
  map units along the road as you give, else its own shape at that width. It is written into the map's folder on Save.

The board draws the roads as the game does, with the game's own road renderer. A road's card has **No road drawn**: the
game draws nothing there, and a party still walks it.

![Roads of a picture of our own, one road not drawn](images/t61-roads.png)

## The rest of the map

- **The game's map it builds on**: the looks of its nodes and roads, its music and layering, and its art unless your
  map has its own. **Change…** picks another.
- **Its art**: **Your picture…** draws your map on a picture of yours (a PNG, an Aseprite, a Krita or a Photoshop file:
  its first frame, written into the map's folder as a PNG when you save), as wide as the game map's art unless you
  give its pixels per unit; **Keep the game map's scenery over it** keeps the forest's houses and fields on it. **A
  plain surface** draws the map on a plain surface of our own over its camera's box (map.json's `plain`), none of the
  game map's art or scenery; **The game's art** goes back to it.
- **Scenery**: pieces of your own (a picture, an effect, a sound) placed, moving and clicked: [tutorial 64](64-scenery-on-your-map.md).
- **Music**: a track of your mod's music folder or one of the game's songs, in place of the game map's. A map naming
  music needs the game's content API 3.29: saving raises your mod's `gameApi` when it does.
- **The way a party goes forward**: along each road (from its first node to its other), left to right, or bottom to
  top. An adventure says which in its run's settings; the arrows show it.
- **Quests drawn on the nodes**: for each of your mod's adventures on this map, its nodes' quests as its quest
  assigner names them (a quest it always has, the quests it picks from, its group), its start and boss marked. Type a
  seed and click **Lay out**: the game's own draw puts a quest on each node and stop, as a run started with that seed
  would, and a click on a node says why it got its quest.

## Check and save

11. **Checks**, at the bottom of the column, says what stops the game's builder (no nodes, two nodes of one id, a road
    to a node that isn't there, a bad camera box, art that isn't a picture), settings it doesn't read, music naming
    no track, and, for your adventures on this map, what the game's adventure rules find there: a node of the quest
    assigner that isn't on the map, the start or boss node missing, a node with no road forward, the boss out of
    reach.
12. Click **Save** (Ctrl+S). Mod Studio writes `assets/scenario/MyForest/map.json` in the game's format:

    ```json
    {
    	"base": "MapContentZogMapWIP",
    	"nodes": [
    		{ "id": "start", "position": [-16.2, -2.3] },
    		{ "id": "node1", "position": [-9.5, 1.2] }
    	],
    	"connections": [
    		{ "from": "node1", "to": "woods1", "points": [[-9.5, 1.2], [-8.1, 2.6], [-6.4, 1.9]], "intermediates": [0.3333, 0.6667] }
    	]
    }
    ```

    The format is the game's `docs/modding/map-json.md`. An adventure uses your map by naming `MyForest` as its map. A
    map drawn plain, with roads, a zoom or scenery needs the game's content API 3.31: saving raises your mod's `gameApi`
    when it does.

Leaving the screen keeps your changes until you save them: the map's card on the Adventures page says so.

## Try it in the game

With the moddable game running in developer mode (the Game button says it is connected) and an adventure's quests
shown on the map, right-click a node, or pick it and click **Play from here in the game**: Try in game opens at **From
a node**, and its **Play from here** starts a new run of that adventure in the game and puts the party on the node once
the map waits (on a test profile, so your own saves are never changed; unsaved changes go to the game first).
**Try in game** in the board's tools opens it too: at the node picked, else at **Play it**, from the adventure's start.

While a run goes on in the game on this map, the screen draws it over the map as the party moves: the node the party
is on, the nodes visited, the run's quests under the nodes, and **The run in the game** beside the map says where it
is.
