# 38. Effects and projectiles

## What you'll make

**Arcane Shot**: Proto Arcanist hurls an arcane bolt at one enemy, and it bursts in arcane fire where it lands. The
bolt (a **projectile**) and the burst (an **effect**) are made from your own art, here PNG frames (an Aseprite, Krita or
Photoshop file works the same way), on the **effects screen**, where they fly and play on a stage as the game plays
them.

In Mod Studio, **Tutorials** at the top, then **Effects: the arcane bolt**, runs these steps as a guided tutorial.

## Before you start

- Proto Arcanist, saved ([tutorial 5](05-art-aseprite.md#a-sprite-sheet-exported-from-aseprite)): it hurls the bolt.
  Any hero works the same way (Proto Blade, say), and so does the Example of the same name.
- The ability screen ([tutorial 13](13-first-ability.md)).
- The example art, from PVFX Foundry by Studio Deimos (CC0, free for any use): the folders
  [`arcane-bolt`](art/arcane-bolt) (an arcane bolt in flight, eight frames, drawn pointing right) and
  [`arcane-burst`](art/arcane-burst) (a burst of arcane fire, twenty frames). They come with Mod Studio, in its own
  folder (where `lokr-mod-studio` is): `docs/tutorials/art/arcane-bolt` and `docs/tutorials/art/arcane-burst`. Copy
  both into your mod's `source` folder: `bog-raiders/source/arcane-bolt` and `bog-raiders/source/arcane-burst`. In the
  program, the tutorial **Effects: the arcane bolt** shows where the arcane bolt is on your computer on its first step,
  with **Copy it into Bog Raiders** (your mod open) to copy it for you and **Show the folder**.

## An ability that shoots

1. Open Proto Arcanist on the workbench. In **Abilities**, click **+ New ability**, then press **Shoot**: *A shot flies
   to one enemy.*
2. The sentence says **Proto Arcanist shoots one enemy up to 4 hexes away, dealing 4 (Damage) physical damage.**
   (4 is its damage stat, Gerald's, which a new hero starts with.)
3. Under the skill card, press **Rename**, type `Arcane Shot` and press **Done**.
4. Under the sentence, the look line: **As it does this, Proto Arcanist plays Cast. It shoots Simple arrow. It shows no
   effect on Proto Arcanist and no effect on each unit it hits. It plays no sound.** (A shot plays the character's own
   ranged animation, else **Cast** when its body has one, as Proto Arcanist's art does, else **Attack**.)

## Make the arcane bolt

5. Click **Simple arrow**. **What it shoots** lists your mod's projectiles and the game's, each of the game's saying
   how it flies. Press **+ New from art…** at its top.
6. The effects screen opens, with **New projectile from art** over it. It asks for art drawn pointing right. **Its
   name** already says `Arcane bolt` (or `Arcane bolt 2` when your mod has an Arcane bolt already, such as the
   Example's: a new look always starts with a name of its own).
7. Under **Its art**, press **Browse…** ([tutorial 29](29-file-picker.md)) and pick the `arcane-bolt` folder (a
   picture in it picks its folder).
   If `arcane-bolt` is listed under **Found in the mod's source folder**, **Read it** beside it does the same.
8. It says what it found: **arcane-bolt: 8 frames.** (A file with several animations asks **Which animation**.) Press
   **Make it**.

   ![New projectile from art, with the arcane bolt read](images/t38-new-projectile.png)

## See it fly

9. On the stage, Proto Arcanist hurls the arcane bolt at an orc, flickering as it flies. The line under it says
   **Proto Arcanist shoots Arcane bolt at an orc.** **Play again** throws it again; every change you make throws it
   again.

   ![The effects screen: the arcane bolt in flight](images/t38-bolt-flying.png)

   (In these pictures the game's characters and tiles are shown as stand-ins; in Mod Studio you see the game's own.)
10. On the right, **Art** says where it comes from: **From arcane-bolt, read again each time you save it.** Open a
    frame in your paint program, change it and save: the stage shows it within a moment. **Change art…** picks other
    art.
11. **Made of** says **Your art's frames**: frames flying through the air. (A ray, a lightning or a particle effect
    flying alone are made there too: [tutorial 55](55-rays-lightning-and-particle-shots.md).)
    **Flies like**: click **Simple arrow** for the game's projectiles, and click one: it flies on the stage at once.
    The lines under it say how: **It flies in an arc.**, whether it spins and whether it leaves a trail. Pick one that
    flies straight, such as the **Magic bolt**, as a bolt should.
    For one that leaves a trail, **Its trail** says what the trail draws: **Your picture** (the default: where the
    game's projectile leaves copies of itself behind, like the troll axe's ghost axes, they show your first frame),
    **The game's** (its trail as it is, ghost axes and all) or **No trail**. The stage throws it again with each.
12. **Size** (a share of a hero's height) and **Animation speed** (frames a second) each have **−** and **+**, and a
    box beside them (**or type:**) for a number of your own: type `90` and click away for 90 frames a second. A number
    the game can't take is refused, the line under the box saying why.
    **Sharp pixels**, under the size, draws each pixel of its frames as a sharp square, as pixel art wants (off, the
    game blends neighbouring pixels, as it draws its own art); it is on by itself when the mod page's **Sharp pixels**
    is. The arcane bolt is pixel art: tick **Sharp pixels** (and for the burst and the glow below), or tick it once for
    every picture of Bog Raiders on its page ([tutorial 25](25-sharing.md)). Under **Art**, **Detail** says how big its
    frames are written from the art: **Standard** (a projectile at most 128 pixels, an effect 256), **High** (twice
    that) or **As drawn** (up to 1024), or a number of your own, with what its frames cost in the game's memory.
13. **Glow, outline and more** says **None**. Click it and pick **Outline**: a line of a colour round it. Pick its
    **Colour** from the swatches, type one (**or type a colour:** `#FFD23F`) or press **More colours...**; set its
    **Strength**; **Pulses** makes it throb, and **Pulse speed** says how fast. Every number a preset has gets a box
    (a glow's intensity, a dissolve's edge width and edge scale, its edge colour too). **Warp** (effects and projectiles
    only, never a character) draws no picture of its own: it bends what is behind the look round its middle, the
    picture only saying where and how much. **Start from:** **A black hole**, **A shock ring** (give it a ring picture)
    or **A heat haze**, then set **Pull to its middle** (below 0 it pushes out), its swirl, its rings, the room between
    them and how fast they move.
14. At the top right, press **Use it in Arcane Shot**. Back on the ability screen, the look line says **It shoots Arcane
    bolt.** Press **Play it** (**Play again** once it has played): Proto Arcanist hurls it at enemy 1.

## A burst where it lands

15. In the look line, click the second **no effect** (on each unit it hits). Press **+ New from art…** at its top.
16. In **New effect from art**, type `Arcane burst` in **Its name** in place of `Splash`. Press **Browse…** and pick the
    `arcane-burst` folder: **arcane-burst: 20 frames.** Press **Make it**. (An effect is drawn round the middle of its
    canvas, as the burst is.)
17. Under the stage, press **On the unit hit**: the burst plays on the orc as it is hit, and the line says **Arcane
    burst on the orc as it is hit.** (**On Proto Arcanist** shows it on the caster as it uses the ability. An effect
    made to be put on a place, none of whose parts waits for a moment of the ability, starts on the caster at once: the
    line then says **... on Proto Arcanist at once: it starts as it is put on a unit or a place, not on a moment of the
    ability.**)
18. An effect has its own settings: **Where it shows** (**Chest**, **Head**, **Feet** ..., or the name of a point of
    its own typed in **or a point of its own:**), **When it shows** (or **on an event of its own:**, an event of the
    caster's animation from its Timing page, [tutorial 27](27-timing-and-points.md)), **How long** (seconds typed, or
    `its frames`), **Draw order** (0 and up in front of the unit it is on, below 0 behind it, drawn among the units by
    depth so units nearer the camera still cover it; 1000 and up over every unit, −1000 and down under every unit) and a
    **Sound**: one of the game's or your mod's, or **My own file...** for a WAV or OGG of yours (Mod Studio stays
    silent; the game plays it), as well as size, speed and glow.
19. Press **Use it in Arcane Shot**. The look line ends **... and Arcane burst on each unit it hits.** Press **Play
    it**.

    ![Arcane Shot with its own projectile and hit effect](images/t38-look-line.png)

20. Give it an icon ([tutorial 18](18-cooldown-cost-and-look.md)) and press **Save**. Arcane Shot goes on Proto
    Arcanist's next empty ability card.

## A glow in stages

The game's own cast effects often come in **stages**: the Arcane Mage's glow is a charge on its hand from the moment it
starts until it strikes, with a charging sound, then a release from the strike on, with another. Yours can too, each
stage with its own art, place, sound and moments.

21. Back on Arcane Shot's ability screen, click the first **no effect** in the look line (on Proto Arcanist), then
    **+ New from art…**. Name it `Glow` and pick the `arcane-burst` folder again (any art works; a stage's art can be
    changed later). Press **Make it**. The effects screen opens with Proto Arcanist on its stage. (From Bog Raiders'
    page, **Effects**, then **+ Effect from art…**, makes one too, but that effects screen plays every look on
    the mod's first hero, not the ability's.)
22. Set it up as the first stage will be: **Where it shows**: **Hand (where it casts from)**; **When it shows**: **As
    Proto Arcanist starts**; tick **Repeats until Proto Arcanist finishes**; make it smaller (**Size** **−**).
23. Under **In stages**, press **Make it in stages**. The glow is now two stages: **1. charge**, the glow as it was,
    and **2. stage2**, a copy of it. Over the cards, a line says them all: **charge on its hand until it strikes, then
    stage2 until Proto Arcanist finishes.** (The charge stops as it strikes now, since it starts as the caster starts.)
    An effect that shows particle effects of its own with its frames (its file's `"particles"`, as some made outside
    Mod Studio do) gets a stage for each of them instead, with the same moments as its frames, and no second stage:
    the stages are what it showed. It stops as it did (once it is over, when its file said so).
24. In the second card, type `burst` in **Its name:** and click away. Its **Starts** says **as it strikes or throws**,
    its **Stops** **as Proto Arcanist finishes**: click either for the other moments (**as Proto Arcanist
    starts**, **as Proto Arcanist finishes**, **a while after Proto Arcanist starts**, **after … s**, **once its frames
    are over**), or type an event of its animation's own under it. Under **Starts**, **at once** with **−** and **+**
    (or a time typed, to a thousandth of a second) shows it that long after its moment, whichever it is; **Also as it is
    put on a unit (a hit or a status)** makes it show on a unit hit too, so one effect serves both.
25. **Change art…** in a card gives that stage art of its own (each stage keeps its frames in a folder of its own);
    **Use a particle effect instead** shows one of your mod's particle effects
    ([tutorial 39](39-particles-and-variants.md); with many, type part of its name in the box over the list); **Show
    nothing, only its sound and shake** makes a stage of a sound alone. Each stage has its own point (picked, or typed
    under the chip), **Sound**, size and speed (each typed to three decimals too: a frame shown 70 ms is 14.286 frames a
    second), its own **Draw order** (higher draws over lower among the effect's stages, in front of or behind the unit
    it is on by depth, as above), and its own **Glow, outline and more**: a stage given a **Warp** bends what is behind
    it, and its card says its frames are the warp's mask. The effect's own, under the cards, is every stage's that has
    none of its own.
26. Tick **Shakes the screen as this stage shows** in the burst's card: the game's own shake. **% as hard** and **for …
    s** make it softer, harder or longer. The stage shakes as the game does.
27. Under the stage, press **On Proto Arcanist**: it plays its cast, the charge glows on its hand until it strikes,
    then the burst plays.

    ![A glow in stages: the charge, then the burst](images/t38-stages.png)

28. **+ Add a stage** adds another after the last (a copy of it, starting where it stops; 32 at most); **Up** and
    **Down** order them; **Take out** takes one out (one stays).
29. **The fight waits for every stage while it plays**, at the end, keeps the next unit from acting until the effect is
    over (10 s at most, or the **Seconds at most:** typed under it), as the game's hits, heals and statuses do. When
    it's off, each card has **The fight waits for this stage while it plays** for that stage alone. Every effect has
    it, and a shake, in stages or not; a projectile has a shake as it is thrown. **When it is done** says when the
    game counts the effect done: **as Proto Arcanist finishes** for a cast effect, **as it is taken off a unit** for
    one a status puts on and takes off (done as the caster finishes, its next cast would end it early).
30. At the top right, press **Use it in Arcane Shot**: Glow is its effect on Proto Arcanist, and the look line says
    **Glow comes in stages: charge on its hand until it strikes, then burst until Proto Arcanist finishes. Glow shakes
    the screen.**

## Your mod's effects

On Bog Raiders' page, **Effects** opens the same screen on its own. **Your effects and projectiles** lists Arcane bolt
and Arcane burst (with many looks, type part of a name or a kind, such as `flare` or `particle`, in the box over the
list: it narrows at once and the look open stays open); under **Make a new one**: **+ Projectile from art…**, **+ Effect
from art…**, **+ New particle effect…**, **+ Variant of an effect…** and **+ Variant of a projectile…** ([tutorial
39](39-particles-and-variants.md)). Every change is written into your mod at once, and any ability's look line can pick
them.

At the end of every look's settings, **Its file, as JSON** shows the file the game reads for it in a code box (numbered
lines, coloured keys and numbers). Settings Mod Studio has no control for, such as a particle effect's curves,
gradients, layers or modules, can be changed there: type, and when you click away the file is written if it reads as
JSON (if not, the mistake is marked on its line and the file stays as it was). **Undo my changes** puts the file back
as it was when you opened the look; **Bigger…** opens it full size with **Find**.

What the game reads, in your mod's folder:

- `assets/scenario/ArcaneBoltProjectile/`: `projectile.json` and its frames, `frame_000.png` onwards, shrunk to the
  detail (by default a projectile at most 128 pixels, an effect 256); **Sharp pixels** is its `"filter": "point"`
  (`"smooth"` when it is off in a mod whose pictures are all sharp). **Its trail** is its `trail` setting, written only
  when it isn't **Your picture** (`template` for **The game's**, `none` for **No trail**). The burst is in
  `assets/scenario/ArcaneBurstFXMega/`, with `fx.json`.
- `assets/scenario/GlowFXMega/`: the glow's `fx.json` with its `stages` (each its name, its folder of frames, point,
  `createEvent` and `removeEvent`, `delay`, `fps`, `sortingOrder`, `shader`, sound and `shake`; the game's
  [`mod-assets.md`](../../../reconstructed-project/docs/modding/mod-assets.md) says them all), and a folder of frames
  per stage: `charge/`, `burst/`. The fight waiting is `holdsTurn` (true, or its seconds at most); when it is done,
  `finishEvent`.
- `abilities/arcane_shot.json`: Arcane Shot throws `ArcaneBoltProjectile` and shows `ArcaneBurstFXMega` on each unit
  it hits.
- The game also reads looks from the short folders `effects/<name>/` and `projectiles/<name>/`; Mod Studio lists them
  with the others and changes them where they are (**Its file, as JSON** names the folder). New ones go in
  `assets/scenario/`.
- `source/studio/looks/`: where their art files are, for Mod Studio only.

## If something goes wrong

- **Make it is grey:** no art read yet. Press **Read it**.
- **"Your mod already has a look called ...":** two looks of one name couldn't be told apart in an ability's look
  line, so **Make it** stays grey until you give this one another name.
- **"There is no file or folder at ...":** the path is wrong. Use **Browse…**.
- **"There is no Krita file, Aseprite file, Photoshop file or PNG frame in ...":** pick the folder holding the frames.
- **The bolt flies backwards:** a projectile is drawn pointing right. Turn your frames.
- **"The game has no projectile called ..., so the game refuses this one; pick one above.":** pick another under
  **Flies like**.
- **The checks say "It shoots ..., a projectile neither the game nor a loaded mod has ...":** its files were moved or
  deleted. Press the fix, or make it again.

## Where next

- [Particles and copies of the game's effects](39-particles-and-variants.md).
- [Rays, lightning and shots made of particles](55-rays-lightning-and-particle-shots.md): the Arcane Mage's ray of your
  own art, a lightning in your colours.
- [Sounds](36-sounds.md): a sound as the shot lands.
