# 69. A place to fight

## What you'll make

A fight is fought on a **battlefield**: its ground, its hexes, where the party stands, its enemies, props and scenery.
In Mod Studio it's a **place to fight**. You'll make one of your own from nothing, paint where units can walk, add an
enemy and move it, give the place your own ground, a prop and an animated lantern, check it with the game and save it.

Mod Studio draws the place with the game's own builder, live on the board: what you see is what the fight will show.
The checks are the game's too.

## Before you start

- A mod of your own ([tutorial 2](02-first-mod.md)).
- Art for the ground, a prop and a piece of scenery. The tutorials' own is in `art/battlefields/`: `dusty-ground.png`
  (the ground), `standing-stone.png` (a prop), `lantern/` (a lantern on a post, four PNG frames) and `leaves.png` (for
  an edge). In Mod Studio, **Tutorials**, **A place to fight** walks you through these steps in the program.

## A new place

1. On your mod's page click **Adventures**. Under **Fights**, **Places to fight**, click **New place…**.
2. Give it a name: fights and quests name it by this (the game's own start with `combat_`, as `combat_stoneHollow`).
3. Pick how it starts:
   - **Empty**: plain ground of its own, 12 by 8 hexes, every one walkable, the party's four places on its left and
     nothing else.
   - **A copy of a game battlefield**: the game's battlefield as it is (its art, props, hexes, spawns and named
     positions), read from your copy of the game, all yours to change.
   - **On a game battlefield's art**: its look kept (its art, props and positions); its hexes copied for you to paint;
     the party's places kept; the enemies yours to add.
   - **An Example**: Stone Hollow, saved at once, drawn for Mod Studio: dusty ground, a wall of blocked hexes, a
     standing stone, a lantern whose light breathes, edges of hanging leaves, a named position (`gate`) and hex sets
     (`plate` and `door`) for a fight's C#.
4. Pick **Empty** and click **Make it**. The place opens on the battlefield screen, not saved yet.

   ![New place to fight: its name and how it starts](images/t69-new.png)

## Replace a game battlefield

With **A copy of a game battlefield** (or **On a game battlefield's art**) picked, turn **Replaces the game's …** on:
the place keeps the game's name, so every fight on it is fought on yours. Keep the party's places and the names fights
use (variants, positions).

## Where units can walk

5. The board shows the place's hexes as the fight lays them out. Click **Paint: blocked** above the board, then click
   or drag over hexes: nobody stands on them or walks through them. **Paint: can walk** paints them back. A stroke is
   one step of **Undo**; Escape (or **Pick and drag**) goes back to picking things.
6. **Hex sets**, under **Hexes** beside the board, name hexes for the fight's C# scripts: a plate, a door. **+ Hex set**
   makes one and paints into it; a click on a hex already in it takes it out.

## The party and the enemies

7. The green dots are the party's places, numbered; the gold one is the legend's. Click **+ Enemy** and pick a unit:
   it stands on a free hex in the middle of the board, facing left. Its card beside the board changes its unit and the
   way it faces; **+ Party place** adds a place for one more hero.
8. Drag the enemy, or a party place: it snaps to the nearest hex's centre (hold Ctrl to place it freely). A drag is
   one step of Undo. A place's enemies come with it; a fight can add its own as well.
9. **+ Position** adds a **named position**: a place the fight's steps and scripts name (walk to it, spawn at it, look
   at it). Drag it where it goes and name it on its card. A copy of a game battlefield has the game's positions too.

   ![Hexes painted blocked, the party's places and an enemy on an Empty place](images/t69-paint.png)

## Your ground, a prop and scenery

10. Under **Ground** beside the board, click **Your picture…** and pick `dusty-ground.png`: it covers the ground under
    the hexes, at 100 pixels a unit. **A game battlefield's art…** builds the place on a game battlefield instead;
    **Ground of its own** goes back. A place of its own sets its size here, in hexes across and down.
11. Click **+ Prop picture** and pick `standing-stone.png`: a prop stands among the units, in depth by where it stands,
    its feet at the bottom middle of its picture, and fades when a unit stands behind it. **+ Game prop** adds one of
    the game's trees, rocks or tents. A game battlefield's props are many, so they're only drawn: **Move props** makes
    them handles to pick and drag.
12. Click **+ Picture** and pick the `lantern/` folder (in the system's picker, **Pick a folder instead**): a piece of
    scenery, as maps have ([tutorial 64](64-scenery-on-your-map.md)), playing as it will in the fight. Its card says
    where it is drawn: **on the ground** (over the floor, under the units), **among the units** or **over
    everything**. A battlefield's pieces take no clicks: in a fight a click picks a hex. The fight's steps show, hide and
    switch them by their names.

    ![The dusty ground, a standing stone and the lantern with its card](images/t69-own.png)

## Edges and versions

- **Edges**: pieces along the top and bottom of the view that drift as the camera moves, one at each end of an edge
  (leaves hanging from the top, reeds along the bottom). **Its own** gives the place edges of its own; **Picture…** on an
  edge's end picks one. **None at all** has none; a copy of a game battlefield keeps the game's unless you change them.
  The board shows them in their corners.
- **Versions**: a fight on the place picks one version at random, or the one its fight names. **+ Version** copies the
  one shown; each has its own party places, enemies and props.

## Walk around it

**Walk around it** puts Gerald alone on your place in Mod Studio's fight box ([tutorial 40](40-quick-fight.md)), built
by the game's code as the place is now (unsaved changes too), with nothing ending the fight: walk its hexes and watch its
scenery play.

## The game's checks, and Save

13. **Checks**, at the bottom of the column, says what the game's own builder finds: a prop the game hasn't, a picture
    that isn't there, a board it can't make. It finds nothing when the place builds as the game builds it.
14. Click **Save**. The place goes into your mod as `assets/templates/<its name>/board.json`, your pictures beside it,
    as the game reads them; the mod's `gameApi` is raised when the place uses scenery or edges. Unsaved changes are kept
    while Mod Studio runs: the place's card on the Adventures page says so.

    ![Edges of its own and the game's checks](images/t69-edges.png)

## What's next

A place is fought on by a fight (an encounter): who's there, how it ends, what happens. A fight picks its place by its
name, and a quest lists the fights it plays.
