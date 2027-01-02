# 70. Fights of your own

## What you'll make

A fight of your own, **Bog Ambush**: an orc chief waiting on a place of its own, a goblin joining in round 2, a shaman
the chief calls in when he is hurt, a sleeping camp the party can walk past, a line said as the fight begins and a
parley the player can answer. You'll check it with the game's own checks, play it three times headless by the game's
own fight code, try it in Mod Studio's fight box, save it and try it in the running game, one step at a time too.

A fight is the game's encounter file (`encounters/<id>.json`, the game's `docs/modding/encounter-json.md`). Mod Studio
says every part of it in words and writes it as the game reads it; what it doesn't show is kept as the file has it.

## Before you start

- A mod of your own ([tutorial 2](02-first-mod.md)).
- For Try in game: the game connected to Mod Studio ([tutorial 21](21-link-to-the-game.md)).
- In Mod Studio, **Tutorials**, **Fights of your own** walks you through these steps in the program.

## A new fight

1. On your mod's page, click **Adventures**. Under **Fights**, click **New fight…**.
2. Leave **Empty** picked and type the name `Bog Ambush`: the id `combat_bogAmbush` is made from it (the file's name,
   and what quests list it by). Click **Make it**.

   **Empty** brings a place of its own: plain ground, 12 by 8 hexes you can all walk on, the party's four places at its
   left, nothing else, and silence until you pick music. **A copy of a game fight…** starts from one of the game's
   fights, on the game's battlefield. **A change to a game fight…** changes one of the game's itself: only what you
   change is saved, as a patch. **An Example** makes and saves one of four fights at once on the Example place
   ([tutorial 69](69-a-place-to-fight.md)), with the game's units: **Waves** (a chief, a goblin coming in round 2, a
   shaman called in when the chief is hurt), **A sleeping camp**, **A parley** (pay the toll and the fight ends won,
   or fight) and **Two rooms** (a second room the party is walked into).

3. The fight opens on the encounter screen. **Where** shows the place as the game builds it, with what it has: its
   size, how many it seats, its named positions, and the units it places itself. **Pick a place…** fights it on one of
   your places or one of the game's battlefields instead. **Its version** picks one of the place's versions, or leaves
   it to chance as the game does.

   ![The encounter screen: where the fight is fought, the place drawn as the game builds it](images/t70-where.png)

## Who's here

4. Click **Who's here**, then **+ Add a unit…** and pick the Orc Warrior. It stands where the place names `enemy01`,
   or at the place's right when it names none. Click its words to pick it: its card opens.
5. Click a hex on the view of the place: the orc stands there now. **Where it stands** also offers the place's named
   positions, or **A point** you step across and up and down. Type `chief` as **Its name for steps**: steps and rules
   find it by that name.
6. Add a Goblin and pick **comes in round…**: it arrives as round 2 starts (or at once, when the other enemies are all
   gone). Add an Orc Shaman, pick **comes when a step brings it** and name it `helper`.

   Each unit says who plays it (**the AI plays it**, **the player plays it**, or **it stands still**), which side it
   fights on, and which way it faces. **just scenery** makes a unit that stands out of the fight: a villager, a
   statue that breathes.

7. Click **+ Add a sleeping group** and add a Goblin to it. Its units stand asleep while the party explores and wake
   together when the party comes near (its wake range, in hexes), steps on its area (**Paint its area on the place**,
   then click hexes), hurts one, or a step wakes it.

   ![Who's here: the units in words, one picked, the place with them drawn on it](images/t70-units.png)

## How it ends

8. Click **How it ends**, then **A unit beaten**. It names your chief: *The party wins when chief is beaten*. The
   game's own rule (**Every enemy beaten**) is kept first, so the party also wins by beating everyone and loses when it
   is beaten. **Lost when a round ends**, **It lasts rounds**, **Someone reaches a place**, **Lost when a unit falls**
   and **Decided by C#** are the other rules.

## What happens

9. Click **What happens**, then **When a round starts**: *When round 1 starts (once)*. Under it, click **Say**: *Say
   "Stand aside!" over the legend, 1.8 s*. Click the step's words to pick it: each of its arguments has a field (who says
   it, the words, how long), and the game's own binding says under it if something is wrong.
