# 58. Building-block shaders, no Unity

## What you'll make

Proto Arcanist's **arcane burst** drawn with a shader **you put together from blocks**: eaten away with glowing edges,
recoloured to fire, then a layer of sparks rising through it. No Unity and no shader code: the game has one flexible
shader of its own whose parts your mod switches on and tunes, and Mod Studio stacks them like the ability blocks. The
same blocks draw a projectile, a stage of an effect, a particle layer or a character's body.

A modder with Unity can also write a shader of their own ([tutorial 57](57-own-shader-with-unity.md)).

## Before you start

- The arcane burst from [tutorial 38](38-effects-and-projectiles.md) (any sprite effect of your mod works the same).
  In Mod Studio, **Tutorials**, **Effects: building-block shaders** walks you through these steps in the program.

## Pick Building blocks

1. Open the arcane burst on the effects screen (your mod's page, **Effects**, then **Arcane burst** in the list). Under
   **Glow, outline and more**, click its chip (**None**) and press **Building blocks**:

   ![A look drawn over it: the ready shaders, Building blocks and From your bundle](images/t58-choice.png)

## Start from a ready stack

2. Beside **Start from**, press **Burning away**. Three blocks come in, each a card: **Dissolve**, **Colour ramp** and
   **Brightness**, drawn in that order from the top. The stage plays the burst burning away.

   ![The burst's stack: a ready stack's three blocks, each with its settings](images/t58-stack.png)

   The other ready stacks: **Frozen edge**, **Ghostly**, **Flowing energy**, **Shadow** and, for effects and projectiles
   only, **Heat haze**. Each replaces the blocks there.

## Tune a block

3. Under the **Dissolve** card, its settings: type `0.8` for **How much is eaten away**, pick another **Edge colour**
   from the swatches or type one. A number out of its range is refused, saying the range.

## A picture layer

4. Under the cards, **Add a block**, then **A picture layer**: another picture drawn on the burst. Under its card:
   - **Picture**: click **Pick a picture** and pick **A spark (our bundle's)** (free particle art in every copy of the
     moddable game), or **A picture file of yours…** to pick a PNG: Mod Studio copies it into your mod's `art` folder, where the game finds it by its name.
   - **How it mixes in**: **Adding light**.
   - **Moving up**: `0.6` pictures a second. The sparks rise through the burst.

   ![A picture layer of sparks moving up, adding light](images/t58-layer.png)

## Order, switch off, take out

5. Each card has **Switch off** (the block stays in your file with its settings but isn't drawn, so you can compare),
   **Up** and **Down** (the colour blocks are drawn from the top: a ramp after a layer recolours the layer too, before
   it doesn't) and **Take out**.
6. The stage plays it as you change it. Mod Studio writes it into the burst's `fx.json` as the game reads it,

   ```json
   "shader": { "blocks": [
     { "block": "dissolve", "amount": 0.8, "speed": 0.4, "edgeColor": "#FF7A1A", "edgeWidth": 0.12, "scale": 5 },
     { "block": "ramp", "dark": "#2A0800", "middle": "#E2541B", "light": "#FFE08A", "amount": 0.45 },
     { "block": "brightness", "amount": 1.15 },
     { "block": "layer", "image": "fx-spark", "mix": "add", "scrollY": 0.6 }
   ] }
   ```

   and makes your mod say it needs a game that reads it (its `mod.json` `gameApi` 3.28).

   ![The arcane burst burning away with sparks rising through it, on the stage](images/t58-stage.png)

## The blocks

| Block | What it does | Its settings |
|---|---|---|
| **A picture layer** (two at most) | another picture drawn on it, repeating, moving if you like | the picture, how it mixes in (over it, adding light, darkening it), how much, its colour, its size, moving sideways and up |
| **Dissolve** | eaten away by noise, a glowing edge where it goes | how much, comes and goes, edge colour and width, size of the holes |
| **Colour ramp** | its dark, middle and light parts recoloured from three colours | the three colours, how much |
| **Rim glow** | light along its edges, inside its outline | colour, how far in, how bright, pulses |
| **Brightness** | brighter or darker, more or less contrast and colour | brightness, contrast, colour, pulses |
| **Mask** | faded out round its middle, along one side, or where a picture of yours is dark | its shape, its picture, softness, size, toward which side, turned inside out |
| **Smooth frames** | each frame fades into the next instead of jumping | none |
| **Blend** | how it mixes with what is behind it | normally, adding light, darkening, lightening |
| **Warp** | bends what is behind it round its middle | pull, swirl, rings, room between them, their speed, how much of its picture shows |

## On other looks

- **A projectile** or **a stage** of an effect: the same **Glow, outline and more** setting.
- **A particle layer**: its **How it is drawn** part, **Use building blocks** (under the game's shaders by name);
  **Use the blend's own shader** takes it away. Each particle's picture is drawn with the blocks; the layer's blend is
  kept unless a **Blend** block says otherwise; **Smooth frames** fades a sprite sheet's frames into each other. A
  layer takes no warp.
- **A character's body** (a game body): on its workbench, **Recolour**, then **Building blocks** under **Shader
  effect**. A body takes no warp, smooth frames or mask (its parts are drawn from one sheet).

## If something goes wrong

Under the cards Mod Studio says, in red, what the game would leave out. In the game, the content report (F8 in
developer mode, [tutorial 22](22-live-changes.md)) says it too, and the look is drawn without that part:
- **block 2 (rim): "width" must be from 0 to 32, not 99, so it is drawn with 4**: a value out of its range.
- **"warp" is for sprite effects and projectiles, so a unit draws without it**: a block that doesn't go there.
- **"layer": no picture "my-fire" in your mod's art**: the picture isn't in your mod's `art` folder (or
  `assets/images`) by that name.
- **a shader draws one "rim" and it has one already**: one of each block (two picture layers).

The game's building blocks are part of the game: your mod ships only its settings and its own pictures.
