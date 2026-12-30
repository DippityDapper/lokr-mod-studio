# 11. Hero or enemy

## What you'll make

A look at what changes between a **hero**, played by the player, and an **enemy**, moved by the game's AI, using Grub
the Zombie as the enemy. You also choose who your character is tried against on the stage.

## Before you start

- Proto Blade, a hero ([tutorial 3](03-first-character.md)), and Grub the Zombie, an enemy
  ([tutorial 7](07-art-png-frames.md)).

## Hero or enemy?

| | A hero | An enemy |
|---|---|---|
| Who moves it | the player | the game's AI |
| Starts like | Gerald, the game's first hero | an orc warrior |
| Tried on the stage against | an orc warrior | Gerald |
| Abilities | a basic attack, the level 1 ability, and choices at levels 2 and 3 | a basic attack, abilities its AI uses, and how it moves |
| Extra things to look at | its place on the hero roster (so players can pick it), its portraits, its story | |

1. You choose when you make the character: the **New character** dialog has **Hero** and **Enemy**.

   ![New character: Enemy picked](images/t11-new-enemy.png)

2. You can change your mind later: the workbench's top row has **Hero** and **Enemy** too. Switching keeps the name,
   body and stats, and changes what the abilities strip offers (a hero always has three levels).

## An enemy on the workbench

3. Open Grub the Zombie. The stage subtitle says **Enemy, level 1**, and he's tried against Gerald (**Against
   Gerald**).
4. Look at **Abilities**:
   - **Basic attack**: as for a hero.
   - **Its abilities, used by its AI**: the abilities the game's AI may use for him in a fight. **+ Pick one** adds
     one.
   - **How it moves**: each click on the card moves on to the next way the AI can move him: **Walks toward an enemy it
     can't reach yet**, **Walks to the nearest enemy**, **Keeps its distance** (good for archers and casters), **Stays
     where it is**. (**Its own way** shows when his files name another move skill.)
   - **How it fights**, beside them: how the AI moves him and uses each of his abilities, and watching it think
     ([tutorial 35](35-how-enemies-fight.md)).

   ![Grub, an enemy: his abilities used by the AI and how he moves](images/t11-enemy.png)

5. Press **Try it**: Grub attacks the hero and the line under the stage says what happened.

## Who it's tried against

The unit opposite your character on the stage is the one its tries are aimed at, and the one the stats' meaning
lines talk about ("Survives 2 to 4 hits from ...").

6. Press **Against Orc Warrior** (for Proto Blade) above the stage. **Try it against** opens: every unit of the game and
   of your mods, with a search box.

   ![Try it against: picking the unit opposite Proto Blade](images/t11-opponent-picker.png)

7. Pick a tougher enemy, a boss for example. The stage puts it opposite Proto Blade, and every meaning line now talks
   about it. Pick a weak one to check that Proto Blade isn't too strong.

## If something goes wrong

- **"it isn't on the hero roster, so players can't pick it":** a hero must be on the roster to be picked in the game.
  Press its fix in the things to look at.
- **"it is locked with no achievement to unlock it, so no one can ever pick it":** press its fix to unlock it, or
  name the achievement that unlocks it.
- **An enemy doesn't show in fights:** enemies take part in fights that name them, in an encounter. Try him in a quick
  fight in Mod Studio (**Change the fight**, then add him as an enemy: [tutorial 40](40-quick-fight.md)), or in a
  test fight in the game ([tutorial 23](23-test-fights.md)); making encounters in Mod Studio comes later.
- **"enemies will never use ...":** one of his abilities has no AI. Press its fix, or give it one in **How it fights**
  ([tutorial 35](35-how-enemies-fight.md)).

## Where next

- [Saving, checks and leaving](12-saving.md).
- A hero's portraits, roster place and story: [a hero's page](31-hero-page.md). How an enemy fights:
  [tutorial 35](35-how-enemies-fight.md).
