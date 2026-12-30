# 45. The unit file: every field

## What it's for

The workbench shows what most characters need: the body, the stats, the abilities. A character's unit file holds more:
the states it starts every fight with (it can't be targeted, it can't be moved, ...), its tags, the attack type the
hero screens show, the figure that stands for the party on the map, configs abilities read, a skill pool, and any
field a modder wrote by hand. **Unit file…** shows every one of them for the level you're on, each in plain words with
the file's own key beside it, and the whole file as JSON when you want to type it yourself.

## Before you start

- Proto Blade on the workbench ([tutorial 3](03-first-character.md)). Any character works: an enemy, or one imported
  from an older mod ([tutorial 44](44-import-older-mods.md)).

## Type a stat, and every other stat

1. On the **Stats** panel, each stat has a box with its number beside **-** and **+**. Click the box, type a number
   and press Enter (or click away). Negatives and decimals are fine where the game uses them: an **Initiative bonus**
   of -2 makes it act later, an **Evasion** of 0.15 dodges more often. Health, armor, move, range, action points and
   melee reach can't go below 0.
2. Press **More stats**. Under the ten, **Other stats** lists every other stat Proto Blade has at this level. **+ Add a
   stat…** offers every stat the game's units set, the most used first (**rangedAttackMinRange**, the closest a ranged
   attack can be used, is set by 75 of them), with how many use it. Type a name of your own for a stat only your
   abilities read. **Take off** removes a stat from this level: it then shows what it inherits.

   ![More stats with a stat added](images/t45-stats.png)

## Open the unit file

3. Press **Unit file…** at the bottom of the **Stats** panel. The page shows the level you were on; the **Level**
   buttons at the top switch, as on the workbench. The line under the top says which unit this level is and what it
   inherits from: a level states only what changes, the rest comes from the level before it (or, for the first, from
   the game's **Hero** or **Base**).

   ![The unit file's fields](images/t45-fields.png)

4. Each card is one field, its plain name in bold and the file's key small beside it, with what the game does with it:
   - **Always-on states** (`states`): what it starts every fight with. Each one says what it does and where it comes
     from (**its own**, **from level 1**, **from the game's Hero**). **+ Add a state…** offers the game's states, the
     ones you'd give a unit first; type a name of your own for a state only your abilities look for. **Turn off** on
     one it inherits writes -1 for this level, the game's way of turning an inherited state off.
   - **Tags** (`cinematicTags`): names the game's quests, dialogs, encounter scripts and rules find it by, such as
     **Legend**, a class (**ct_might**) or **UPGRADES_mighty** for the camp's mighty upgrades. A level adds to the tags
     it inherits, so an inherited tag is taken off at the level that gives it.
   - **Look and class**: **Attack type** (the damage icon on the hero screens), **Figure on the map**, **Unit icon**,
     **Background** and **Unit class**. The box holds this level's own value; its hint shows what it inherits.
     **Pick…** offers the values the game's units use; **Clear** inherits again.
   - **Configs** (`configs`): text values by name that abilities read with `unitConfigString(%UNIT, #name)`.
   - **Skill pool** (`skillPool`): a pool of abilities. A unit with a pool but no level picks of its own gets the
     first as a skill and the next two as its level 2 and 3 picks; the card under it says when a pool is too short.
     The workbench shows a hero built so with those picks (and the skill among what it always has), as the game will
     play it; saved as they are, the pool is kept, and once you change a pick they are saved as picks of its own.
   - **What the game will make of it**: everything the game's reading of this level would warn about.

   Each change is one step of **Undo**, here and on the workbench, and is saved with **Save** as any other.

## The whole file as JSON

5. Press **As JSON**. The level's unit is shown as its file will hold it once saved, in a code box: every field,
   the ones the workbench models (its body, basic attack, skills, stats) too.

   ![The level's unit as JSON](images/t45-json.png)

6. Rest the pointer on a line: a note says what its key does (a stat, a state, a config, a level's picks).
7. Type a change, then click away: it is taken as one change, and **Undo** takes it back. A key the game doesn't read
   (a typo like `unitonmap`, or a note of your own) is kept, and marked on its line with the key it likely meant;
   what would stop the file loading (tags written as a list, a stat that isn't a number) is marked in red. The unique
   id stays as the workbench keeps it.

## If something goes wrong

- **"nothing in the game knows the state ...":** a state of your own. That's fine if your abilities look for it
  (`isOnState`); otherwise check its spelling against the picker.
- **"no unit of the game has the stat ...":** a stat of your own, or a typo; the note names the closest stats.
- **An inherited tag can't be taken off:** take it off at the level (or the unit) it comes from.
- **The JSON isn't taken:** the line under the box says why; nothing is changed until it reads.

## Where next

- [Stats and what they mean](09-stats.md).
- [Saving, checks and leaving](12-saving.md).
