# 6. Your own art from Krita

## What you'll make

Proto Blade drawn with your own art from **Krita**, in either of two ways: **one Krita file per animation** in a folder
(`Idle.kra`, `Walk.kra`, `Attack.kra`), or **one Krita file with storyboard scenes**, a scene per animation. Mod
Studio reads Krita's own files and watches them: save in Krita, and the stage shows the change within a moment.
Players never need Krita.

In Mod Studio, **Tutorials** at the top, then **Your own art: Krita**, runs these steps as a guided tutorial.

## Before you start

- Proto Blade on the workbench ([tutorial 3](03-first-character.md)).
- Krita 5 or later, to draw. Or use the example files from the tutorials' [art folder](art/README.md): the folder
  `proto-blade-krita` (one file per animation) and `proto-blade-storyboard.kra` (storyboard scenes), Proto Blade drawn
  in Krita from the Pixel Prototype's frames (in the guided tutorial, its first step copies the folder into your mod).

Draw it one of the two ways below, then use the art in Mod Studio.

## Way 1: one file per animation

1. In your mod's **`source`** folder (make it if there isn't one), make a folder for your character's art:
   `bog-raiders/source/proto-blade-krita`. The game never reads `source`, and Mod Studio lists the art it finds there.
2. In Krita, make a new image with a transparent background, big enough for its widest pose (such as 500 by 600
   pixels for a character about 400 pixels tall, or 96 by 84 for a pixel-art one like Proto Blade:
   [how big to draw](04-game-body-and-size.md#how-big-to-draw)).
3. Draw it standing, feet near the bottom, and save it in that folder as **`Idle.kra`**. A still picture is fine for
   standing; an animation works too.
4. Make the next animation as its own file with the same canvas size: animate it with Krita's animation timeline
   (each keyframe a picture; a keyframe held over several frames stays for that long), set its frame rate and its
   start and end frames in Krita's Animation docker, and save it as **`Walk.kra`**.
5. Do the same for each animation it needs: **`Attack.kra`**, **`Hurt.kra`**, ...

   The file's name says which animation it is, as for Aseprite tags: `Idle` or `Stand`, `Walk`, `Run`, `Attack`,
   `Special`, `Cast`, `Hurt`, `Death`, `Dodge`, `Victory`, `Talk`, `Appear`, `Fidget` ([the full list in tutorial
   5](05-art-aseprite.md#draw-it-in-aseprite)). Capitals, spaces and marks don't matter. A file of any other name
   (`blade_idle_v2.kra`) works too: you set what it plays as in Mod Studio (step 5 below).

## Way 2: storyboard scenes in one file

1. In one Krita file, animate all its animations one after another along the timeline.
2. Open Krita's **Storyboard** docker (Settings > Dockers > Storyboard) and add a scene for each animation, over its
   frames. Name each scene after its animation: `Stand` (or `Idle`), `Walk`, `Attack`, ... (or any name, and set what
   it plays as in Mod Studio).
3. *Optional:* keep each animation in a top-level group named like its scene. For that scene, only that group is
   drawn.
4. Save it in your mod's `source` folder: `bog-raiders/source/proto-blade-storyboard.kra`.

## Use it in Mod Studio

1. Open Proto Blade on the workbench. Under **Body and animations**, press **Change**, then **My own art**.
2. Under **Found in the mod's source folder**, press **Use** beside the folder `proto-blade-krita` (way 1) or the
   file `proto-blade-storyboard.kra` (way 2). Art kept somewhere else: press **Browse…** and pick it in the file picker
   ([tutorial 29](29-file-picker.md)), or type or paste its whole path into the box at the top and press the **Use**
   beside it. For way 1, give the folder, not one of its files.
3. The stage draws Proto Blade with your art, and **Body and animations** says **Your art: proto-blade-krita** and
   **Watching proto-blade-krita (40 pixels tall): save it and the stage updates.**

   ![Proto Blade drawn from a folder of Krita files](images/t06-krita-files.png)

4. Click its animations in the list to play them.

   ![Proto Blade drawn from one Krita file with storyboard scenes](images/t06-storyboard.png)

5. Under **Your animations**, each file (way 1) or scene (way 2) is listed by its name, with what it plays as in the
   game. One with a name of your own keeps it until you press its **Plays as** and pick one of the game's animations,
   such as **Idle**; one file can also play as two (under **The game's animations**, its **From**). Mod Studio keeps
   your choices when you save in Krita again. [Tutorial 5](05-art-aseprite.md#what-each-tag-plays-as) shows it step by
   step.

## Change it and watch

1. Leave Mod Studio open, change a frame in Krita and save (Ctrl+S). Within a moment the stage shows it, and the
   panel says **Updated ... s after you saved.** In way 1, adding a new file to the folder (say `Death.kra`) adds the
   animation.
2. Press **Save** on the workbench. Its frames are already in your mod (Mod Studio writes them to
   `assets/units/ProtoBladeBody/` each time it reads your art); Save writes the rest of its files and notes where its
   art is, so Mod Studio watches it again next time.

## Clean edges and Pixel art

Krita saves clear pixels as they were painted, often black. **Clean edges** under **Body and animations** (on for new
art) colours them so the game draws no dark fringe round the character; **Pixel art: keep its pixels sharp** draws it
with sharp pixels. [Tutorial 7](07-art-png-frames.md#clean-edges-and-pixel-art) has both, and [tutorial
27](27-timing-and-points.md#bigger-smaller-moved-turned-or-faded) makes one animation bigger, smaller, moved, turned or
faded without drawing it again.

## What Krita features are read

- Paint layers, groups, opacity, clone layers, the animation timeline with held keyframes, storyboard scenes.
- **Left out:** a layer that only fills the canvas with one colour (a background), and the canvas's own background
  colour: your character stands on the battlefield.
- **Not drawn yet:** vector layers (convert them to paint layers in Krita), filter, fill and file layers; masks;
  blend modes other than Normal, which are drawn as Normal.

## If something goes wrong

- **"there is no idle animation, which every character needs":** set a file or scene to play as **Idle** under **Your
  animations**, or name a file `Idle.kra` or `Stand.kra`, or a scene `Stand` or `Idle`.
- **"... was set to play as ..., but the art has no animation of that name now":** a file or scene was renamed. Press
  **Pick another** on its old name under **Your animations**.
- **"the Krita file ... isn't complete":** Krita was still saving it. Mod Studio tries again by itself.
- **The frames are the size of the whole canvas:** a layer fills the whole canvas. If it's a background, hide it in
  Krita.
- **Files of different canvas sizes:** they're lined up by the bottom middle of their canvases. Use one canvas size
  to be sure the feet stay put.
- **A vector layer is missing:** convert it to a paint layer (right-click the layer, Convert, to Paint Layer).

## Where next

- [Your own art from PNG frames](07-art-png-frames.md).
- [Animations and stand-ins](08-animations.md).
