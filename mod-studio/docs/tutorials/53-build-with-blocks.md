# 53. Build with blocks

## What you'll make

The ability screen has three views of one ability: the **sentence**, **Advanced**, and **Flow**, which shows the ability
as blocks, the way Scratch does. In this tutorial you build an ability from nothing in the flow view, by dragging
blocks:

- a **strike**: a Hit block with Add damage to the hit inside it;
- a **shot**: Fire a projectile, a lane for when it lands, and a hit in that lane;
- a **for each with an if**: For each unit in an area, with an If inside it;

then change values on the blocks, move, copy and delete blocks, and step through a cast one block at a time.

Everything you do here writes the same ability file as the other views. Switch to the sentence or Advanced at any time:
they show your blocks, and the game reads the file as it reads its own abilities.

## Before you start

- A mod with a character to try abilities with ([tutorial 13](13-first-ability.md) made one: Proto Blade).
- The ability screen open ([tutorial 13](13-first-ability.md), steps 1 to 3).

The in-program tutorial **Build with blocks** (Tutorials menu, Abilities) walks through the same steps.

## The flow view

1. Click **Flow** beside **Sentence** and **Advanced**. The screen remembers the view you pick: the next ability you
   open shows its blocks too (a new ability still starts in the sentence, where you pick its kind).
2. What you see, left to right:
   - **Blocks**, the palette: every action the game has, grouped by kind (Hits and healing, Statuses, Moving, Shots,
     Flow, Looks and sounds, Summons, C#, More). Type in its search to find one by name or by what it does. Rest the
     pointer on a block to read what it does. **«** hides the palette when you want more room.
   - **The canvas**: one **lane** for each event, its **hat** on top saying when it runs ("When it strikes"), its blocks
     stacked under it in the order they run. A block that holds others (a Hit, an If, a For each) is C-shaped, its
     blocks inside its mouth.
   - Over the canvas: **Play**, **Step**, the zoom, **Show all**, **Its settings** and the problems chip.

   ![A new strike in the flow view](images/t53-flow.png)

   (In these pictures the game's characters and tiles are shown as stand-ins; in Mod Studio you see the game's own.)
3. Move around by dragging the dark background or turning the mouse wheel (Shift: sideways). Hold Ctrl and turn the
   wheel to zoom.

## A strike, from nothing

A new ability starts as a strike. Take its blocks away first, so you start from an empty lane:

4. Drag the **Hit** block in **When it strikes** off the canvas, onto the palette. The palette turns red and says **Let
   go to delete it**: let go. The Hit and the blocks inside it are gone. (Ctrl+Z brings them back.)
5. In the palette, under **Hits and healing**, find **Hit**. Drag it into the lane under **When it strikes**: a line
   shows where it will go, and the label beside the pointer says it in words ("first in When it strikes"). Let go.

   ![Hit dragged into the empty lane](images/t53-drag.png)

6. The Hit has two mouths: **First (its damage)** and **When it lands**. Drag **Add damage to the hit** (also under Hits
   and healing) into **First (its damage)**.
7. Click **Play**. The stage plays the strike and each block lights up as it runs: an outline while it runs, a check
   when it ran, "×3" when it ran three times. A block that never ran is dimmed.

   ![The strike played, each block that ran checked](images/t53-played.png)

A click on a palette block adds it without dragging: after the block you picked, or last in the lane you picked.

## Values on the blocks

8. A block's key values are **chips** on it, such as **Damage: 1**. Click one:
   - a number opens a box to type it in; Enter takes it;
   - a formula opens a formula box, with what it comes to for your character under it as you type
     ("= 9 for Proto Blade");
   - a unit, a status, an effect, a projectile, a sound or an animation opens its picker;
   - a choice (a damage type) shows its choices.
9. When a chip reads one of the ability's own values (a strike made in the sentence reads its damage as a value of its
   own), the box says so: changing it changes that value, so the sentence still says the strike with the new number.
