# 39. Particles and copies of the game's effects

## What you'll make

Two more looks for Fire Slash, made without drawing anything: sparks flying off Proto Blade as it strikes, a **particle
effect** (many small pictures the game makes as it plays), and a recoloured **copy** of one of the game's effects on
the enemy it hits (the game's effect with your changes: nothing of the game's goes into your mod). Both play on the
stage and are picked from the ability's look line, as in [tutorial 38](38-effects-and-projectiles.md).

## Before you start

- Fire Slash ([tutorial 13](13-first-ability.md)). To open it with Proto Blade trying it: open Proto Blade on the
  workbench, click Fire Slash's card and press **Edit**.
- The effects screen ([tutorial 38](38-effects-and-projectiles.md)).

## Sparks: a particle effect

1. Fire Slash's look line says **It shows no effect on Proto Blade and no effect on each unit it hits.** Click
   the first **no effect** (on Proto Blade). **The effect on its user as it acts** opens. Press **+ New particle
   effect…**.
2. **New particle effect** opens. Type `Fire sparks` in **Its name**, in place of `Sparkles`. Under **Start from**,
   press **Embers** (the others: **Sparkles**, **Smoke**, **A burst**, **A glow**, **A glow with sparks and smoke**).
   Press **Make it**.

   ![New particle effect](images/t39-new-particles.png)

3. The effects screen opens with it. Proto Blade stands on the stage with the sparks on it, and the line under it says
   **Fire sparks on Proto Blade as the ability is used.** **On the unit hit** shows it on the orc instead.
4. On the right are its settings. Each change plays it again. A particle effect is made of **layers** (one here; more
   in [tutorial 56](56-layered-particles.md)), and a layer's settings come in parts you open and close by their title:
   - **Its picture**: (with **Sharp pixels** under it for a picture of pixel art, its `"filter"`) **A soft dot (the game's)**, one of our bundle's (a soft light, a star, a spark, a ring), or
     **A picture of your own…**; and a sprite sheet of frames.
   - **Its colour**: a colour as each particle starts (a swatch, a colour typed as `#RRGGBB`, or **More colours...**),
     and **Its colour over its life** (**Fades out**, **White to blue** and more, or a gradient of your own).
   - **How many**: so many a second, for as long as it plays; tick **All at once** for bursts.
   - **Life, speed and size**: how long each lives, how fast they fly and how big (1 is about a hero's height). Each
     particle picks a number between a least and a most: type them apart in **or type a range:**, like `0.2 to 0.6`.
     **Its size over its life** grows or shrinks them.
   - **Where they start** (a circle, a cone upwards, a ball, a box, a line, a ring, ...) and how wide (a cone's angle
     too).
   - **Its time and gravity**: how long it makes particles, or **Again and again until the effect ends**, and gravity
     (type a negative number to lift them).
   - **How it is drawn**: **Glowing** adds light (sparks, fire, magic), **As it is** suits smoke and dust,
     **Darkening** makes shadows.
   - Under **The whole effect (all its layers)**: **Where it shows** on Proto Blade (or a point of its own), **When it
     shows** (an event of its own), when it **Stops** (as Proto Blade finishes, as it is taken off, once its particles
     are over, or an event of its own), a **Sound** (or **My own file...**), a camera shake and its size.
   - Every number has a box (**or type:**) for a value of your own; one the game can't take is refused, saying why.
5. Under **Colour**, click the orange swatch.
6. Under **Its time and gravity**, click the box under **Gravity** and pick **Rise slowly**: the sparks float up.
   Under **How it is drawn**, pick **Glowing** if it doesn't say so already.

   ![The particle effect's settings, scrolled to Gravity: Rise slowly, and Glowing](images/t39-particle-settings.png)

7. A picture of your own, if you like: under **Its picture**, click the box and pick **A picture of your own…**. **A
   picture for each particle** asks for a small PNG or JPEG on a transparent background. Press **Browse…** and pick it
   (or type its path and press **Use**). It is copied into your mod.
8. At the top right, press **Use it in Fire Slash**. The look line now says **It shows Fire sparks on Proto Blade
   and ...** Press **Play it** (**Play again** once it has played).

## A recoloured variant of a game effect

9. Click the other **no effect** (on each unit it hits) and press **+ Variant of an effect…**.
10. **A variant of an effect** opens. Type `Blue fire` in **Its name**, in place of `Green burst`. Under **A variant
    of**, type `fireball` in the box and click **Fireball hit**. Press **Make it**.
11. The stage plays it on the orc as it is hit: the game's effect, turned green to start with.
12. Its settings:
    - **A variant of**: the effect it copies. Click it to pick another; each one you click plays at once.
    - **Colours turned**: how far round the colour wheel, from −180° to 180°. About 95° makes orange fire green,
      about −160° blue.
    - **Colour strength** and **Brightness**: **× 1** is as it is.
    - **Tint**: untick **No tint** to pick a colour (or type one). A tint darkens towards it: to change a colour, turn
      the colours.
    - **Size** and **Speed**: times the game's. **Or stretch it** types its width and height apart (`2` wide, `0.5`
      tall).
    - **Sound**: one of the game's sounds, your mod's, or **My own file...**.
    - Each number also has a box (**or type:**): type `-160` beside **Colours turned** for blue at once.
13. Press **+** beside **Colours turned** seven times, until it says **-160°** (past 170° it goes round to -175°), for
    blue fire, and **+** beside **Size** twice.

    ![The variant's settings](images/t39-copy-settings.png)

14. Press **Use it in Fire Slash**. The look line ends **... and Blue fire on each unit it hits.** Press **Play it**,
    then **Save**.

A shot's projectile can be copied the same way: Arcane Shot's **What it shoots** has **+ Variant of a projectile…** (a
bigger arrow, a green fireball).

Each of them also shows **Its file, as JSON** at the end of its settings ([tutorial 38](38-effects-and-projectiles.md),
"Your mod's effects"). Every particle setting the game reads has a row on the screen; layers, curves, gradients and
sprite sheets are [tutorial 56](56-layered-particles.md).

What the game reads, in your mod's folder: `particles/FireSparksFXMega.json` (with your own particle picture beside
it), `variants/BlueFireFXMega.json` (the effect it copies, and your changes), and `abilities/fire_slash.json`, which
names both.

To change a game effect or projectile everywhere, turn **Replaces the game's one** on in the variant's window: the
variant takes the base's name, and the game plays yours wherever it plays that one.

## If something goes wrong

- **"This version can't preview particle effects yet. It is saved, and the game plays it.":** this Mod Studio was
  built from an older copy of the game. Its file is right: try it in the game ([tutorial 23](23-test-fights.md)). The
  same goes for **"This version can't preview variants yet ..."**.
- **Make it is grey in A variant of an effect:** click an effect in the list first.
- **Nothing is listed for `fireball`:** type part of another name, such as `fire` or `hit`.
- **"There is no PNG or JPEG at ...":** the picture's path is wrong. Use **Browse…**.
- **"Set in its file in a way this screen can't read":** that setting of the particle file was written by hand in a
  way the screen doesn't take; change it in **Its file, as JSON**.

## Where next

- [Layered particle effects](56-layered-particles.md): layers, changes over their life, sprite sheets.
- [Effects and projectiles](38-effects-and-projectiles.md) from your own art.
- [Test fights](23-test-fights.md): see Fire Slash's new looks in the game.
