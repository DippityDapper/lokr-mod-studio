# 5. Your own art from Aseprite

## What you'll make

Proto Blade drawn with your own art from one **Aseprite** file, where each **tag** is one of its animations. Mod Studio
reads the file itself and watches it: each time you save in Aseprite, the stage shows the change within a moment.
Players never need Aseprite: Mod Studio makes the game's own frames from your file.

In Mod Studio, **Tutorials** at the top, then **Your own art: Aseprite**, runs these steps as a guided tutorial.

## Before you start

- Proto Blade on the workbench ([tutorial 3](03-first-character.md)).
- Aseprite, to draw. Or use the example file `proto-blade.aseprite` from the tutorials' [art folder](art/README.md):
  the Pixel Prototype's hero with a jade sword, free to change and use (in the guided tutorial, its first step copies it
  into your mod for you).

## Draw it in Aseprite

1. Make a new sprite (File > New) with room for your character and its widest pose, such as 500 by 600 pixels for a
   character about 400 pixels tall, or 96 by 84 for a pixel-art one like Proto Blade
   ([how big to draw](04-game-body-and-size.md#how-big-to-draw)). Use a transparent background: it stands on the
   battlefield.
2. Draw it standing in the first frame, feet near the bottom of the canvas.
3. Add frames for each animation one after another (Frame > New Frame), all on the same canvas.
4. Select the frames of each animation in the timeline and make a tag over them (Frame > Tags > New Tag). Name each
   tag after the animation it is:

   | Name the tag | It becomes |
   |---|---|
   | `Idle` or `Stand` | standing, the one every character needs |
   | `Walk` | walking |
   | `Run` | running |
   | `Attack` | attacking |
   | `Attack 2` or `Special` | a special attack |
   | `Cast` or `Spell`, `Cast 2` to `Cast 4` | casting a spell |
   | `Hurt`, `Hit` or `Damage` | being hit |
   | `Death`, `Die` or `Dead` | dying |
   | `Dodge` | dodging |
   | `Victory`, `Win` or `Cheer` | winning |
   | `Talk` or `Speak` | talking |
   | `Appear` or `Spawn` | appearing |
   | `Fidget` | an idle's occasional extra |

   Capitals, spaces and marks don't matter (`walk`, `WALK` and `Walk` are the same). [Tutorial 8](08-animations.md)
   says what each one is for. Frames in no tag are left out.

   A tag of any other name works too (`blade_breathe_loop`, `Spin`, a name in your own language): you set what it
   plays as in Mod Studio ([What each tag plays as](#what-each-tag-plays-as), below).
5. Set each frame's duration as you like (right-click a frame, Frame Properties): Mod Studio keeps the timing.
   A tag's direction (forward, reverse, ping-pong) plays as Aseprite plays it.
6. *Optional:* mark its feet with a slice (the slice tool) named `feet`. Without one, Mod Studio puts its feet at the
   middle of its lowest pixels in the idle animation, which is usually right (Proto Blade's file has no slice).
7. Save it as an `.aseprite` file in your mod's **`source`** folder: `bog-raiders/source/proto-blade.aseprite`, inside
   your mod's folder (its path is on the mod's page, under its name; make the `source` folder if there isn't one). The
   game never reads that folder, so your art files can live there, and Mod Studio lists the art it finds in it.

Layers you hide, reference layers, layers whose name starts with `_` or with the word `ref` (`_sketch`, `Ref
layer`), and a Background layer that's only one colour are all left out of the game's frames.

## Use it in Mod Studio

8. Open Proto Blade on the workbench. Under **Body and animations**, press **Change**.
9. Press **My own art**. The **Your own art** window opens.
10. Under **Found in the mod's source folder**, press **Use** beside `proto-blade.aseprite`.

    ![Your own art: a path box, and the art found in the mod's source folder](images/t05-art-dialog.png)

    Art kept somewhere else works too: press **Browse…** and pick the file in the file picker
    ([tutorial 29](29-file-picker.md)), or type or paste its whole path into the box at the top (**Your art's file or
    folder**) and press the **Use** beside it.
11. The stage draws Proto Blade with your art, sized as tall as a game hero. **Body and animations** now says **Your
    art: proto-blade.aseprite** and **Watching proto-blade.aseprite (40 pixels tall): save it and the stage
    updates.**

    ![Proto Blade drawn from its Aseprite file](images/t05-own-art.png)

12. Click its animations in the list: each tag is there, under the name Mod Studio gives it, with **Loops** for the
    ones the game repeats, or how long it lasts.

## What each tag plays as

The game plays its own animations by name: Idle while it stands, Walk as it moves, Attack, Hurt and the rest
([tutorial 8](08-animations.md)). Each tag plays as one of them, whatever you named it.

13. In **Body and animations**, under **Your animations**, each tag is listed as you named it, with **Plays as** and
    what it plays as in the game. A tag named after the game's animation, or an everyday name, plays as that: `Hurt`
    plays as **Hurt**, marked **Guessed from its name**. A tag with a name of your own keeps it (**Its own name**):
    Proto Blade's `Spin` and `Slam` are two, played only by an ability that names them (its Example's Cyclone Slash
    and Earthshatter do).

    To try it, use the example file `proto-blade-odd-names.aseprite` instead of `proto-blade.aseprite` (**Change**,
    **My own art**): its tags have names an animator might give them, such as `blade_breathe_loop`, `blade_dash` and
    `blade_big_swing`.
    Until one of them plays as **Idle**, the panel says there is no idle animation, and the stage has no body to draw.
14. Press the **Plays as** button of `blade_breathe_loop`. Pick **Idle**. The other choices: the game's animations
    (**More…** at the end of them has the facing variants, a still pose and moods), **Its own name**, and **Not used**,
    which leaves the tag out of the game's frames. Beside each animation another tag already plays as, it says which.

    ![The Plays as choices of blade_breathe_loop](images/t05-plays-as-choices.png)

15. Proto Blade stands on the stage again, breathing: its new **Idle** plays. Set `blade_dash` to **Walk** and
    `blade_big_swing` to **Attack** the same way. The stage and your mod follow each choice at once, and Mod Studio
    keeps them (by the tag's name) when you save in Aseprite again.

    ![Your animations: each tag with what it plays as](images/t05-plays-as.png)

16. It works the other way round too. Under **The game's animations**, each of the game's animations says which tag it
    comes **From**. Press that button on **Special attack** and pick `blade_big_swing`: one tag can play as two
    animations, here both attacks. **Nothing** leaves it to the game's stand-in ([tutorial 8](08-animations.md)).

If you rename a tag in Aseprite, Mod Studio can't know which one it was: **Your animations** shows the old name with
what it played as, and **Pick another** gives that choice to the renamed tag (**Forget** drops it). Only capitals,
spaces and marks changed (`Blade Big Swing` for `blade_big_swing`) is the same name.

## Change it and watch

17. Leave Mod Studio open and change something in Aseprite: a colour, a frame. Save it (Ctrl+S).
18. Within a moment the stage shows the change, and the panel says **Updated ... s after you saved.** Keep drawing and
    saving: Mod Studio follows every save.
19. Is it too big or too small next to the game's units? Use **Size** and **Hero size** ([tutorial
    4](04-game-body-and-size.md#compare-its-size)).
20. Press **Save** on the workbench. Its frames are already in your mod, as the game reads them: Mod Studio writes
    them each time it reads your file (`assets/units/ProtoBladeBody/`, a folder of numbered pictures per animation).
    Save writes the rest of its files and notes where its art file is, so Mod Studio watches it again the next time
    you open it.

## A sprite sheet exported from Aseprite

The `.aseprite` file is the best thing to use: Mod Studio reads its layers, tags and slices straight from it. If you
keep a sheet instead (or a friend sends you one), Aseprite's own **File > Export Sprite Sheet** works too. The example
is a second hero, **Proto Arcanist**, the Pixel Prototype's magic hero, exported this way (`proto-arcanist.png` and
`proto-arcanist.json` in the tutorials' [art folder](art/README.md)); the effects tutorials have it cast their spells.

1. In the export window, under **Output**, tick **JSON Data** (Hash or Array, either is read), and under it **Tags**
   and **Slices**. Hide guide and reference layers first: a sheet is one flat picture, so nothing in it can be left out
   afterwards. **Trim** and **Packed** are fine.
2. Save the PNG and the JSON with one name side by side, in a folder of their own in your mod's `source` folder:
   `bog-raiders/source/proto-arcanist/`, holding `proto-arcanist.png` and `proto-arcanist.json`.
3. On Bog Raiders' page, press **New character**, type `Proto Arcanist`, leave **Hero** picked and press **Make it**.
4. On its workbench, **Change**, **My own art**, and **Use** beside the folder `proto-arcanist` under **Found in the
   mod's source folder** (or **Browse…** to it). Typing the whole path of the PNG or the JSON in the box at the top
   and pressing the **Use** beside it works too; in the file picker, a PNG picked on its own is read with the rest of
   its folder, so pick the folder there. Each tag is an animation, as in the file (Proto Arcanist's `Idle`, `Walk`,
   `Attack`, `Cast`, `Nova`, `Pull`, `Hurt`, `Dodge`, `Victory` and `Die`; `Nova` and `Pull` keep names of their own),
   with its frames' durations, its direction and a `feet` slice if it has one; trimmed frames are put back where they
   were drawn. **Body and animations** says **Watching proto-arcanist (40 pixels tall)**. **Frames…** outlines the
   frames on the sheet and lets you type animations of your own from them.

   ![Proto Arcanist drawn from Aseprite's sprite sheet export](images/t05-sprite-sheet.png)

5. Press **Save**. Its things to look at ask for abilities at its levels, as Proto Blade's did:
   [tutorial 10](10-levels-and-abilities.md) gives a hero some (a hero without them can't be shared, [tutorial
   49](49-share-this-mod.md)).

Saving the export again updates the stage, as saving the file does.

## Clean edges and Pixel art

Under **Body and animations**, beside the size and detail, **Clean edges** colours the clear pixels round your art (on
for new art: no dark fringe where the game blends its edges), and **Pixel art: keep its pixels sharp** draws it with
sharp pixels. Aseprite art is often pixel art: Mod Studio decides it for small art with hard edges, and says so when art
looks like pixel art but is drawn smooth. [Tutorial 7](07-art-png-frames.md#clean-edges-and-pixel-art) has both.

## If something goes wrong

- **"there is no idle animation, which every character needs":** no tag plays as **Idle**. Set one to it under **Your
  animations** (its **Plays as**), or name a tag `Idle` or `Stand`.
- **"... was set to play as ..., but the art has no animation of that name now":** a tag was renamed or taken out.
  Under **Your animations**, press **Pick another** on its old name and pick the tag it is now.
- **"... comes from both ... and ...":** two tags play as the same animation, and only the second is used. Set one of
  them to play as something else.
- **"the Aseprite file ... isn't complete":** Aseprite was still writing it. Mod Studio tries again by itself.
- **A part of it is missing:** that layer is hidden, a reference layer, or named with `_` or `ref`. Show or rename it.
- **It is drawn the size of the whole canvas, with a coloured box:** the Background layer is painted on, so it's
  kept. Make it a normal layer, or hide it.
- **A layer looks different from Aseprite:** blend modes other than Normal are drawn as Normal for now.
- **The panel says "... notes about it":** Mod Studio has something to tell you about the file; most are harmless.
- **A sheet's guide layer shows on the character:** it was exported into the sheet. Hide it in Aseprite and export
  again (or use the `.aseprite` file).
- **"the sprite sheet data ... names the picture ..., which isn't beside it":** keep the PNG the JSON names (its
  `"image"`) in the same folder.

## Where next

- [Your own art from Krita](06-art-krita.md), or [from PNG frames](07-art-png-frames.md).
- [Animations and stand-ins](08-animations.md).
