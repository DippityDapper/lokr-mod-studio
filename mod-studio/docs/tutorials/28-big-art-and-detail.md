# 28. Big art and Detail

## What you'll make

Proto Blade drawn twelve times as big as its Aseprite file: bigger than the game needs, as art drawn at full size
often is. Mod
Studio makes its frames smaller for the game by itself and says by how much. You'll set how much detail is kept with
**Detail**, and learn how it differs from **Size**.

## Before you start

- Proto Blade on the workbench ([tutorial 3](03-first-character.md)), and how its own art is used ([tutorial
  5](05-art-aseprite.md) or [7](07-art-png-frames.md)). Any of your own art works the same way: Aseprite, Krita,
  Photoshop or PNG frames.
- The example frames `proto-blade-big` from the tutorials' [art folder](art/README.md), or a big drawing of your own.

## Big art

1. Copy the folder `proto-blade-big` into Bog Raiders' `source` folder. It holds Proto Blade as PNG frames (`Idle`,
   `Walk`, `Attack`, `Hurt`), each picture 768 by 624 pixels, its pixels made twelve times as big. To try it with your
   own art, make a big copy in your paint program (in Aseprite, Sprite > Sprite Size).

## Use it on the workbench

2. Open Proto Blade on the workbench. Under **Body and animations**, press **Change**, then **My own art**.
3. Under **Found in the mod's source folder**, press **Use** beside `proto-blade-big` (or **Browse…** to it).
4. It stands as tall as a game hero, not huge: art other than the art it had is sized to a game hero once it is
   read. **Size** says **100%**, and the line under the stage says **Your art is read and stands 240 pixels tall: it is
   sized as tall as a game hero (Size 100%). Change its size to make it bigger or smaller.** **-** and **+** change its
   size from there, and **Hero size** puts it back at a game hero's height.
5. Read the panel: **Watching proto-blade-big (240 pixels tall): save it and the stage updates. Written at 50% of its
   size (see below).** Its frames in your mod are half as big as you drew them (240 pixels is its height as written).
   Your art isn't changed.

   ![Proto Blade from big art: written smaller, shown at a hero's size](images/t28-scaled.png)

   (In these pictures the game's characters and tiles are stand-ins; in Mod Studio you see the game's own.)

## Choose the Detail

6. Under **Size**, **Detail** says **Standard**, and under it a note says why its frames are smaller: **Your frames
   were scaled to 50% (313 pixels at the tallest), plenty for the battlefield; a higher Detail keeps more.** (Folding
   **Abilities** with its **Hide** gives **Body and animations** more room.) Art drawn with sharp pixels, as this is
   (**Pixel art**, [tutorial 7](07-art-png-frames.md#clean-edges-and-pixel-art)), is made smaller by a half, a third, a
   quarter ... so each of its pixels stays whole: here a half, the first step that fits under 512 pixels.
7. Press **Standard**: it says **High**, and Mod Studio writes its frames again at once, as drawn this time (it's
   less than 1024 pixels tall), so the note goes. Press it again for **As drawn**, and again to come back to
   **Standard**: the note is back.

   ![Size, Detail and the note under them](images/t28-detail.png)

| Detail | Its tallest frame is written at most |
|---|---|
| **Standard** | 512 pixels: more than twice the detail the game draws its own heroes with, plenty for the battlefield |
| **High** | 1024 pixels: for a character the game shows big |
| **As drawn** | as you drew it, made smaller only as far as the game needs |

Whatever Detail says, the game packs all of a character's different pictures into one picture of 4096 by 4096 pixels.
Very big art with many frames needs more room than that, so Mod Studio makes it smaller still, and the note says
instead **Your frames were scaled to ...% so the game can pack them (one 4096×4096 picture per character), the tallest
to ... pixels.**

For a detail of your own, type its tallest frame's height in pixels in the box under it (**or its height in
pixels:**), such as **768**, and press Enter: its frames are written again at that height. It takes 32 to 4096 pixels,
or **0** (or **As drawn**) for as drawn; anything else is refused with the reason under the box.

8. Leave it on **Standard**, and press **Save**. Detail is kept with its art settings in your mod (in
    `source/studio/art/`, which the game never reads), and used each time Mod Studio reads its art again.

## Pixel art

Pixel art is drawn with sharp pixels: blended, its hard edges go soft. Below **Detail** and **Moves like**, **Pixel art:
keep its pixels sharp** chooses it. Mod Studio ticks it by itself for small art with hard edges, and when art looks like
pixel art (small, drawn in few colours) but is drawn smooth, a line under the tick says so. With **Pixel art** on, art
bigger than the Detail is made smaller by whole steps (every second or third pixel kept), so each of its pixels stays a
sharp square; draw pixel art at the size you want it in the game and leave Detail as it is.

**Clean edges**, under it, is for art drawn smooth: it colours the clear pixels round the art, so the game draws no dark
fringe where it blends the edges ([tutorial 7](07-art-png-frames.md#clean-edges-and-pixel-art)).

## Size or Detail?

They change different things:

- **Size** (with **-**, **+** and **Hero size**) is how tall Proto Blade stands in the game next to its heroes
  ([tutorial 4](04-game-body-and-size.md#compare-its-size)).
- **Detail** is how many pixels its frames keep. It never changes how tall it stands: the game draws it the same
  height at **Standard** as at **As drawn**. It changes only how sharp it looks when shown large, and how big its
  files are.

So change **Size** when it looks too big or too small, and **Detail** only when it looks soft where the game shows it
big. To draw at the game's own sizes from the start, see [how big to draw](04-game-body-and-size.md#how-big-to-draw).

## If something goes wrong

- **It looks soft or blurry in the game:** press **Detail** for **High**, or **As drawn**.
- **Pressing Detail changes nothing:** its art is no taller than that Detail (it's written as drawn), or it's already
  as small as packing needs.
- **"... may not all fit in the game's one picture of 4096×4096 pixels; fewer frames or smaller art would"**: even
  made smaller, there are too many different frames. Hold a pose longer instead of drawing it twice, or draw smaller.
- **There's no Detail:** Detail is for your own art. A game unit's body is drawn as the game draws it.
- **Pixel art looks blurry:** tick **Pixel art: keep its pixels sharp**.

## Where next

- [Timing and points](27-timing-and-points.md): when its attack hits, a shadow, its feet.
- [The file picker](29-file-picker.md): choosing art files without typing their path.