10. Everything else about a block is in the panel: click the block itself and Advanced's panel of it opens beside the
    canvas. **Close** on the panel gives its room back to the lanes. **All its settings…** in a chip's box does the
    same.

## A shot, with a lane for where it lands

11. Under **Shots**, drag **Fire a projectile** into **When it strikes**, above the Hit.
12. Drag the Hit off the canvas onto the palette: this ability will hit where its shot lands instead.
13. Click **+ When…** after the lanes and pick **When its projectile hits**. It becomes a lane of its own, and the
    shot's block gets a tag, **Lands: When its projectile hits**: click it to go there. The new lane's hat has a tag
    back.
14. Drag a **Hit** into the new lane and **Add damage to the hit** into its first mouth, as in steps 5 and 6.
15. Click **Play**: the projectile flies, and the landing lane's blocks light when it lands.

    ![A shot, and a lane for where it lands](images/t53-shot.png)

## A for each with an if inside

16. Under **Flow**, drag **For each unit in an area** into **When it strikes**, last.
17. Drag **If** into its mouth. The If has two mouths of its own, **If it holds** and **Otherwise**: blocks in the first
    run when its condition holds, those in the second when it doesn't. Click the If to write its condition in the
    panel, or click its chips.
18. Blocks nest as deep as you need: an If inside a For each inside a Hit's landing.

## Moving, folding, copying, deleting

19. **Move** a block by dragging it: up or down its lane, into another lane, or into a mouth. A block that holds others
    carries them with it (the label says "with 2 blocks inside"). A block never goes inside itself.
20. **Fold** a lane or a C-shaped block with the arrow on it: it shows how many blocks it holds and takes less room.
21. **Copy and paste**: click a block and press **Ctrl+C**; click another block and press **Ctrl+V**: the copy goes
    after it. Click a lane's hat (or a mouth's name) instead to copy its whole stack, or to paste last in it. It pastes
    into another ability too: open it, pick where, Ctrl+V. A right click on a block has the same (Copy, Paste after,
    Duplicate, Switch off, Fold, Delete); a right click on a hat has Copy its blocks, Paste here, Fold and Remove this
    lane.
22. **Delete** a block by dragging it off the canvas, or by clicking it and pressing **Delete**.
23. **Ctrl+Z** takes any change back (the screen's **Undo** too), **Ctrl+Y** does it again: one history for all three
    views.

## Step through a cast

24. Click **Step**. The stage plays up to the first block and waits there, showing what it does; the block is lit and
    the line over the canvas says which block it is and when it runs ("Step 1 of 3: Fire a projectile, at 0.28 s").

    ![The first step of a cast](images/t53-step.png)

25. Click **Step** again for the next block. Blocks that run on the turns after the cast (a status's turns) come last;
    the stage then plays to its end. Past the last block, Step starts again. **Play** plays it all.

## Problems

26. The chip over the canvas says how many problems the game would find (or that there are none). Click it for the list;
    click a problem to go to its block. A block with a problem has a **!** on it: rest the pointer on it to read the
    problem. Your own C# actions' compile results show there too ([tutorial 46](46-your-own-csharp-action.md);
    **Add a C# action…** is first in the palette's **C#** group).

## One ability, three views

27. Click **Sentence**: when what you built fits one of its kinds, the sentence says it; otherwise it says the ability
    does more than a sentence can, and Advanced has it all. Click **Advanced** to see the same ability as a tree.
28. Click **Save**. The ability is written into your mod as one file, the same whichever view you made it in. The flow
    view saves nothing of its own: the lanes are laid out afresh each time.

## What's next

- [Tutorial 34](34-advanced-ability-editor.md): the Advanced view, every part of an ability.
- [Tutorial 50](50-more-sentence-kinds.md): the kinds the sentence can say.
- [Tutorial 46](46-your-own-csharp-action.md): an action of your own in C#.
