# 56. Layered particle effects

## What you'll make

A magic glow for Proto Blade made of **layers** of particles, as the game's own effects are: a soft light that
swells and fades, sparks that shoot out and fall, and a puff of smoke, each with sizes and colours that change over
its life, the sparks playing a **sprite sheet** of frames. Then the glow becomes the burst of an effect **in stages**:
a charge on Proto Blade's hand until it strikes, then your layers. Everything is drawn from free art that comes with
Mod Studio (PVFX Foundry's arcane burst, and Kenney's particle pictures in every copy of the moddable game), or
particles of no picture at all; nothing of the game's goes into your mod.

## Before you start

- A mod with Proto Blade ([tutorial 3](03-first-character.md)), and Fire Slash
  ([tutorial 13](13-first-ability.md)) if you'd like to use the glow at the end.
- The effects screen and particle effects ([tutorial 38](38-effects-and-projectiles.md),
  [tutorial 39](39-particles-and-variants.md)).
- Copy the `arcane-burst` folder from Mod Studio's `docs/tutorials/art` into your mod's `source` folder (the guided
  tutorial **Effects: layered particles and stages** in the Tutorials menu does it for you).

## Three layers

1. Open Fire Slash on the ability screen with Proto Blade trying it (on Proto Blade's workbench, its card, then
   **Edit**). In its look line, click the first **no effect** (on Proto Blade), then **+ New particle effect…** at the
   top of the list. (From your mod's page, **Effects**, then **+ New particle effect…** in the list on the left, makes
   it too, but that effects screen plays every look on the mod's first hero, not the ability's.)
2. Type `Magic glow` in **Its name**. Under **Start from**, press **A glow with sparks and smoke**, then **Make it**.

   ![New particle effect: A glow with sparks and smoke](images/t56-new.png)

