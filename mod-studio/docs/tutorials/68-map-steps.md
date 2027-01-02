# 68. Map steps in a quest

## What you'll make

A quest's steps can act on the map itself: move its camera, put a piece of yours on it, show, hide or switch its
scenery, and play effects, sounds and comics. You'll give **The Lantern Well** ([tutorial 63](63-quests-of-your-own.md))
a camera move to its node as the party arrives, your cart (`MyCart`, [tutorial 64](64-scenery-on-your-map.md)) beside
the well, and the cart gone once the fight is won. Then you'll try one step at a time in the running game.

Each step is the game's own quest JSON ("Map steps" in the game's `docs/modding/quest-json.md`). Mod Studio says it in
words, names what it acts on through pickers, and asks the game's own parser what is wrong with it.

## Before you start

- The Lantern Well from [tutorial 63](63-quests-of-your-own.md), and the spawnable piece `MyCart` from
  [tutorial 64](64-scenery-on-your-map.md) (or any picture of your mod's).
- For Try this step in the game: the game connected to Mod Studio ([tutorial 21](21-link-to-the-game.md)) and a run on
  the map: **Try in game** on the quest screen starts one.
- In Mod Studio, **Tutorials**, **Map steps in a quest** walks you through these steps in the program.

## The camera

1. On your mod's Adventures page, open The Lantern Well and click **What happens**.
2. Under **When the party reaches it**, click **The camera**. The new step reads *Move the camera closer, over 1 s*.
   Its card is framed: it is the step picked. Click a step's words to pick another.
3. At **Where**, click **A node of the map…** and pick `woods2`. The nodes are those of the map of the adventure picked
   beside, under **Play it headless** (the forest, unless you pick another). **Where the camera is** leaves it there.
4. Under the step, a still of the map shows where it acts: the map around `woods2`, the node ringed. Click
   **A view height**: the camera's view is framed at that height, in map units (**View height** steps it by half a
   unit). It starts at the nearest the map allows, so the move shows. **Closer** and **Farther** are the game's own
   zoom steps, and **Keeps its zoom** leaves the zoom alone. The map's zoom range keeps the view inside, and the screen
   says the range: your map's own (its `map.json` `"zoom"`), or for a map with none the game's, which on the forest is
   about 5 to 10 units high. A run opens a map at its farthest, so **Farther** changes nothing there until the player
   zooms in.
   **Seconds** is how long the move takes.

   ![The camera step picked: its node on the map's still, the camera's view framed](images/t68-camera.png)

## Your cart on the map

5. Click **Put a piece**. It names your first spawnable piece, `MyCart` (or your first picture). **A piece or
   picture…** picks another: your pieces (made on the Adventures page) and your pictures, still or animated. **Where**
   puts it on a node (**The quest's node** is wherever an adventure puts your quest), **Moved across** and **up** move
   it from there in map units, and **Its id** names it for later steps: type `cart`.
6. Under **After its fight is won**, click **Scenery**. It names the cart your spawn step put on the map (a map's own
   scenery pieces are offered too). Click **Hide it**: *Hide cart*. **Show it**, **Play it from its start** and
   **Switch its look** (one of the piece's looks) are the other things a scenery step does.

   ![What happens with the map steps in words](images/t68-steps.png)

What a spawn or scenery step changes stays with the run: the game keeps it in the guild's context and shows it again
when the map loads, after a save too.

## More map steps

- **An effect** plays one of your effects or one of the game's on a node; **A sound** plays one of your sounds or one
  of the game's; **Shake** shakes the map and **Wait** waits, for their seconds.
- **A comic** shows one of your comics ([tutorial 66](66-markers-and-comics.md)) or one of the game's; **An
  achievement** adds to one of your achievements ([tutorial 67](67-items-loot-and-achievements.md)) or one of the
  game's.
- The pickers of [tutorials 66 and 67](66-markers-and-comics.md) are in the rest of the quest screen too: **A marker…**
  (On the map) offers your markers beside the game's, and **Its marker** in What happens offers your marker's own
  states; **A loot table…** picks what a store sells or a loot reward draws; **An item…** picks an item a reward gives
  or a reply needs.
- A step the game can't read says why under it, in the game's own words.
- Quests written before these steps had waits, shakes and comics as helper steps (`{"helper": "Sleep", "args": [1]}`).
  They still read, and a change writes them in the new form (`{"wait": 1}`).

![The nodes of the map, picked for a step](images/t68-pickers.png)

## One step in the game

7. With the game connected and a run on its map (**Try in game** starts one), click **Try this step in the game** under
   a step. The game plays that one step on its map with its own parser, and the step's card says so, then says when it
   has played. A step the game can't play now is said in words: not on a map, the map busy, or a step that plays only
   in its quest (a dialog, rewards, the fight), which is greyed. An older game says it needs updating.
8. Under a scenery step, **Show it in the game** shows the piece's look in the game without keeping it with the run.

The game plays a step with your mod as it has it loaded: save a new piece or picture first.

## Save

9. Click **Save**. The steps go into `quests/LanternWell.json` as the game reads them, and your mod's `gameApi` becomes
   3.31 (the content API the map steps came in):

```json
"cinematics": {
	"onReach": [
		{ "showDialog": "theDialog" },
		{ "camera": { "node": "woods2", "zoom": 6 } },
		{ "spawn": "MyCart", "node": "woods2", "id": "cart" }
	],
	"onWinCombat": [
		{ "showRewards": { "title": "MAP_RESULT_TITLE_VICTORY", "results": "success" } },
		{ "scenery": "cart", "do": "hide" }
	]
}
```