10. Click **When a unit is hurt**: *When chief drops below half health (once)*. Under it, click **Bring in**: *Bring in
    helper*. Add **Shake** too.

    The common steps are offered by what they do (**Move**, **Camera**, **Effect**, **Music**, **Wait**, **Dialog**,
    **Wake**, **Scenery**, **Spawn a piece**, **Win**, **Lose**); **In order** and **Together** hold steps of their
    own; **Any of the game's steps…** lists every step the game can play in a fight, each argument a typed field; **A
    C# step** runs a method of your mod's C#.

    To change something as the fight begins, use **When a round starts** (round 1): **When it starts** replaces the
    game's own opening, which raises the curtain and starts the fight.

    ![What happens: the events and their steps in words, a step picked with its fields](images/t70-steps.png)

## A dialog in the fight

11. Click **Dialogs**, then **+ New dialog**: `parley`, its first line said by the legend (`party.legend`, the fight's own name for it: every fight has `party`, `party.legend` and `party.1` to `party.4`). The dialog is drawn as a
    graph of lines and replies, as a quest's is ([tutorial 63](63-quests-of-your-own.md)). Pick the line, then **+ A
    reply**: *Never!*, closing the dialog. Under the reply's **Steps when it's picked**, a step plays once the dialog
    has closed.
12. Back in **What happens**, add **Dialog** under *When round 1 starts*: *Show the dialog parley*. The fight waits
    until it closes.

## Camera and music

13. Click **Camera and music**. **Pick the music…** lists the game's songs and your mod's tracks, each heard with ▶;
    **Silence** and **The game's own** are the other choices. **Fit to the walkable hexes** gives the camera a box it
    never shows beyond, and **A zoom range** keeps the game's zooms between a nearest and a widest. Walkable hexes the
    box leaves out of view are named.

## Check, play and save

14. On the right, **The game's checks** say what the game's loader finds as you change the fight. Click **Check it
    fully**: the game builds the place and plays the fight once under its AI, as its content check does.
15. Click **Play it headless**: the game's own fight code plays it three times (seeds 1 to 3), every side under the
    game's AI, and says how each ended and what played.
16. Click **Save**. The fight goes into `encounters/combat_bogAmbush.json` as the game reads it, its place into
    `assets/templates/combat_bogAmbush/board.json`, and your mod's `gameApi` becomes 3.32 (the content API fight music
    came in):

```json
{
	"id": "combat_bogAmbush",
	"battlefield": "combat_bogAmbush",
	"music": "krl_music_combat_forest_bossfight",
	"spawns": [
		{ "unit": "OrcWarrior", "position": [9.35, -2.83], "role": "chief" },
		{ "unit": "Goblin", "position": [9.35, -1.83], "round": 2 },
		{ "unit": "OrcShaman", "position": [9.35, -3.83], "held": true, "role": "helper" }
	],
	"rules": ["sideWipedOut", { "defeat": "chief" }],
	"events": [
		{ "on": "roundStart", "round": 1, "once": true, "steps": [
			{ "ShowComment": ["party.legend", { "loc": "C", "id": 1, "en": "Stand aside!" }, 1.8] },
			{ "ShowDialog": "parley" }
		] },
		{ "on": "healthBelow", "role": "chief", "fraction": 0.5, "once": true, "steps": [
			{ "SpawnUnits": "helper" },
			{ "ShakeCamera": 0.5 }
		] }
	]
}
```

## Try it in Mod Studio

**Try it in Mod Studio**, beside **Try it in the game**, plays the fight in Mod Studio's fight box
([tutorial 40](40-quick-fight.md)) as the game plays it, unsaved changes too: its place drawn live, its units, rules
and events, its cutscenes on the stage and said in What happened, you leading the party. No game is needed.

## Try it in the game

17. With the game connected, click **Try it in the game**: the fight is saved, and the game starts a test fight of it
    with the party Play it headless plays.
18. In **What happens**, pick a step and click **Try this step in the game**: the game plays that one step in the test
    fight on the player's turn, by its own binding, and the step's card says so, then says when it has played. A step
    the game can't play now is said in words (not a test fight, busy, a step it can't read); an older game says it
    needs updating.

## What's next

- [71. Fights in quests](71-fights-in-quests.md): a quest starting your fight, and fights over several rooms.
- The fight's C# scripts (**Advanced**, **+ A C# script for this fight…**) hear the fight start, each round and turn,
  units moving, hurt and dying: the game's `docs/modding/encounter-json.md`, C# scripts.
