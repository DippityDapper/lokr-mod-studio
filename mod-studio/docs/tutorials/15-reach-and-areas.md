# 15. Reach and areas

## What you'll make

Fire Slash able to reach an enemy further away, then turned for a moment into an **area blast** to see areas: circles,
lines and cones. On the way you aim at different enemies on the stage, and use a check's fix when one is out of
reach.

## Before you start

- Fire Slash on the ability screen, tried by Proto Blade ([tutorial 14](14-kinds-and-targets.md), Before you start).

Tutorial 13 already set some of what this tutorial looks at. Each step here says what to pick; if Fire Slash already
has it, just read along. The pictures were taken partway through, so the sentence in them may not match yours
exactly.

## How far it reaches

1. Click **up close** in the sentence: **How far it reaches**. The choices: **up close** (the hexes next to the user),
   **up to 2 hexes away** ... **up to 6 hexes away**, and **within attack range** (as far as the user's own attack
   reaches). Under them, **or type:** takes any reach in hexes, from 1 to 20: type it and press Enter.

   ![How far it reaches](images/t15-reach-choices.png)

2. Leave it at **up close** for now and close the list with its **✖**.

On the stage, the hexes it reaches are lit grey: the legend under the stage calls them **Proto Blade's
reach**.

## Aim on the board

3. Click enemy **1** on the stage, next to Proto Blade. The ability is aimed there: its hex is marked as **What it's
   aimed at**, and **What happened** says **Aimed at Orc Warrior 1, 1 hex away.**
4. Click enemy **3**, further away below. It's out of reach: the stage marks its hex in red with a cross (**Out of
   reach**), **What happened** says **Orc Warrior 3 is 4 hexes away, out of reach.**, and the **Checks** offer a fix.

   ![Aimed at an enemy out of reach, with the check's fix](images/t15-out-of-reach.png)

5. Press the fix, **Make it reach up to 4 hexes away**. The sentence now says **up to 4 hexes away**, and Proto Blade
   reaches enemy 3.

   ![The reach fixed: Proto Blade reaches the far enemy](images/t15-reach-fixed.png)

6. You can also click an empty hex: for a dash it's where to run; for an area blast it's where the area goes. Every
   grey hex can be aimed at, out to the last ring of the reach (up to 4 hexes away means 4 along a row too), as in the
   game. A dash needs an empty hex, so on a unit or a rock **What happened** says it's in reach but something stands
   there.

## Areas

An area is the hexes an ability hits all at once. Only some kinds have one: an **Area blast**, and a **Heal** or
**Give a status** used on everyone in an area.

7. Click **strikes** and pick **Area blast**. The sentence gains an area: **blasts a circle of radius 1 up to 4 hexes
   away, dealing ... to every enemy in it**.
8. Click enemy **2**. The hexes the blast would hit turn red (**What it hits**), and **Play it** (**Play again** once it
   has played) hits every enemy in them.

   ![An area blast: its area in red](images/t15-blast.png)

9. Click **a circle of radius 1**: **The area it covers**. The choices:
   - **a circle of radius 1**, **2** or **3**: the aimed hex and the hexes round it;
   - **a circle of radius 1 around itself** (or **2**): round the user, with no aiming;
   - **a line 3 hexes long** (4, 5): a straight line from the user toward where it's aimed;
   - **a cone 2 hexes deep** (and deeper): widening from the user toward where it's aimed.

   Under the choices, **or type:** takes the area's size of your own (a circle's or a cone's hexes from the middle, a
   line's length, up to 20), and for a line its width in hexes, for a cone its angle in degrees (1 to 360).

   ![The area it covers](images/t15-area-choices.png)

10. Try a line and a cone, and aim them at different enemies to see which hexes they cover.
11. When you're done, click **blasts** and pick **Strike** to make it Fire Slash again (its reach of 4 hexes stays).
    Pick **up close** in its reach if you'd rather keep it a melee strike.

## If something goes wrong

- **"nothing is ever in its reach":** its reach is 0, or its shortest reach is longer than its longest. Pick another
  reach.
- **"... is too close for ... to use it on":** the ability has a shortest reach (it can't be used up close). Aim
  further away, or press its fix, **Let it be used up close**.
- **The area doesn't show:** aim at a hex first; the area goes where it's aimed (unless it's "around itself").

## Where next

- [Amounts and damage types](16-amounts-and-damage.md).
