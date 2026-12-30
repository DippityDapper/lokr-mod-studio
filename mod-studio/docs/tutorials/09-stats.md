# 9. Stats and what they mean

## What you'll make

Proto Blade's numbers: its health, armor, damage, how far it walks and more, at each of its levels. You don't need to
know the game's rules by heart: beside each number, Mod Studio says what it means in a fight, against the enemy it's
tried against, and compares it with the game's own heroes.

## Before you start

- Proto Blade on the workbench ([tutorial 3](03-first-character.md)).

## Read the Stats panel

1. Open Proto Blade on the workbench and look at **Stats** on the right. It says which level's numbers it shows (**Level
   1 numbers**): each level has its own ([tutorial 10](10-levels-and-abilities.md)).
2. Each stat has its number in a box you can type into (press Enter or click away to take it), **-** and **+** to
   change it a step, and a bar. On the bar, a light mark shows **Gerald**'s
   number and a green mark the **Average hero**'s, so you see at a glance whether it's tougher or weaker than the
   game's own heroes.
3. Under each stat, a line says what the number means in a fight against the enemy it's tried against (**Against
   Orc Warrior**, above the stage):
   - **Health**: how many of the enemy's hits it survives (**Survives 2 to 4 hits from Orc Warrior.**).
   - **Armor**: how much damage it soaks before its health (**Soaks 5 damage before its health.**).
   - **Damage**: how many of its hits defeat the enemy (**Defeats Orc Warrior in 3 to 5 hits.**).
   - **Move**: how far it walks in a turn (**Walks 2 hexes a turn.**).
   - **Ranged range**: how far a character that shoots can hit.

   "2 to 4" means it depends on the fight's luck: hits deal a little more or less each time.
4. Scroll the panel to see the stats below Damage.

## Change a stat and watch the stage

5. Press **+** beside **Damage** twice, from 4 to 6. The stage floats the damage it would deal over the enemy, and the
   line under the stage says it all in one sentence: **Damage 6 at level 1: Defeats Orc Warrior in 2 to 3 hits.
   Gerald has 4, an average hero 3.9.** Its Damage line changed from 3 to 5 hits to 2 to 3.

   ![Damage raised: the meaning, and Gerald and an average hero to compare](images/t09-stat-damage.png)

6. Press **+** beside **Move**, from 2 to 3. The stage lights up the hexes it can walk to in a turn, and its line says
   **Walks 3 hexes a turn.**

   ![Move raised: the hexes it can walk to](images/t09-walk-reach.png)

7. Click **Against Orc Warrior** above the stage and pick a tougher enemy. Every meaning line changes to that enemy.

## More stats

8. Press **More stats** at the bottom of the panel. The rest of its stats appear: **Action points**, **Action points
   an attack costs**, **Armor back each turn**, **Armor for passing a turn**, **Evasion**, **Spell power**,
   **Initiative bonus**, **Melee reach**, **Damage multiplier** and **Extra damage**. They keep the game's defaults
   unless you change them. Type any of them, negatives and decimals too (an initiative bonus of -2, an evasion of
   0.15).

   ![More stats](images/t09-more-stats.png)

9. Under them, **Other stats** lists the rest of its stats, and **+ Add a stat…** adds any stat the game's units use,
   or one of your own ([tutorial 45](45-unit-file.md)).
10. Press **Fewer stats** to hide them again. **Unit file…** beside it opens every other field of its unit file:
    its always-on states, tags, configs and more ([tutorial 45](45-unit-file.md)).

## Unusual numbers

If a number is far outside what the game's own characters have, the things to look at say so (for example "Health
at level 1 is 60, outside the 6 to 30 the game's own have") with a fix that sets it back into that range. Unusual
isn't wrong: a boss can be meant to be huge. Leave it if that's what you want.

## If something goes wrong

- **The meaning lines say "can't hurt" the enemy:** its damage is all soaked by its armor. Raise its damage, or try
  it against another enemy.
- **"falls to the first hit":** its health is lower than one of the enemy's hits.
- **A stat change doesn't seem to show:** it's for the level shown. Check the **Level** buttons at the top.

## Where next

- [Levels, the basic attack and skill picks](10-levels-and-abilities.md).
- [The unit file: every field](45-unit-file.md).
