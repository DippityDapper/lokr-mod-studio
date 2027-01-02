# 63. Quests of your own

## What you'll make

A **quest** is what happens when the party reaches a node of an adventure's map: the marker standing on the node,
the dialog the party reads and answers in the quest book, its fight, its rewards and what happens after. You'll make
**The Lantern Well**: a well that glows in the dark, a reply that climbs down into a fight, a dice challenge to read
the old marks, gold and XP for winning the fight, and the well's marker changed once it is done. Then you'll check
it, play it headless and try it in the running game, and change one of the game's own quests.

Mod Studio reads and writes the quest as the game's file holds it (`quests/LanternWell.json`, the game's quest JSON,
`modding/quest-json.md` in the game's docs), and everything that checks or plays it is the game's own code: its quest
rules (the same words the game says when it loads your mod), its quest builder and its run code.

## Before you start

- A mod ([tutorial 2](02-first-mod.md)). In Mod Studio, **Tutorials**, **Quests of your own** walks you through these
  steps in the program.
- An adventure offers a quest through its quest groups ([tutorial 60](60-an-adventure-of-your-own.md)).
- For Try in game, the game connected to Mod Studio ([tutorial 21](21-link-to-the-game.md)).

## A new quest

1. On your mod's page, click **Adventures**. The **Quests** card lists your mod's quests. Click **New quest…**.
2. Keep **Empty** and type the name `Lantern Well`; its id, `LanternWell`, is made from it. Adventures name a quest by
   its id. An id the game's own quests have is refused (change that quest instead, below), and so is the name of one
   of the game's quest files, which a file of yours would replace.
3. Click **Make it**. **Empty** means empty: no marker, no fight, no dialog, and nothing happens when the party arrives.
   **A copy of a game quest…** starts with everything one of the game's quests has, under your own id. **An Example**
   makes and saves a working quest at once and puts it at the camp of the Example adventure (made with its map when
   your mod has none, [tutorial 60](60-an-adventure-of-your-own.md)): the Example marker, a dialog whose replies start
   a fight of the game's or leave, gold and experience, the camera moving closer, a cart put on the map and hidden
   after the fight, a puff of smoke, the marker burning, the rewards and the Example store (made with it too).

   ![New quest: Lantern Well, empty](images/t63-new.png)

The quest screen opens. Nothing is saved until you click **Save**; leaving the screen keeps your changes, and the
quest's card on the Adventures page says so. Every change is one step of **Undo** (Ctrl+Z; **Redo**, Ctrl+Y).

## On the map

The first section, **On the map**, is how the quest stands on its node:

- **Its marker**: none, one of your own ([tutorial 66](66-markers-and-comics.md)) or one of the game's (**A marker…**
  lists yours first, then those the game's quests use, each drawn).
- **Its node's icon**: the icon the node shows before the party gets there (a fight, a challenge, an enigma, a
  recruit, a store, or none).
