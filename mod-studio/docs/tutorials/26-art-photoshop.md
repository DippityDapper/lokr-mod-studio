# 26. Your own art from Photoshop

## What you'll make

Proto Blade drawn with your own art from one **Photoshop** file (`.psd`, or `.psb` for very big ones), where each
**group** named after an animation is one of its animations and the layers in it are its frames. Mod Studio reads the
file itself and watches it: each time you save in Photoshop, the stage shows the change within a moment. Players never
need Photoshop: Mod Studio makes the game's own frames from your file.

In Mod Studio, **Tutorials** at the top, then **Your own art: Photoshop**, runs these steps as a guided tutorial.

## Before you start

- Proto Blade on the workbench ([tutorial 3](03-first-character.md)).
- Photoshop, to draw. Or use the example file `proto-blade.psd` from the tutorials' [art folder](art/README.md): groups
  `Idle`, `Walk 10fps`, `Attack (20 fps)` (two of its frames with times in their names), `Hurt` and `Cheer`, with a
  white `Background`, a `Shadow`, a hidden `feet` layer and a reference layer `_ref`, all left out (in the guided
  tutorial, its first step copies it into your mod).

## Draw it in Photoshop

1. Make a new document with room for your character and its widest pose, such as 500 by 600 pixels for a character
   about 400 pixels tall, or 96 by 84 for a pixel-art one like Proto Blade
   ([how big to draw](04-game-body-and-size.md#how-big-to-draw)). Hide or delete the white Background layer: it stands
   on the battlefield.
2. Make a group at the top of the Layers panel for each animation and name it after the animation: `Idle` (or
   `Stand`, the one every character needs), `Walk`, `Attack`, `Hurt`, `Death`, `Cast`... The same names as Aseprite's
   tags ([tutorial 5](05-art-aseprite.md)); capitals, spaces and marks don't matter.
3. Put each frame on a layer of its own inside its animation's group. The frames play bottom to top, or in the order
   of numbers at the end of the layers' names (`walk 1`, `walk 2`...). Every layer in an animation's group is a frame,
   even hidden ones, so you can keep only the frame you're drawing showing.
4. A frame made of several layers (a body and an arm) is a group inside the animation's group.
5. Add the speed to the group's name if it isn't 12 frames a second: `Walk 10fps`. One frame can last longer:
   `windup (200ms)` at the end of its layer's name.
6. Optional: add a layer named `feet` with a short line under its feet, where it stands. Without one, Mod Studio
   finds its feet in Idle.
7. Layers outside the animation groups are left out, and so are layers named like `_sketch` or `ref`: keep your
   references there. A top-level group of any other name (`blade_breathe_loop`), beside groups named after animations,
   is left out too until you set what it plays as in Mod Studio (step 6 below); a group whose name ends in a speed
   (`blade_breathe_loop 8fps`) is always an animation.
8. Save the file in your mod's folder, in a folder named `source` (make it if it isn't there). The game never reads
   that folder, and Mod Studio lists the art it finds in it.

## Use it as the body

1. On the workbench, click **Change** beside the body.
2. Click **My own art**.
3. Pick your `.psd` file from the art found in the source folder, or click **Browse…** to find it
   ([tutorial 29](29-file-picker.md)). Each group becomes an animation, and Proto Blade stands on the stage in your art.

   ![Proto Blade drawn from its Photoshop file](images/t26-photoshop.png)
4. Too big or too small? **Hero size** makes it as tall as a game hero; **-** and **+** fine-tune it.
5. Change something in Photoshop and save (Ctrl+S). Within a moment the stage shows the change.
6. Click each animation to check it. One you haven't drawn yet says so, and the game plays another in its place.
   Under **Your animations**, each group is listed by its name, with what it plays as (**Plays as**): a group named
   after an animation plays as that, a group of another name is **Not used** (or keeps its own name, when its name
   ends in a speed) until you pick one of the game's animations for it ([tutorial
   5](05-art-aseprite.md#what-each-tag-plays-as)).
7. Click **Save**. Your frames go into your mod as PNG files the game reads.

## Clean edges and Pixel art

**Clean edges** under **Body and animations** (on for new art) colours the clear pixels round the art, so the game draws
no dark or light fringe where it blends the edges, and **Pixel art: keep its pixels sharp** draws it with sharp pixels
([tutorial 7](07-art-png-frames.md#clean-edges-and-pixel-art)). A layer exported from Photoshop as a sprite sheet
(TexturePacker's JSON beside it, or a PNG of frames in a grid) is read too ([tutorial
7](07-art-png-frames.md#a-sprite-sheet)).

## If something goes wrong

- **"there is no idle animation, which every character needs":** no group plays as **Idle**. Set one to it under
  **Your animations**, or name a group `Idle` or `Stand`.
- **A layer is missing:** it is outside the animation groups, or named with `_` or `ref`. Move or rename it.
- **It is drawn the size of the whole canvas, with a coloured box:** the bottom layer fills the canvas and is painted
  on, so it's kept. Hide it.
- **The file isn't read:** only RGB and Grayscale files at 8 or 16 bits are read. Image > Mode turns a file into one.
- **A shadow, stroke or glow is missing:** layer styles aren't drawn yet. Layer > Rasterize > Layer Style draws them
  into the layer.

## Where next

- [Your own art from Aseprite](05-art-aseprite.md), [from Krita](06-art-krita.md) or [from PNG
  frames](07-art-png-frames.md).
- [Animations and stand-ins](08-animations.md).
