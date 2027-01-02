# 60. An adventure of your own

## What you'll make

An **adventure** is a run on a map: where it starts, where its boss is, and the quests its nodes get. You'll make
**The Long Road**, a copy of the game's forest: a quest group of your own filled from the game's quests, the boss's
node given the forest's boss fight, the quests of one seed previewed, the run played headless three times, checked
and saved. Players start it from a polaroid on an atlas ([tutorial 59](59-an-atlas-of-your-own.md)).

Everything here uses the game's own quests and fights, so you can try an adventure before your mod has any of its
own. Mod Studio checks, previews and plays it with the game's own code: what it says is what the game does.

## Before you start

- A mod ([tutorial 2](02-first-mod.md)). In Mod Studio, **Tutorials**, **An adventure of your own** walks you
  through these steps in the program.

## A new adventure

1. On your mod's page, click **Adventures**, then **New adventure…**.
2. Pick what it starts from:
   - **Empty**: on a map you pick (the game's maps, or your mod's own), with its start and its boss picked from
     the map's nodes, one quest group to fill and nothing else.
   - **A copy of a game adventure**: its map, quest groups, nodes and settings copied, under an id of your own
     (not its victory achievements: winning your copy doesn't unlock what follows the game's adventure).
   - **Change a game adventure**: the game's adventure itself, changed (see the last part).
   - **An Example**: **The Trail**, saved at once, on a parchment map of your mod's own (free art by Kenney, CC0;
     made too unless your mod has it): nothing at the start, one of the game's fights drawn at the camp, and the
     game's `KrumThrone` forced at the boss. It names only the game's quests, so it plays at once; the steps below
     are all in it to look at.

     ![New adventure with An Example picked](images/t60-example-new.png)

     ![The Example adventure's camp: drawing from camp-fights, the game's fights](images/t60-example.png)

3. Pick **A copy of a game adventure** and keep the forest. Type the name, `The Long Road`; its id,
   `theLongRoad`, is made from it and names its two files. Click **Make it**.

   ![New adventure: a copy of the forest named The Long Road](images/t60-new.png)

The adventure screen opens. Nothing is saved until you click **Save**; leaving the screen keeps your changes, and
the adventure's card on the Adventures page says so. Every change is one step of **Undo** (Ctrl+Z; **Redo**,
Ctrl+Y).

## Replace a game adventure

With **A copy of a game adventure** picked, turn **Replaces the game's …** on: your copy keeps the game's id, so it
takes that adventure's place on the atlas and in players' saves (their wins, unlocks and achievements stay). The
whole adventure is yours to change; **Change a game adventure** (the last part) instead writes only your changes.

## Start and end

- **Name and brief**: the brief's title is the adventure's name on the atlas; **Writing in** writes it in another
  language ([tutorial 52](52-languages-recruits-and-replaced-sounds.md)).
- **Its pictures**: the **brief picture**, atop the brief (the window that starts it on the atlas; the game's own are
  1018 by 440 pixels), and the **save-slot picture**, behind the save slot while a run of it is going and on the card
  that says it has unlocked (524 by 644). A picture of another shape is stretched to that. Click **Picture…** beside
  one and pick a PNG, an Aseprite, a Krita or a Photoshop file (its first frame): `hills-brief.png` and
  `hills-slot.png` in the tutorials' art (`adventure-pictures`, [`art/`](art/README.md)) are the right shapes. Saving writes them into
  your mod as `assets/images/Asst_MapPreview_theLongRoad.png` and `Asst_SlotAdventure_theLongRoad.png`, the names the
  game looks for; **Take it away** takes one out again. Without its own, the card says what the game shows instead:
  its polaroid's picture (an animated one's first frame), else the game's picture of the look its polaroid names,
  else a plain stand-in; never one of the game's own adventures' pictures.

  ![Its pictures: the brief and the save slot given pictures of their own](images/t60-pictures.png)

- **When players can start it**: **After the tutorial** (as the game's forest), **After an adventure…** (once that
  adventure is won, by the achievement its win completes), **An achievement…** of the game's, or **Open from the
  start**. On an atlas, a polaroid's **Unlocked by** can keep it locked until another adventure is won too.
- **When it is won**: the achievements winning it completes, and whether the credits roll.
- **Start and boss**: the nodes of its map runs start on and the boss is on, picked from the map's nodes as the game
  builds them. Winning the boss's fight wins the adventure. **Map zoom** starts the map's camera farther out.

## The run

- **Its map** and **which way the party walks**: left to right, bottom to top, or along the roads as the map draws
  them. **Open the map**, beside the sections, opens it on the map screen ([tutorial 61](61-a-map-of-your-own.md)); a
  game's map offers a copy of your own to change.
