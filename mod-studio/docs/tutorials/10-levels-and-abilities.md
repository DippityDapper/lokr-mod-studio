# 10. Levels, the basic attack and skill picks

## What you'll make

Proto Blade's three levels and its abilities: the basic attack it uses every turn, the ability it starts with, and the
abilities offered to the player as it levels up during a run. You try each one on the stage and read what it did.

## Before you start

- Proto Blade on the workbench ([tutorial 3](03-first-character.md)), ideally with its own look (tutorials
  [4](04-game-body-and-size.md) to [7](07-art-png-frames.md)).

## Its three levels

A hero has three levels. It starts a run at level 1 and grows stronger as it gains experience.

1. At the top of the workbench, press **Level** **2**. The stage's subtitle says **Hero, level 2**, and **Stats**
   shows **Level 2 numbers**: each level has its own stats ([tutorial 9](09-stats.md)), usually a little higher than
   the one before.

   ![Level 2 shown: its own numbers](images/t10-level-2.png)

   (This picture was taken after the steps below, so its ability cards are already filled.)

2. Change a stat here and it changes for level 2 only. Press **1** to go back to level 1.

## Its abilities

3. Look at **Abilities** along the bottom of the workbench:
   - **Basic attack**: what it does with an ordinary attack. A new hero starts with Gerald's, **Swing**.
   - **Level 1**: the ability it has from the start of a run.
   - **Level 2: 3 choices** and **Level 3: 3 choices**: when it reaches that level in a run, the player picks one of
     these.
   - **+ New ability**: makes a new ability of your own ([tutorial 13](13-first-ability.md)).

   Each card shows the ability's icon, its name, and what kind it is: **Melee** (up close), **Ranged**, **Area**,
   **Helps** (used on allies), **On itself** or **Always on**.

## Pick abilities

4. Click an empty card, **+ Pick one**, under **Level 2: 3 choices**. A list of every ability opens: the game's and
   your mods'.
5. Type part of a name into the search box, such as `shield`. Each line shows the ability's name, its id and its kind.

   ![Picking an ability for level 2, searched for "shield"](images/t10-pick-dialog.png)

6. Click one. It goes into the card.
7. Fill the other cards the same way. When every level has its abilities, the things to look at no longer mention
   them.

   ![Proto Blade's abilities, every card filled](images/t10-abilities.png)

## Try them on the stage

8. Click a filled card. The stage shows the ability's reach on the board, and Proto Blade uses it on the enemy. An
   ability that helps is used on one of the game's heroes, who stands beside it for it.

   ![An ability that helps, tried on a hero beside Proto Blade](images/t10-cast.png)

9. When it's done, the line under the stage says **What happened**: the damage dealt, armor and health before and
   after, effects put on, or that it missed. Click the card again for another try: hits vary a little each time.

   ![What happened, after the ability was tried](images/t10-happened.png)

10. Under the stage, buttons work on the card you clicked:
    - **Change**: opens the ability library, the game's abilities and your mods'. Pick one and press **Use it as it
      is** to put it on the card, or **Make a copy** to copy it into your mod and change it there
      ([tutorial 33](33-copy-a-game-ability.md)).
    - **Edit**: for an ability of your mod, opens it on the ability screen. For one of the game's, it starts a new
      ability of your own there, which takes the game ability's place on the card once you save it
      ([tutorial 13](13-first-ability.md)); to start from the game's own, use **Change** and **Make a copy**.
    - **Take out**: empties the card (not for the basic attack, which every character needs).
    - **Close**: back to the stage alone.

## When the enemy is out of reach

11. Click a hex far from Proto Blade to move the enemy there, then click **Swing**. Instead of attacking, the line says
    why not: **Orc Warrior is 4 hexes away and it reaches 1: drag Orc Warrior nearer (or click it, then a nearer hex).**

    ![The enemy out of Swing's reach](images/t10-out-of-reach.png)

12. Click the hex next to Proto Blade: the enemy moves there, and the next try reaches. (An ability that can't be used
    up close, such as a bow's, says the enemy is **too close** instead, and how far away it can be used: move the enemy
    further away.) With more enemies on the stage (**+ Enemy**), click one to pick it: the cards' abilities are then
    aimed at it.
13. An ability aimed at a hex rather than a unit (a blink, a leap, a dash, a blast put down on a hex) is aimed where you
    click instead: with its card picked, click a free hex, and the line says **aimed at that hex** and how far away it
    is; the enemy stays where it stands. Click the card again to use it there. A hex out of its reach, or one with a
    unit or a rock on it, is said with what to click instead. Click the enemy to aim at it again; with the basic attack
    or an ability aimed at a unit, a click on a free hex moves the enemy, as before.

## When its body lacks what an ability needs

The game's abilities were made for the game's bodies. Given to Proto Blade with its own art, one may ask its body for an
animation, a point or a moment it doesn't have: the Arcane Ray, made for the Arcane Mage, plays a **Special attack**,
leaves from a **RayPoint** and waits for its animation's **Hits** moment. Once the stage has drawn it, the workbench
says what it lacks, as the game plays it:

14. A card whose ability needs something its body lacks has a mark in place of its icon and says what in a few words:
    **Plays Attack** (its body has no animation of the name it asks for, so it plays the one the game stands in with),
    **No RayPoint point** or **No Hits moment**. Hover over the card for the whole of it.
15. Open the things to look at at the top. Each one says what happens in a fight, with its fixes as buttons:
    - **Arcane Ray plays the body's Attack for its Special attack**: **Choose what plays as Special attack** opens
      the game's **Special attack** in the body column with its **From** choices, to give one of your animations
      that name ([tutorial 8](08-animations.md)); **Draw a Special attack in your art** opens your art in its
      program; **Change or take out Arcane Ray** (or, for your own ability, **Pick an animation for ...**, on the
      ability screen).
    - **Arcane Ray's shot starts from its cast point instead: the body has no RayPoint point**: the game starts it
      from its cast point, else its chest, else its feet. **Add a RayPoint point** opens Timing and points with the
      point added in the middle of its figure: drag it where the ray should leave ([tutorial
      27](27-timing-and-points.md)). A part of a cast effect shown at a point it lacks shows at its feet.
    - **Arcane Ray: the Attack it plays never fires the Hits moment, so it never strikes ...**: what waits for that
      moment never comes (its shot and damage; a part of its cast effect never shows, or stays on until it ends; for
      the end moment, the fight waits for good). **Add the Hits moment** puts its marker on its middle frame on Timing
      ([tutorial 27](27-timing-and-points.md)); for a stand-in, give it an animation of its own first.

    A game body's points and timing can't be changed: give it your own art, or pick another ability.

## If something goes wrong

- **"the ability ... picked at level ... isn't one of the game or of this mod":** the ability was taken out of your mod
  or renamed. Press **Change** on its card and pick another.
- **"it works on itself, and trying abilities aimed at itself on the stage comes later":** abilities a character uses
  on itself can't be tried on the workbench's stage yet. Try them in a quick fight ([tutorial 40](40-quick-fight.md))
  or in the game ([tutorial 23](23-test-fights.md)).
- **Nothing happened:** the ability does something the stage can't show, or its target wasn't there. Read the line
  under the stage.

## Where next

- [Hero or enemy](11-hero-or-enemy.md).
- Make abilities of your own: [your first ability](13-first-ability.md), or [copy one of the
  game's](33-copy-a-game-ability.md).
- Try it in a fight right here: [a quick fight](40-quick-fight.md).
