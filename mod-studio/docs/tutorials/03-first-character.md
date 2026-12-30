# 3. Your first character

## What you'll make

**Proto Blade**, a sword-swinging hero of your Bog Raiders mod. You meet the **workbench**, the one screen where a
character is made: everything you change shows straight away on its stage. Proto Blade starts as a copy of one of the
game's heroes; the next tutorials give it its own art (the free Pixel Prototype hero that comes with Mod Studio), stats
and abilities.

In Mod Studio, **Tutorials** at the top, then **Your first character**, runs these steps as a guided tutorial.

## Before you start

- The Bog Raiders mod ([tutorial 2](02-first-mod.md)).

## Make Proto Blade

1. On Bog Raiders' page, press **New character**. At the top, **Start from a game hero or enemy** offers **Pick one**:
   a copy of one of the game's own characters to change ([tutorial 32](32-start-from-a-game-hero.md)), and under it
   **Examples…**: heroes and abilities that play at once, with free art (below). This tutorial starts from the form
   under them instead.
2. Type its **Name**: `Proto Blade`. (When another mod in your mods folder already has a Proto Blade, as the Pixel
   Prototype mod or an Example made in another mod does, Mod Studio numbers this one, **Proto Blade 2**, so the two
   never clash in the game: any name works for the tutorials.)
3. Under **Hero or enemy**, leave **Hero** picked. The line under it says what that means: a hero is played by the
   player and has three levels, and starts like Gerald, the game's first hero (his body, stats and basic attack), all
   yours to change.

   ![The New character dialog](images/t03-new-character.png)

4. Press **Make it**. The workbench opens.

## Start from an Example

Want something that plays at once, with art? Mod Studio ships small working Examples with free art: heroes from the
Pixel Prototype Player pack and effects from PVFX Foundry by Studio Deimos (CC0):

- On Bog Raiders' page, press **New character**, then **Examples…** (under **Pick one**; the gallery **Pick one** opens
  has it too, in its side panel: **Or an Example**).
- Pick a card: **Proto Blade** (a melee hero from one Aseprite file: Jade Edge, Cyclone Slash, Power Up and
  Earthshatter), **Proto Marksman** (a ranged hero from PNG frames: Quickdraw, Fan the Hammer, Power Up and Orbital
  Strike), **Proto Arcanist** (a magic hero from a sprite sheet: Arcane Bolt, Frost Nova, Phoenix Flare and Time Stop),
  **A buff**, **An area ability**, **A shot**, **An effect** or **A sound**. The side panel says what it makes in your
  mod.
- Type a name and press **Make it**. Its art is copied into your mod's `source/examples/` folder (read live from there,
  like your own art: open it in Aseprite or a paint program and the stage follows), and it opens on its screen: a hero
  on the workbench, saved, each ability with its own effects, ready for **Quick fight** at once
  ([tutorial 40](40-quick-fight.md)).

The rest of this tutorial makes Proto Blade from the plain form (the Example of the same name is a finished one to
compare with).

## Find your way round the workbench

![The workbench with Proto Blade, a hero not saved yet](images/t03-workbench.png)

5. **Across the top:** the back arrow, its name (type to change it), **Hero** or **Enemy**, the **Level** shown
   (**1**, **2**, **3**), a button saying how many things there are to look at, **Save** and **Send to game**. The line
   under it says whether it is saved: **Not saved yet: it will be saved as ProtoBlade**. That is its id, the name the
   game knows it by.
   - On the left of that line, **Guide me** walks the workbench one section at a time
     ([tutorial 32](32-start-from-a-game-hero.md)), and **Portraits, roster, story** opens its hero's page
     ([tutorial 31](31-hero-page.md)).
   - On the right, **Show in game** ([tutorial 42](42-show-and-try-in-game.md)), **Sounds**
     ([tutorial 36](36-sounds.md)) and **Words** ([tutorial 37](37-words-icons-and-languages.md)).
   - The first time, a card at the top of the stats offers **Guide me** too (the stats start under it until you
     answer). Press **No thanks** for now: this tutorial shows you round instead.
6. **In the middle, the stage:** Proto Blade on the left, an enemy opposite it (**Against Orc Warrior**), on the game's
   hex board. A label says what is playing: **Playing: Idle, looping**. The line under the stage explains each change
   you make. Above it, **Size guide**, **Try it** and **Quick fight** ([tutorial 40](40-quick-fight.md)).

   (In these pictures the game's characters and tiles are shown as stand-ins; in Mod Studio you see the game's own.)