- **A run starts with**: food, gold and items.
- **Emergent events**: the quest group events that can interrupt the walk at a stop are drawn from, and the chance
  at each stop.
- **Global quests**: quests on no node that run the whole run (XP for exploring, counting steps).
- **Limits**: at most so many quests with a tag on one map.
- **The default quest**: what a node gets when its group has no quest left for it.

## A quest group from the catalogue

A node draws its quest from a **quest group**: one at random, never one already on the map.

4. Click **Quest groups**, type `woods-picks` and click **Make it**. The group opens.
5. Click **Add quests…**: the **quest catalogue**, the game's quests and your mods', each said in words: its title,
   its id, what it is (a fight, a challenge, an enigma, a recruit, a store), its difficulty, its terrains, its region,
   and its first line. Type words of a quest's name or first line, or click **Filters…** to keep to a flag, a
   difficulty, a terrain or a region. Click **Add** on a few (each goes at the end of the group) and **Close**.
6. Click **Nodes**, open a node and pick `woods-picks` under **The group it draws from**. A node can have quests of
   its own too, drawn with its group's.

   ![The quest group woods-picks with three of the game's fights](images/t60-groups.png)

## The boss's quest

7. In **Nodes**, open the boss's node. Beside **The quest it always gets**, click **Pick…** and **Use** the game's
   `KrumThrone`, the forest's boss fight. Whatever the seed, the boss's node gets it.

**Add a node…** offers the map's nodes and stops the adventure doesn't name yet; a node it doesn't name gets the
default quest.

## Preview a seed, play it headless

8. Beside the sections, type a seed under **Preview a seed** and click **Preview**: the quests a new run with that
   seed puts on each node, laid out by the game's own draw, and why each node got its quest (forced, drawn from its
   group, one of its own, or the default because its group had none left).

   ![Seed 7 previewed: each node's quest and why](images/t60-preview.png)
9. Click **Play it headless**: the game's own run code plays your adventure three times, seeds 1 to 3, with no game
   open, the choices made at random by the seed and every fight played by the game's AI, and says how each run
   ended: won at the boss, lost a fight at a node, still going after the fight limit, or stuck at a node (a node
   with no road forward, say).

   ![Three headless runs and how each ended](images/t60-headless.png)

## Check and save

10. **Checks**, beside the sections, says in the game's own words what would go wrong: a group or quest that isn't
    there, a node not on the map, a start or boss node the map lacks, a node with no road forward, a group with
    fewer quests than the nodes drawing from it, an adventure on no atlas, no brief or save-slot picture of its own. **The game's whole check** also reads the
    game's achievements and roster (an unlock or victory achievement that doesn't exist), as the game will once the
    adventure is saved.
11. Click **Save**. Mod Studio writes the adventure's two files as the game reads them:
    `adventures/theLongRoad.json` (where it starts and ends) and `assigners/questAssigner-theLongRoad.json` (the run,
    its quest groups and nodes), its name in `strings/en.json` and its pictures in `assets/images/`. **Advanced**
    shows both as JSON.

**Advanced**, the last section, shows **map generation** (each run drawing a kind for the nodes along its roads, a
fight, an event or a store, by rules on the kinds before) as JSON with a plain line saying what it does, and both
files as JSON to type into.

## Try it in the game

With the moddable game running in developer mode (the Game button says it is connected), the **In the game** card
beside the sections plays your adventure in the game, on a test profile (**Test profiles…** switches the game to one),
so your own saves are never changed. Unsaved changes go to the game first: you don't need to save to try them.

- **Play it in the game**: a new run with a seed (empty: any), a difficulty and a party of up to three of the
  profile's heroes (none: its own party). The same seed lays out the same map.
- **From a node…**: the same, then the party goes to the node you pick once the map waits for you; comics and books
  on the way are clicked through.
- **Check in the game**: the game's own check of the adventure as the game has it now, listed in the card.
- Beside **Preview**, **In the game** lays the same seed out in the running game and says where it differs from the
  preview here (it shouldn't: both are the game's own draw).

The Game panel follows the run: **This run** lists its start and each node reached.

## Change a game adventure

On the Adventures page, **Change a game adventure…** opens one of the game's adventures the same way. Add quests to
the forest's groups, change its food, give a node a forced quest: Mod Studio saves only what differs, as
`adventures/forest.patch.json` and `assigners/questAssigner-forest.patch.json`, so the game's adventure stays as it
is for everything you didn't change, and taking your mod away gives it back whole. Quests added to a group are
saved as added, so they're added to the group as the game has it:

```json
{
	"adventures": [
		{
			"id": "forest",
			"questGroups": [
				{ "name": "woods-easy", "$append": { "quests": ["KrumThrone"] } }
			]
		}
	]
}
```
