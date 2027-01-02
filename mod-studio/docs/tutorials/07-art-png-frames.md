# 7. Your own art from PNG frames

## What you'll make

**Proto Marksman**, a ranged hero of Bog Raiders, drawn from a folder of plain **PNG pictures**: one folder per
animation, one picture per frame. Any paint program saves PNG, so this works whatever you draw with. Then **Grub the
Zombie**, an enemy, the same way. Mod Studio watches the folder: save a picture again and the stage shows it.

In Mod Studio, **Tutorials** at the top, then **Your own art: PNG frames**, runs these steps as a guided tutorial.

## Before you start

- The Bog Raiders mod ([tutorial 2](02-first-mod.md)) and the workbench ([tutorial 3](03-first-character.md)).
- Any paint program that saves PNG with transparency. Or use the example frames from the tutorials'
  [art folder](art/README.md): `proto-marksman`, the Pixel Prototype's gunslinger (free to change and use; in the
  guided tutorial, its first step copies it into your mod), and `grub-frames`, Kenney's zombie.

## Lay out the frames

1. In your mod's **`source`** folder (make it if there isn't one), make a folder for the character's art:
   `bog-raiders/source/proto-marksman`.
2. Inside it, make a folder per animation, named after it: `Idle` (every character needs it), `Walk`, `Attack`,
   `Hurt`, ... The same names as for Aseprite tags ([the list in tutorial 5](05-art-aseprite.md#draw-it-in-aseprite)).
   A folder of any other name (Proto Marksman's `Signal`, `marksman_reload`) works too: you set what it plays as in
   Mod Studio (step 9 below).
3. Save the frames of each animation in its folder as PNG pictures numbered in order: `0.png`, `1.png`, `2.png`, ...
   Any names ending in numbers work (`frame01.png`, `frame02.png`). Give every frame the same canvas size, with the
   feet near the bottom, and a transparent background.

   ```
   proto-marksman/
     Idle/     0.png 1.png 2.png 3.png 4.png 5.png
     Walk/     0.png 1.png 2.png 3.png 4.png 5.png 6.png 7.png
     Attack/   0.png 1.png 2.png 3.png
     Cast/     0.png ... 8.png
     Signal/   0.png 1.png 2.png 3.png 4.png
     Hurt/     0.png 1.png
     Dodge/    0.png ... 8.png
     Victory/  0.png
     Die/      0.png ... 8.png
   ```

   Loose pictures in one folder work too, grouped by the name before their number: `walk_01.png`, `walk_02.png`,
   `idle 1.png`.

PNG pictures have no frame rate, so the frames play at 12 a second. To change it, open the character's
`flipbook.json` in your mod (in `assets/units/<its id>Body/`, made when you use the frames) with a text editor and
change its `"fps"`, or set each animation's speed on its **Timing and points** page
([tutorial 27](27-timing-and-points.md#change-how-fast-it-plays)).

Two more ways of laying out PNG art are read too: a pack of named poses and a sprite sheet, both below.

## Make Proto Marksman

4. On Bog Raiders' page, press **New character**. Type the **Name** `Proto Marksman`, leave **Hero** picked and press
   **Make it**. The workbench opens with it wearing Gerald's body.

## Use the frames

5. Under **Body and animations**, press **Change**, then **My own art**.
6. Under **Found in the mod's source folder**, press **Use** beside `proto-marksman`. (For frames kept elsewhere, press
   **Browse…** and pick the folder, or one of its pictures, in the file picker ([tutorial 29](29-file-picker.md)); or
   type or paste the folder's whole path into the box at the top and press the **Use** beside it.)
7. The stage draws Proto Marksman from your frames, as tall as a game hero: the first time Mod Studio reads new art it
   sizes it so, and **Size** says **100%**. **Body and animations** says **Your art: proto-marksman** and **Watching
   proto-marksman (39 pixels tall)**.

   ![Proto Marksman drawn from PNG frames, as tall as a game hero](images/t07-png-frames.png)

8. Click its animations to play them, and press **Try it** to see it attack.
9. Under **Your animations**, each folder is listed by its name, with what it plays as in the game (`Idle` as **Idle**,
   `Hurt` as **Hurt**, marked **Guessed from its name**). `Signal`, a name of its own, keeps it until you press its
   **Plays as** and pick one of the game's animations; **Not used** leaves a folder out. [Tutorial
   5](05-art-aseprite.md#what-each-tag-plays-as) shows it step by step.

## Change it and watch

10. Open a frame in your paint program, change it and save it over the same file. Within a moment the stage shows
    it. Adding a picture (`Walk/8.png`) adds a frame; adding a folder (`Run/`) adds an animation.
11. Press **Save** on the workbench. Like any new hero, its things to look at ask for abilities at its levels
    ([tutorial 10](10-levels-and-abilities.md)), which a hero needs before its mod can be shared.

Unlike Aseprite and Krita files, a folder of frames isn't watched again the next time you open the character: to go on
drawing, use the folder again (**Change**, **My own art**, **Use**).

## An enemy: Grub the Zombie

An enemy is made the same way. Grub, Kenney's zombie, comes as PNG frames in the [art folder](art/README.md)
(`grub-frames`: `Idle`, `Walk`, `Attack` and `Hurt`); copy it into your mod's `source` folder.

12. On Bog Raiders' page, press **New character**. Type the **Name** `Grub the Zombie`, press **Enemy**, and read the
    line under it: an enemy is moved by the game's AI, and starts like an orc warrior.

    ![The New character dialog for an enemy](images/t11-new-enemy.png)

13. Press **Make it**. The workbench opens with Grub wearing an orc warrior's body. Press **Change**, **My own art**,
    and **Use** beside `grub-frames`. **Body and animations** says **Watching grub-frames (204 pixels tall)**.

    ![Grub drawn from PNG frames, as tall as a game hero](images/t07-grub-frames.png)

14. Look at **Size**: **100%**. Use **-** and **+** to make him a little bigger, as a zombie should be: press **+**
    once, and **Size** says **110%**. The line under the stage says **Your art is now 110% of a game hero's height.
    Hero size makes it as tall as one again.**

    ![Grub a little bigger than a game hero: Size 110%](images/t07-hero-size.png)

15. Press **Try it** to see him attack, then **Save**.

## A pack of named poses

Many free packs (Kenney's among them) come as one folder of poses named after what they show:
`character_zombie_idle.png`, `character_zombie_walk0.png` to `walk7`, `character_zombie_hit.png`, `duck`, `fallDown`...
Read as numbered frames, the walk poses still make a Walk, but `hit`, `duck` and `fallDown` are three animations of one
frame each. Read as **named poses**, you choose each animation's poses yourself, and how long each is held.

16. Use the folder `grub-poses` (from the [art folder](art/README.md)) as Grub's art, as in step 13.
17. Under **Body and animations**, press **Frames…**. The **Frames from your art** dialog shows **The pictures in
    grub-poses**: press **Named poses**. The poses are listed by their names (the name every file starts with,
    `character_zombie_`, left off), and **Animations** lists what the pack makes by itself: one animation per run of
    poses (`walk` is walk0 to walk7), those the game plays first.
18. Type each animation's poses, separated by commas:
    - `idle` for Idle; `walk0-7` for Walk (a run of numbered poses);
    - `attack1*2, idle` for Attack: attack1 held for two frames, then idle;
    - a new animation named `die` with `hit, duck*2, fallDown`: Grub is hit, ducks for two frames and falls.

    Type a name and its poses in the last row and press **Add** to add one; **Remove** takes one out. A word naming no
    pose is said under its box, and nothing changes until it reads. Each change is read in at once (the stage shows
    it), and **Undo** on the workbench takes it back. **Back to the art's own animations** forgets what you typed.
19. Press **Done**. Under **Your animations**, each typed animation is listed by the name you gave it, with what it
    plays as (`die` as **Death**); [tutorial 5](05-art-aseprite.md#what-each-tag-plays-as) shows how to change it.

## A sprite sheet

A sprite sheet is one PNG holding every frame in a grid. Mod Studio cuts it by its frame size (or by how many frames
across and down), and each animation is a row, or the frames you pick.

20. Use the picture `grub-sheet.png` (from the [art folder](art/README.md)) as Grub's art: press **Browse…** in the
    **My own art** dialog and pick the PNG itself.
21. Press **Frames…** and tick **Cut it into frames as a sprite sheet**. Mod Studio guesses the grid; for Grub's sheet
    it is right: **Frame size 96 by 128**, **9 across and 5 down**. The preview draws the cut over the sheet, each frame
    numbered from 1, left to right and row by row. Change the **Frame size**, **across** and **down**, **Margin** (empty
    pixels round the sheet) and **Gap** (empty pixels between frames) until the lines sit between the frames.
22. Under **Animations**, each row of drawn frames is an animation at first (`grub-sheet 1` to `grub-sheet 5`). Type
    your own by frame numbers, as for poses: `1` for idle, `37-44` for walk, `5, 4*2, 31` for die.

A sheet exported with its data file, as TexturePacker writes one (`hero.png` with `hero.json`, the JSON hash or array),
needs no grid: pick the PNG or the JSON, and each animation is the frames sharing a name (`walk_01`, `walk_02`, ... is
Walk), trimmed or turned frames put back as they were drawn. **Frames…** outlines its frames, and animations can be
typed from them by name or number too. Aseprite's sheet export is [in tutorial
5](05-art-aseprite.md#a-sprite-sheet-exported-from-aseprite).

The sheet, its JSON and the posed pictures are watched like any other art: save them again and the stage shows it.

## Clean edges and Pixel art

Under **Body and animations**, beside the size and detail:

- **Clean edges** (on for new art) colours the clear pixels round the art with the colours beside them. Many paint
  programs save clear pixels black (Kenney's pictures do), and the game blends a picture's edge with them, which draws a
  dark fringe round the character; with **Clean edges** on it draws clean.
- **Pixel art: keep its pixels sharp** draws the art with sharp pixels instead of blended ones. Mod Studio decides it
  for small art with hard edges; tick it or untick it to choose. When art looks like pixel art (small, few colours) but
  is drawn smooth, a line under the tick says so.

## Recolour it

Your art's colours can be swapped in Mod Studio without painting, so one drawing makes several characters: an enemy in
red, another in blue. Your art's files aren't changed, and pixel art keeps its sharp pixels.

23. Open Proto Marksman on the workbench. In the body panel, under where the body comes from, a card says **Colours: as
    you drew them**. Press **Recolour**: the body panel widens and lists your art's colours, each with how much of the
    art it covers (his white covers most of him) and, beside it, the colour it is drawn in now.
24. Click that colour beside his white: the colour picker opens under it. Pick a green, and the stage draws him green at
    once. Or type a colour such as `#5ccc5c` in the box beside it and press Enter; **×** puts a colour back.

    ![Recolour on Proto Marksman: his white swapped for a green](images/t07-recolour.png)

25. **The other colours** turns every colour you haven't swapped: **Hue** round the colour wheel, **Saturation**
    stronger or greyer, **Brightness** lighter or darker, each with **−** and **+** or typed, as for a game body
    ([tutorial 48](48-recolour-a-game-body.md)). A colour you swapped stays the one you picked.
26. **Art colours again**, beside **Done**, puts your art's own colours back. Each change is one step of **Undo**.
27. With Proto Marksman saved, press **Save as a recoloured copy**. Mod Studio makes **Proto Marksman recoloured**, a new
    character drawn from the same art in these colours on a body of its own, and Proto Marksman goes back to the colours
    he had when you pressed **Recolour**. Swap other colours and press it again for another.

    ![The copy made, Proto Marksman back to his own colours](images/t07-recoloured-copy.png)

The colours are kept in your mod (`source/studio/art/<its body>.json`) and written into the body's frames each time the
art is read. Painted art, with many colours, lists a handful of ranges of alike colours instead: swapping one moves every
colour in it, keeping its shading.

## If something goes wrong

- **"there is no idle animation, which every character needs":** no folder plays as **Idle**. Set one to it under
  **Your animations**, or name a folder `Idle` or `Stand`.
- **"in ..., frame 3 of Walk is missing; the frames after it move up":** a number was skipped. Rename the pictures so
  their numbers follow on.
- **"the picture ... is an interlaced PNG":** save it again without interlacing (an option in the PNG save window).
- **"the picture ... is cut short":** it was still being written. Mod Studio tries again by itself.
- **The feet slide between animations:** pictures of different sizes are lined up by their bottom middle. Use one
  canvas size for every frame.
- **"die names “hitt”, which isn't a frame of the art, so it is left out":** a typed animation names a pose or frame the
  art hasn't. Press **Frames…** and fix the word (the poses' and frames' names are listed above the animations).
- **"No frame fits the sheet with this grid":** the frame size is bigger than the sheet, or the margin too wide.
- **A dark line round the character:** tick **Clean edges**.
- **"save Proto Marksman first: the copy is made from its saved files":** press **Save**, then **Save as a recoloured
  copy** again.

## Where next

- [Animations and stand-ins](08-animations.md).
- [Hero or enemy](11-hero-or-enemy.md): what changes for an enemy like Grub.
- [Effects and projectiles](38-effects-and-projectiles.md) and [rays](55-rays-lightning-and-particle-shots.md): shots
  for Proto Arcanist and Proto Marksman.
