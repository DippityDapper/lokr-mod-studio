# 62. Map buffs

## What you'll make

A **map buff** is a lasting state a hero carries on an adventure's map, shown on the hero bar: the game's four are
**invigorated** and **exhausted** (energy) and **blessed** and **cursed** (luck). Quests give them as rewards, and in a
fight one plays through an ability's modifier that names it. You'll make **Bog stench**, a bad luck buff with an icon
of your own, see which quests would give it, give it to a hero in the running game, and change one of the game's
buffs.

Mod Studio reads your buff with the game's own reading code (its JSON reader, its map buff parser and the table the
game gives buffs by), so what its checks say is what the game does.

## Before you start

- A mod ([tutorial 2](02-first-mod.md)).
- For the last part, the game connected to Mod Studio ([tutorial 21](21-link-to-the-game.md)).

## A new map buff

1. On your mod's page, click **Adventures**. The last card is **Map buffs**. Click **New map buff…**.
2. Type the name, `Bog stench`; its id, `bogStench`, is made from it. Quests give a buff by its id, and it names
   its file, `mapmodifiers/bogStench.json`. The game's own ids and the name of the game's buff file are refused.
3. Keep **Empty** (or start from **A copy of** one of the game's four: its category, level, icon and events) and
   click **Make it**.

The map buff screen opens. Nothing is saved until you click **Save**; leaving the screen keeps your changes, and the
buff's card on the Adventures page says so. Every change is one step of **Undo** (Ctrl+Z; **Redo**, Ctrl+Y).

## Its name, what it changes, its icon

- **This map buff**: its name and description, shown in its tooltip on the hero bar and in the rewards that give
  it. The game reads them as `MAPBUFF_bogStench_NAME` and `MAPBUFF_bogStench_DESCRIPTION`; **Writing in** writes
  them in another language ([tutorial 52](52-languages-recruits-and-replaced-sounds.md)).
- **What it changes**: its category, **Energy** or **Luck** (the game's two, which the hero bar shows), or **One of
  its own…**; and its level, `-1` for a bad buff and `1` for a good one, as the game's are. A hero carries one buff of
  a category at a time. Pick **Luck** and press **−** twice for level `-1`.
- **Visible** is kept as the game's files have it: the game reads it, but nothing in the game hides a buff by it yet.
- **Its icon**: **The game's icons…** picks one of the game's buff icons, **My own picture…** reads a PNG, Aseprite,
  Krita or Photoshop file (its first frame, made 64 pixels square as the game's are), and **The plain icon** draws
  the game's plain one. Your own picture is saved as `art/mapbuffs/mapbuff_bogStench.png`, where the game finds it by
  its name.

## When it acts, who uses it

- **When it acts**: a buff's events are C# hooks the game runs for a buff a hero carries. Mod Studio shows them as
  the file has them, with no editor; **Your mod's C#** opens your mod's C# ([tutorial 46](46-your-own-csharp-action.md)).
- **Who uses it**: the quests whose rewards give it, those that move its category up or down, and the ability
  modifiers that play it in a fight. A quest's reward gives a buff as `applyModifier` with its id as the `archetype`,
  or with a category and a level. For **Luck** at `-1` the game gives its own **cursed**, so **Checks** notes that a
  quest gives Bog stench by its id:

```json
{ "type": "applyModifier", "archetype": "bogStench", "duration": 3, "targets": { "party": true } }
```

- In a fight a buff changes something only when an ability's modifier names it as its **MapMapping** (as the game's
  `blessed_from_map_modifier` names `blessed`); without one it is only shown on the map.

## Check and save

4. **Checks** says in the game's own words what would go wrong: a file the game's strict JSON reader refuses, an id
   another file has already, an event naming a C# hook the game doesn't have (each of these stops the game loading
   its map buffs, so no run could start), a category the hero bar doesn't show, level 0, an icon no picture is
   called, a missing name.
5. Click **Save**. Mod Studio writes `mapmodifiers/bogStench.json` in the game's shape, its icon and its texts in
   `strings/en.json`:

```json
{
	"bogStench": {
		"category": "luckMod",
		"level": -1,
		"icon": "mapbuff_bogStench"
	}
}
```

## Try it in the game

The game reads map buffs as a run starts. Save, start a new run in the game (or Play an adventure from Mod Studio),
then on the buff's screen set **Steps** and click **Give it**: the game's developer menu's own **Give a map
modifier** gives the buff to the hero it acts on, and Mod Studio says the game's answer. A game that hasn't read your
buff yet says so: start a new run and give it again.

## Change a game buff

On the Adventures page, **Change a game buff…** opens one of the game's four the same way. Give `blessed` another
icon, and Mod Studio saves only what differs, in `mapmodifiers/basicMapModifiers.patch.json` (a change of another of
the game's buffs goes into the same file):

```json
{
	"blessed": {
		"icon": "mapbuff_blessed"
	}
}
```

Taking your mod away gives the game's buff back whole.
