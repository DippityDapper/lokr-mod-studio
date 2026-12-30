# 55. Rays, lightning and shots made of particles

## What you'll make

Three shots for Bog Raiders that aren't frames flying through the air: **Beam**, a ray of your own picture stretched
from Proto Arcanist's hand to the target and running along it, like the Arcane Mage's arcane ray; **Zap**, a lightning
bolt in your colours, like the tesla's chain lightning; and **Spark bolt**, one of your particle effects flying on its
own, like the game's magic bolt. Then a projectile that flies like the arcane magic missile, which draws its picture
three times.

## Before you start

- [Tutorial 38](38-effects-and-projectiles.md): the effects screen, a projectile from art, Proto Arcanist's Arcane
  Shot.
- [Tutorial 39](39-particles-and-variants.md) for the particle effect Spark bolt flies.
- The art: the `laser-beam` folder of the tutorials' art (`docs/tutorials/art/laser-beam/`, eight frames of a glowing
  band with a flare where it starts, from PVFX Foundry by Studio Deimos, CC0; none of it is the game's). Copy it into
  Bog Raiders' `source` folder.

## What a shot is made of

Under a projectile's name, **Made of** says what it is, and its chip changes it:

- **Your art's frames**: your frames fly as the game's projectile flies (tutorial 38's arcane bolt). **Particles
  flying with it** adds one of your particle effects behind them.
- **A particle effect of yours**: the particle effect is all that flies, with no frames.
- **A ray of your art**: your picture is stretched from the caster's cast point to the target.
- **A lightning**: a bolt jumps from the caster to the target in your colours.

## A ray of your own picture

1. Open Arcane Shot on the ability screen (on Proto Arcanist's workbench, its card, then **Edit**). In its look line,
   click what it shoots (**Arcane bolt**), then **+ New from art…**. Name it `Beam`, pick the `laser-beam` folder
   (**laser-beam: 8 frames.**) and press **Make it**. The effects screen opens with Proto Arcanist on its stage. (From
   Bog Raiders' page, **Effects**, then **+ Projectile from art…**, makes it too, but that effects screen plays every
   look on the mod's first hero, not the ability's.)
2. Click **Your art's frames** under **Made of** and pick **A ray of your art**. **Flies like** becomes **Arcane mage
   ray**, and the line under it says **A ray: your picture is stretched from the caster's cast point to the target,
   timed as this ray is.** Picking another of the game's rays there (**Telekinesis ray**, **Beam eyes ray** ...) times
   it as that one is; picking one that isn't a ray makes it frames again.
3. **Width** starts at the game's ray's width, as a share of a hero's height. Press **−** until it says **20%**, or
   type `20` in the box under it.
4. **Movement along the ray** says **Still**. Press **+** until it says **2.0 lengths a second**: the picture runs from
   the caster toward the target. Below 0 it runs back toward the caster.
5. Tick **Repeat the picture along the ray**: the band repeats along it, each copy as long as the picture is at this
   width, instead of one picture stretched over the whole way.
6. The stage throws it as each change is made: Proto Arcanist casts and the beam runs from its hand to the orc.

    ![The beam: a ray of PVFX Foundry's laser beam from Proto Arcanist's hand to the orc](images/t55-ray.png)

7. **At the caster's end** and **At the target's end** each take one of your particle effects, playing there while the
   ray is on (the game's rays have a glow at each end; yours have what you pick, or nothing).
8. **Animation speed** plays the ray's frames, as any projectile's.

The Arcane Mage's look comes in three parts, each of which you make your own: the glow on the caster's hand is the
ability's cast effect (tutorial 38's **A glow in stages**: a charge until it strikes, then a release), the ray its
projectile, and the glow on the target its hit effect (or the ray's **At the target's end**).

## A lightning in your colours

9. In the list on the left, **+ Projectile from art…**; name it `Zap` and pick the `laser-beam` folder (a lightning
   draws no pictures, but a projectile starts from art). Under **Made of**, pick **A lightning**. It flies like the
   **Chain lightning**.
10. **Its colour**: pick a swatch (or type `#FF80C0`, or press **More colours...**). Until you pick one the bolt is the
    game's colour. **Its glow** is the colour round the bolt.
11. **Width** and **How jagged** start as the game's. **How jagged** is how far the bolt zigzags as a share of its
    length: **0%** is a straight line, **30%** wild. The stage shows the bolt jump each time.
12. **At the caster's end** and **At the target's end** take particle effects too.

## A shot made of particles

13. Make a particle effect first if you have none ([tutorial 39](39-particles-and-variants.md)): **+ New particle
    effect…**, **Sparkles**, named `Spark trail`.
14. **+ Projectile from art…**, named `Spark bolt`, with any art. Under **Made of**, pick **A particle effect of
    yours**. Its frames are taken away (its art is still noted: picking **Your art's frames** again reads them back),
    and **Its particle effect** names **Spark trail**: click it for another of yours.
15. It flies like the **Magic bolt**, straight at its target, and **Its trail** says **No trail**: the game's bolt's
    own sparks are left out, so only yours fly. Pick **The game's** to keep them under yours.

## A projectile that draws its picture several times

16. Open **Arcane bolt** and, under **Flies like**, pick **Arcane magic missile** (its row says **drawn 3 times (yours
    once)**). The game's missile draws its picture three times at three sizes; your arcane bolt is drawn once, on the
    first, the copies hidden.
17. Tick **Draw it on each of the game's 3 copies** to have it drawn three times over, as the missile's own picture is.
    The **Bull rush** (two pictures) and the **Kebab shot** (three) work the same.

## On the ability screen

18. Open **Beam** in the list and press **Use it in Arcane Shot** at the top right: the beam is its projectile. The
    look line says **It shoots Beam. Beam is a ray of your art from Proto Arcanist's cast point to the target.** A
    lightning and a particle effect say so too.

## What is written

In `assets/scenario/<name>/projectile.json` (the game's
[`mod-assets.md`](../../../reconstructed-project/docs/modding/mod-assets.md), **Projectile kinds**):

- Beam: `"template": "ArcaneMageRayProjectile"`, `"ray": { "width": 0.2, "scroll": 2, "repeats": true }`, its frames
  beside it; `"start"` and `"end"` name the particle effects at its ends.
- Zap: `"template": "ChainLightningProjectile"`, `"lightning": { "color": "#FF80C0", ... }`, its `width` and `jitter`.
- Spark bolt: `"particles": "SparkTrailFXMega"`, `"trail": "none"`, and no frames.
- The arcane bolt on the missile: `"copies": "drawn"` once ticked (hidden is the game's default).

## If something goes wrong

- **"This mod has no particle effect yet":** make one ([tutorial 39](39-particles-and-variants.md)), then pick it.
- **"It has no frames yet: use Change art to give it a picture.":** a ray needs a picture; **Change art…** gives it one.
- **The ray leaves from the caster's feet:** the caster's body has no cast point (nor chest). The workbench's checks say
  so and offer to add the point ([tutorial 27](27-timing-and-points.md)).
- **The ray looks smeared:** a long ray stretches a short picture; tick **Repeat the picture along the ray**.

## Where next

- [Effects and projectiles](38-effects-and-projectiles.md): the cast glow in stages.
- [Particles and copies of the game's effects](39-particles-and-variants.md).
