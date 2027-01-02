# 48. Recolour a game body

## What you'll make

**Bog Orc**, an enemy of Bog Raiders with the game's orc warrior's body turned green, and a soft yellow glow around it.
No painting: your mod holds a small **variant** of the orc's look (its colours turned) and a **shader preset** on the
unit, both of which the game reads and draws as Mod Studio's stage does.

In Mod Studio, **Tutorials** at the top, then **Recolour a game body**, runs these steps as a guided tutorial.

## Before you start

- A character with one of the game's bodies, such as an enemy started from the orc warrior
  ([tutorial 32](32-start-from-a-game-hero.md)), or the game's own orc changed
  ([tutorial 47](47-change-the-games-own.md)).

## Its colours

1. Open Bog Orc on the workbench. In the body panel, under where the body comes from, a card says **Colours: as the
   game draws it**. Press **Recolour**: the body panel widens and shows the colours first (**Done** closes them).

   ![Recolour in the body panel](images/t48-recolour.png)

2. **Hue** turns every colour round the colour wheel: press **+** until it says **Hue 90°** (or type `90` in the box
   beside it and press Enter or Tab). The orc on the stage turns green at once.
3. **Saturation** makes the colours stronger (above 1) or greyer (towards 0); **Brightness** lighter or darker. Each
   has **−** and **+** in steps of 0.1, and a box to type any value.
4. **Tint** multiplies every colour it draws by a colour: pick a swatch, or type a colour such as
   `#A0FFA0`. A tint only darkens towards its colour, so orange tinted green goes brown: turn the **Hue** to change a
   colour, and tint to shade one. **None** takes the tint away.
5. **Game colours again**, beside **Done**, puts the game's colours back.

## A shader effect

6. Under **Shader effect**, pick **Glow**: a soft halo around the body. Its colour (a swatch, or typed) and its numbers
   (its width, how strong, how fast it pulses) can be typed in the game's ranges; a value outside them says why it
   isn't taken.
7. **Outline**, **Dissolve**, **Tint** and **Flash** are the others; **None** takes the effect away.

## Save it

8. Press **Done**, then **Save**. Your mod now holds `variants/BogOrcLook.json` (the orc's look with its hue and tint),
   and Bog Orc's unit names it as its look and carries the glow as its `"shader"`. Its later levels have the same look.

## If something goes wrong

- **No Recolour in the body panel:** a game body and art of your own can be recoloured (your own art's colours are
  swapped in its frames: [tutorial 7](07-art-png-frames.md#recolour-it)); a repainted body is coloured in the parts you
  paint ([tutorial 30](30-repaint-a-game-body.md)).
- **The colours didn't change on the stage:** a hue of 0, saturation and brightness of 1 and no tint change nothing,
  so no variant is written.

## Where next

- [Particles and copies of the game's effects](39-particles-and-variants.md): the same recolouring for effects and
  projectiles.