7. **On the left, Body and animations:** where its look comes from (for now **The body of Gerald**), **Timing and
   points** ([tutorial 27](27-timing-and-points.md)) and the list of its animations.
8. **On the right, Stats:** its numbers at the level shown, with what each means in a fight.
9. **Along the bottom, Abilities:** its basic attack and the abilities a hero picks as it levels up.

## Try things on the stage

10. In the animation list, click **Walk**. It walks on the spot, and the label says **Playing: Walk, looping**.
    Click **Idle** to go back to standing.
11. Click a hex of the board. The enemy moves there, and the line under the stage says how far away from Proto Blade it
    is. To move anyone else, Proto Blade too, click them first: a ring shows round their feet and their name above them.
    Then click a free hex, or drag them there. A hex you can't go to (another unit or a rock on it) turns red and the
    line under the stage says why. **Esc**, or a click on them again, lets go.
12. Press **Try it**. Proto Blade uses its basic attack on the enemy nearest it (or on the one you picked), and the line
    under the stage says **What happened**: the damage, the armor and health before and after. If the enemy is too far
    away, it says so; move it nearer and press **Try it** again. A big body (wider than its hex, as the game's Bravebark
    is) starts with its enemy a hex further off, so neither covers the other; **Try it** then has it step up to the
    enemy first, as it would in a fight, and back after.
13. Over the top of the stage, **+ Enemy** and **+ Ally** add more units, the game's or your mods' (up to six a side,
    Proto Blade counted on its own); **+ Rock** adds a rock that blocks walks, pushes and shots. While a unit is picked,
    its name and side take the place of these buttons, with **Change side** and **Take off**. **Reset the stage** puts
    back Proto Blade against one enemy, and **Bigger stage** gives the stage the whole middle of the workbench
    (**Smaller stage** brings the other panels back). Mod Studio remembers the stage for each character and each ability
    (not in your mod), so it's as you left it when you open the character again.

## Look at what's left to do

14. Press the button with red words at the top, **5 things to look at**. A list opens: each line is something the game
    would trip over or that players would miss, and the blue button beside it fixes it, or takes you to where it's
    fixed. **Good to know** lists things that aren't wrong, only worth knowing.

    ![The list of things to look at for a new hero](images/t03-problems.png)

    A new hero has no abilities to pick at its levels yet; [tutorial 10](10-levels-and-abilities.md) gives it some.
    Its story is written on its own page, **Portraits, roster, story** ([tutorial 31](31-hero-page.md)).
15. Press **Close**. When nothing is left, the button says **Ready to play** in green.

## Fold what you don't need

16. Each panel's heading has **Hide**. Press it to fold the panel to one line (it then shows a short summary), and
    **Show** to open it again. Folding gives the stage more room.

## Save it

17. Press **Save**. The line under the top says **Proto Blade is saved**, and the button says **Saved** until you
    change something. Its files are now in your mod ([tutorial 12](12-saving.md) says which).
18. Press the back arrow. Bog Raiders' page lists Proto Blade under **Characters**. **Open** brings it back to the
    workbench.

    ![Bog Raiders' page with its characters](images/t12-mod-page.png)

    (This picture is from later on, with Proto Arcanist of [tutorial 5](05-art-aseprite.md), and Proto Marksman and
    Grub the Zombie of [tutorial 7](07-art-png-frames.md), beside it.)

## If something goes wrong

- **Make it does nothing:** the name is empty. Type one.
- **The things to look at say "the game already has a unit called ...":** its id clashes with one of the game's
  units. Change its name (a new character's id is made from its name).
- **The stage says it couldn't be shown:** Mod Studio's log (`mod-studio/output/run-studio.log` when started with
  `tools/run-studio.sh`) says why.
- **What happened says the enemy is out of reach:** drag the enemy next to Proto Blade (or click it, then the hex next
  to it).

## Where next

- Give Proto Blade a look: [a game unit's body](04-game-body-and-size.md), or your own art from
  [Aseprite](05-art-aseprite.md), [Krita](06-art-krita.md) or [PNG frames](07-art-png-frames.md).
- Its [stats](09-stats.md) and [abilities](10-levels-and-abilities.md).
- Or start the next one from a game hero: [tutorial 32](32-start-from-a-game-hero.md).