- **When it shows**: from the start, when the party comes near (the game's way), or only when a step of another quest
  reveals it.
- **Its fights**: type `combat_orcFollowedAmbush` (one of the game's fights) and press Enter. A reply or a step
  starts the quest's fight; with several fights listed, they are rooms fought one after the other.
- **Tags**: an adventure's quest groups draw quests by them: the kind of node (`COMBAT`), how hard (`EASY`) and where
  it fits (`TERRAIN_WOODS`), each said in words under the box.
- **How it plays**: whether it can be entered again, uses a day, lets the party leave its fight, how many there can be
  in a game and on one adventure's map, and whether its marker changes only by steps. Where one of the game's quests
  decides one of these in C#, the screen says so instead.

![On the map: the marker, the node's icon, when it shows and the fight](images/t63-map.png)

## Dialogs

4. Click **Dialogs**, then **Add a dialog**: a dialog with its first line, shown when the party arrives (a **Show a
   dialog** step is put in What happens for you).
5. The dialog shows as a graph: each line and reply a box, a node's next nodes in the column to its right, a jump to
   another line dashed. Click a box to change it in its card under the graph.
6. In the first line's card, type who says it, `The lantern well` (the first line's is the quest book's heading, and
   the quest's name on its card), and what it says: `A well glows in the dark. Old marks are cut into its stones.`
   (`##` starts a new paragraph). Give it a picture: **The game's pictures…** (those the game's quest book shows) or
   **My own picture…** (a PNG, an Aseprite file, a Krita or Photoshop file, or a folder of PNG frames: an animated
   picture plays in a loop). Your own picture is saved in `art/quests/LanternWell/`, where the game finds it by name.
7. Under **Add after this line**, click **A reply**, type `Climb down.` and set **Starts the quest's fight** to **Yes**.
8. Click the line's box again and add **A dice challenge**: type `Read the old marks.`, and under what it asks for, a
   tag a hero needs to roll (`ct_legend`, or none for anyone). It comes with a line shown when the roll succeeds and
   one shown when it fails. While no hero has what it asks, the game greys it, so keep another way on beside it.

   ![The dialog's graph, the line picked](images/t63-dialogs.png)

A reply can also need an item (**A reply needing an item**), cost gold (**A reply costing gold**) or show the rewards
of one of the quest's reward lists (**The rewards**). In any reply's card you set whether it starts the quest's fight,
lists the hero roster's recruits (as the game's taverns do), goes on to another line of the dialog instead of its own
next lines, and changes a counter (the quest's own, or one kept for the whole run).

**Writing in** (at the top of Dialogs) writes the lines in another language. English is written in the quest itself;
another language goes into your mod's `strings/<language>.json` under the key the game looks the line up by, shown
under each line (`lanternwell.2`).

## Rewards

9. Click **Rewards**, then **Add a reward list**: a list `success`. In it, click **Gold** and **XP**. Each amount is a
   number (**−** and **+**) or one of the game's tiers, the way the game's own quests give theirs: **middle** gold is
   the game's `rewards.loot.mid`, which grows as the game's rewards do.

   ![The success list: gold and XP at the game's middle tiers](images/t63-rewards.png)

An item given or taken, loot drawn from a loot table, a map buff ([tutorial 62](62-map-buffs.md)), healing, damage,
a star and the injuries check after a fight are the other kinds; a reward the screen has no words for is kept as the
file has it and shown in **Advanced**.

## What happens

10. Click **What happens**. Each moment has its steps, in order: **When the party reaches it** (your dialog's step is
    there), **After its fight is won**, **After the party leaves its fight**, **After its fight is lost**.
11. Under **After its fight is won**, click **Show rewards** (it shows your `success` list under the title Victory),
    then **Its marker** (the marker's state set to `solved`).

    ![What happens: the dialog shown on arrival, rewards and the marker after the fight](images/t63-steps.png)

The other steps: the fight (the quest's own, or others), a store of what a loot table gives, the game's buff stores, a
comic, a wait, a shake of the map, leaving for the next adventure, counters, a C# step of your mod's own
(**Your mod's C#**, [tutorial 46](46-your-own-csharp-action.md)), and the map steps: the camera, scenery, a piece put on
the map, an effect, a sound and an achievement ([tutorial 68](68-map-steps.md)).

## Check, play it headless, save

12. **Checks**, in the column, says in the game's own words what would go wrong: a dialog a step shows that isn't
    there, a reward list a reply names that isn't there, a jump to a line of another dialog, two lines of one id, a
    reward type or a reply kind the game doesn't know, a C# hook or a fight that isn't there, a fight started while
    the quest lists none, a dialog opening on a line with no picture. What the game's quest builder refuses says so
    first: the game wouldn't load your mod's quests.
13. Click **Play it headless**. The game's own run code plays the quest three times on the start node of a new run of
    the forest (or the adventure you pick), the replies picked at random by each seed and the fight played by the
    game's AI, and says how each ended: played through to the next node choice, or where it got stuck.

    ![Checks and three headless runs](images/t63-play.png)

14. Click **Save**. Mod Studio writes `quests/LanternWell.json`:

```json
{
	"id": "LanternWell",
	"cinematics": {
		"onReach": [
			{ "showDialog": "theDialog" }
		],
		"onWinCombat": [
			{ "showRewards": { "title": "MAP_RESULT_TITLE_VICTORY", "results": "success" } },
			{ "setNodeVisualState": "solved" }
		]
	},
	"encounters": ["combat_orcFollowedAmbush"],
	"dialogs": { "theDialog": { "id": "theDialog", "nodes": [ ... ] } },
	"results": {
		"success": [
			{ "type": "guild.attribute", "kind": "loot", "amount": { "config": "rewards.loot.mid" } },
			{ "type": "giveXP", "amount": { "config": "rewards.starXp.mid" } }
		]
	}
}
```

To meet it in a run, put `LanternWell` in a quest group of one of your adventures ([tutorial 60](60-an-adventure-of-your-own.md)).

## Try it in the game

With the game connected, **Try in game** starts a new run of the adventure picked in the column, puts the party on the
node you type (or leaves it where the run starts) and plays your quest there, as the game plays it when the party
arrives. Your quest's unsaved changes are sent first; lines in other languages reach the game once saved.

## Change a game quest

On the Adventures page, **Change a game quest…** picks one of the game's quests and opens it on the same screen. Change
what you want, and Mod Studio saves only what differs, in `quests/<the game's file>.patch.json` (for a file of several
quests, an entry by the quest's id). Taking your mod away gives the game's quest back whole.
