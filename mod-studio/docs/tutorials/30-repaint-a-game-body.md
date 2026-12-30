# 30. Repaint a game body

## What you'll make

**Bog Orc**, a new enemy of Bog Raiders: the game's Orc Warrior with its parts painted over by you, in one layered
Aseprite or Krita file. It keeps every animation of the game's unit, and each time you save the paint file, the stage
shows your paint moving with it. It's the quickest way to a new look without drawing every frame.

In Mod Studio, **Tutorials** at the top, then **Repaint a game body**, runs these steps as a guided tutorial.

## Before you start

- The Bog Raiders mod ([tutorial 2](02-first-mod.md)) and the workbench ([tutorial 3](03-first-character.md)).
- Aseprite or Krita, to paint.

## Make Bog Orc

1. On Bog Raiders' page, press **New character**. Type the **Name** `Bog Orc`, press **Enemy** under **Hero or enemy**,
   and press **Make it**. The workbench opens: an enemy starts like an orc warrior.
2. Under **Body and animations**, press **Change**. **Where its body comes from** offers three choices: **A game
   unit's body**, **Repaint a game body** and **My own art**.

   ![Where its body comes from: three choices](images/t30-body-choice.png)

   (In these pictures the game's characters and tiles are stand-ins; in Mod Studio you see the game's own.)
3. Press **Repaint a game body**. **Whose body to repaint** lists the game's units. Type `orc` in the search box at its
   top, and click **Orc Warrior**.

## Choose where you paint

4. **Repaint a game body** opens and says what happens: Mod Studio makes one file in `source/repaint` in your mod, from
   your own game, with a layer for each part of Orc Warrior where it stands in its standing pose.
5. Read the line under it: **That file holds the game's art, so keep it to yourself: sharing it shares the game's
   pictures. Your mod carries only the parts you paint, each as its whole layer: paint a part over completely, so
   none of the game's picture is left in it.**

   ![Repaint a game body: Aseprite or Krita](images/t30-repaint-dialog.png)

6. Press **Aseprite** (*An .aseprite file: a layer per part.*), or **Krita** if you paint in Krita.
7. The dialog closes, and the line under the stage says **Paint over Orc Warrior's parts in BogOrcBody.aseprite and
   save: the stage shows them moving.** **Body and animations** says **Orc Warrior's body, repainted** and **No part
   painted yet: paint over them in this file and save.**, then the file's path with **Open in Aseprite** and **Show the
   folder** under it.

   ![The body panel of a repainted body, nothing painted yet](images/t30-body-panel.png)

## Paint over its parts

8. Press **Open in Aseprite**: Aseprite opens `bog-raiders/source/repaint/BogOrcBody.aseprite` (or open that file in
   Aseprite yourself). Keep Mod Studio open beside it.
9. Look at the layers. Each is one part, named after it, drawn where it sits as Orc Warrior stands. The group **Not in
   the standing pose** holds the parts only other animations draw (other hands and heads, attack swooshes), upright
   below the figure. The hidden layer at the bottom, **Whole figure (reference)**, is the whole figure to compare with.
10. Paint one part over completely, on its own layer: draw a new head for Bog Orc that covers the old one, say.
    Paint on the part's layer itself, not on a new layer: Mod Studio reads the layers by their names. A part you
    paint goes into your mod as its whole layer, so don't only recolour it or touch it up: whatever is left of the
    game's picture on that layer would go out with your mod. Cover it all, or erase what you don't paint over.
11. Save it (Ctrl+S). Within a moment the stage shows Bog Orc with its new head, and the panel says **1 part
    painted.**
12. Click **Walk** and **Attack** in the animation list: the new head moves with it in every animation, as the
    game moves its own parts.
13. Keep painting and saving. Every layer you leave as it was stays the game's part.

- To hide a part, erase everything on its layer. Hiding the layer doesn't hide the part: layers are read shown or not.
- To give a part back to the game, paint it back as it was, or delete its layer.
- A part painted past its old edges grows, and the panel notes **... is painted past the game's picture of it, so it
  is drawn ... by ... pixels instead of ... by ...**.

## Save it

14. Press **Save**. Bog Orc is saved into Bog Raiders, with a note of its paint file: when you open it again, Mod
    Studio watches it again. Choosing **Repaint a game body** again for Orc Warrior keeps the file and your painting.

Your mod gets only what you painted: `assets/units/BogOrcBody/`, a picture for each part you painted and `repaint.json`,
which names the game's unit. Players' games draw the other parts from their own copy. The paint file stays in
`source/repaint/`, which the game never reads; never share it ([tutorial 25](25-sharing.md)).

## If something goes wrong

- **"the game has no rig of its own to repaint for ..."**: that unit is drawn frame by frame, with no parts to paint.
  Pick another.
- **The stage doesn't change when you save:** you painted on a new layer. Paint on the part's own layer.
- **"... has no layer ..., so the game's own ... is drawn"**: a layer was renamed or deleted. Rename it back, or leave
  it: that part stays the game's.
- **"...'s canvas is ... by ... pixels, not the ... by ... it was made at, so its parts may not sit where they were"**:
  the canvas was resized or cropped. Undo it.
- **"the layout ... beside ... is missing or can't be read ..."**: the `.layout.json` file beside the paint file was
  moved or deleted. Keep the two together, or choose **Repaint a game body** again to make the file anew.
- **There's no Timing and points:** a repainted body keeps the game's own timing and points.

## Where next

- Bog Orc in a fight: [test fights and play tests](23-test-fights.md).
- What to share and what never to share: [sharing your mod](25-sharing.md).