3. The stage plays it on Proto Blade: the three layers at once. On the right, **Layers** has a card for each, drawn in
   order (the last over the others). Click a card to change that layer; its settings are under the cards.
   - **Hide** keeps a layer off the stage while you work on the others (the game still shows it); **Show** brings it
     back.
   - **Up** and **Down** order the layers; **Take out** takes one out (one stays).
   - **+ Add a layer** adds another from **Sparks**, **A smoke puff**, **A magic burst**, **A glow**, **A trail**,
     **A ring**, or **A copy of** the layer picked.

   ![The layers' cards, the sparks picked](images/t56-layers.png)

4. Click the **Sparks** card. Type `Embers` in **Its name:** if you like (a layer's name is for you).

## Over its life

Each layer's settings come in parts that fold: click a part's title to open or close it. The ones in use say what
they hold beside their title.

5. Open **Life, speed and size**. Under **Its size over its life**, press **Grows, then shrinks**. The graph shows the
   size each particle is multiplied by, from as it is made (left) to as it dies (right):
   - drag a point to move it; double-click the graph to add one (16 at most), a point to take it out;
   - or type the points under it, a time and a value each: `0 0, 0.3 1, 1 0`. A point can also give its slopes in and
     out after its value (`0.3 1 0 0`) for a smooth curve, as the game's own effects have;
   - **times:** multiplies it all; **A value between two curves** gives each particle one between two of them.

   ![Its size over its life: grows, then shrinks](images/t56-curve.png)

6. Open **Its colour**. Under **Its colour over its life**, press **White to blue**. The bar shows the colour each
   particle is multiplied by over its life, over a checkerboard where it is clear:
   - click a mark under the bar to pick its colour, over it to set how clear it is (or **Take this mark out**);
   - drag a mark to move it; double-click the bar to add a colour there;
   - or type its colours (`0 #FFFFFF, 1 #4DA6FF`) and how clear (`0 1, 0.8 1, 1 0`);
   - the other presets: **Fades out**, **Fades in and out**, **Yellow to red, then gone**, **Light to dark smoke**,
     **Flashes, then fades**, **Rainbow**; **Stays as it starts** turns it off.

   ![Its colour over its life: white to blue](images/t56-gradient.png)

7. Under **Each particle starts:**, **One colour** can be **A colour between two, picked at random** or **A colour
   out of a gradient, picked at random**.
8. **Turning** starts them **Turned any way** and turns them over their life (**Slowly, either way**, **Fast, either
   way**, **One way**, or degrees a second typed). **Slowing and drifting** has **A speed limit** (sparks that shoot out
   and hang in the air) and **Drifting over its life** (sideways, up, out from the middle or round it).

## A sprite sheet

9. Open **Its picture**. Its picture is **A soft dot (the game's)**, one of our bundle's (**A soft light**, **A star**,
   **A spark**, **A ring**: Kenney's free particle art that every copy of the moddable game has), a picture already in
   your mod, or **A picture of your own…**. With many pictures in your mod, type part of a name in **Type to find one**
   at the list's top: it narrows at once, and **A picture of your own…** stays at its end.
10. Press **Make it a sprite sheet…**, type or **Browse…** to the `arcane-burst` folder in your mod's source folder,
    and press **Use**. Its twenty frames are copied into your mod and laid side by side; each spark plays them over its
    life. (A single picture of frames in rows and columns works too: pick it and say how many columns and rows.)
11. **Its frames:** plays them **once over each particle's life**, **at a speed of their own**, **one frame each,
    picked at random**, or **on from a frame picked at random**.

## The rest

12. **Where they start** has every shape the game reads (a circle, a cone, a ball, a box, a line, a ring, ...) with its
    size, and **Only from its edge**. **Its time and gravity** has how long it makes particles, **Again and again**,
    **Already going as it starts**, gravity and **Its particles stay behind as its unit moves**. **Wobble**, **Trails**,
    **More particles where they die** (another of your particle effects, made where each of these dies), **How it is
    drawn** (glowing or as it is, **Stretched along their path**, the draw order) and **Changes with their speed** turn
    on Unity's other parts. Every setting the game reads has a row in one of them, in words.
13. Under **The whole effect (all its layers)**: where it shows on Proto Blade, when it starts and stops, its sound, its
    camera shake (the stage shakes too), whether the fight waits for it, and **Its size, all layers** (or stretched: its
    width and height apart; a minus flips it).

    ![The magic glow on Proto Blade](images/t56-stage.png)

## Your glow as a stage

14. In the list on the left, press **+ Effect from art…**, pick the `arcane-burst` folder, and **Make it**. Set **Where
    it shows** to **Hand (where it casts from)** and **When it shows** to **As Proto Blade starts**.
15. Press **Make it in stages** ([tutorial 38](38-effects-and-projectiles.md), "A glow in stages"): its frames are the
    charge, until it strikes.
16. On the second stage's card, press **Use a particle effect instead** and pick **Magic glow**. Under the stage, press
    **On Proto Blade**: the charge glows on its hand, then your layers burst as it strikes.
17. At the top right, press **Use it in Fire Slash**: it is Fire Slash's effect on Proto Blade as it acts. Press
    **Play it**, then **Save**.

What the game reads, in your mod's folder: `particles/MagicGlowFXMega.json` (its layers under `"systems"`, each a
particle system's settings: `docs/modding/particles.md` in the game), the sheet's frames in
`particles/MagicGlowFXMega_2_frames/`, and the effect in stages under `assets/scenario/`.

## If something goes wrong

- **A setting says "Set in its file in a way this screen can't read":** the file was written by hand or another
  program. Change it in **Its file, as JSON** at the end of the settings.
- **"These particles add up to a solid white disc…":** too many big glowing particles at once; press one of the fixes
  under it.
- **The sheet dialog says "there are no PNG or JPEG frames there":** pick the folder holding the frames, not one
  above it.
- **Our bundle's pictures aren't listed:** this Mod Studio was built from an older copy of the game.

## Where next

- [Effects and projectiles](38-effects-and-projectiles.md): stages, shakes and the fight waiting.
- [A quick fight](40-quick-fight.md): see the glow in a fight.
