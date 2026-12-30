# 27. Timing and points

## What you'll make

On Proto Blade's **Timing and points** page: its attack landing on the frame you choose, its spells starting from its
hand, a soft shadow under its feet, feet that stay on the ground, and one picture of all its animations to check or
share.

In Mod Studio, **Tutorials** at the top, then **Timing and points**, runs these steps as a guided tutorial.

## Before you start

- Proto Blade drawn from its Aseprite file ([tutorial 5](05-art-aseprite.md)), or from [Krita](06-art-krita.md),
  [Photoshop](26-art-photoshop.md) or [PNG frames](07-art-png-frames.md). A game unit's body is only shown here.

## Open the page

1. Open Proto Blade on the workbench. In **Body and animations**, click **Attack**: it plays on the stage.
2. Press **Timing and points**, under **Change** in the same panel. The page opens on the animation you clicked, and
   beside its heading it says **Drawn from proto-blade.aseprite, read again each time you save it**.

   ![Proto Blade's timing and points, playing its Attack](images/t27-page.png)

3. Look round it. **Animations** on the left, each with its frames, speed and the frame it hits on (**Attack** says
   **8 frames, 10 a second, hits on 5**). They are the game's animations your art plays as ([tutorial
   5](05-art-aseprite.md#what-each-tag-plays-as)), and those of names of their own (Proto Blade's **Spin** and
   **Slam**); one of your animations whose name reads otherwise is named under it (**Death**: **From “Die”**), and one
   set to play as two (Attack and Special attack) is listed for each, with a timing of its own for each. The stage in
   the middle: Proto Blade beside the enemy it's tried against (in these pictures the game's characters and tiles are
   stand-ins). Its details on the right, and the timeline at the bottom.

There is no Save button: changes are in your mod at once (and in the game, when it's connected), so they leave Proto
Blade as saved as it was: the workbench doesn't count them as changes to save. **Back to Proto Blade**, at the top left,
returns to the workbench; in the tutorial, its last step ticks itself off once you are back there.

## Choose the frame it hits on

| Line | What the fight does on that frame |
|---|---|
| **Starts** | knows the move has begun |
| **Hits** | the damage lands, and the shot or the spell's effect starts |
| **Ends** | goes on to the next thing: it waits for this |

At first an attack starts on its first frame, hits on its middle one and ends on its last, as the game does. An
animation the game loops, such as **Idle**, has none of these lines: the fight waits for nothing in it, so **Timing of
Idle** says there are no markers to drag, and only its speed changes (step 8).

4. Press **Pause**. The frame showing holds. Step with the arrows beside the button, or click a frame's picture. The
   line under the stage says what happens on it, such as **Frame 5: Hits.**, and a frame that hits hurts the enemy.
5. Find the frame where Proto Blade's blow lands. Drag the red marker on the **Hits** line onto it (or click the
   **Hits** line above that frame). The line under the stage says **Hits is on frame ... now.** (frame 7 in the
   picture).

   ![The Hits marker moved, its frame held](images/t27-hit-moved.png)

6. Press **Play**: the enemy is hurt on that frame now, and two rings flash, where its shots start and where hits land.
7. Press **Try the attack** at the top right: it uses its basic attack as the fight plays it, and the line under the
   stage ends **The damage landed on frame ....** An attack that can't be used up close (a bow's, such as Asra's) says
   **Orc Warrior is too close, 1 hex away: this ability can only be used 2 or more hexes away** instead: drag the
   enemy a hex or two further away and try again.

Markers stay where the fight hears them (**Hits** and **Ends** never on the first frame, **Hits** never after
**Ends**): one dropped elsewhere goes to the nearest frame that works, and the line says so. To hit twice, hold Shift
and click the **Hits** line over a second frame. **Back to the usual timing**, under **Timing of Attack**, undoes it.

An animation can fire events of your own too, for abilities to time things by (a second hit, a sound, a flash). Under
**Timing of Attack**, type a name in **An event of your own** (**Swing**: a letter, then letters, digits and _) and
press Enter: it goes on the frame showing, on a line of its own in the timeline, dragged like the others. In an
ability's Advanced view, actions under **at its animation's own events** (the game's `OnAbilityCustomEvent`) run on
it, its name in `%customEvent`.

## Change how fast it plays

8. Beside **Speed** in the timeline, press **-** or **+**: Attack plays a frame a second slower or faster, and the line
   says **Attack plays at ... frames a second now.** Each animation has its own speed. Yours is kept over the art's
   when you save the art again; **Use the art's speed**, under **Timing of Attack**, goes back to the art's.
   For a speed of your own, type it in **Type a speed** under **Timing of Attack** and press Enter: decimals such as
   **7.5**, and past the buttons' 60 up to 240 frames a second (the game skips frames past 60). Anything else is
   refused with the reason under the box.

## Place where effects start and land

The rings on Proto Blade are its points, listed under **Where effects start and land**:

| Point | What the game does there |
|---|---|
| **Head** | words and status icons float up from here |
| **Chest** | hits and most effects land here |
| **Cast point** | shots and spells start here |
| **Feet** | effects on the ground start here |

9. Drag **Cast point** on the stage onto Proto Blade's hand. Drag **Head** to the top of its head: the line says **The
   Head point is where you put it now.**
10. To add a point of your own for your mod's effects, such as a sword's tip, type `Tip` in **New point's name** and
    press **Add**. It appears in the middle of the frame: drag it into place. **Put them back** returns the game's
    places and takes your own points away. A game ability may start from a point of another body's (the Arcane Ray
    from the Arcane Mage's **RayPoint**): the workbench's **Add a RayPoint point** opens this page with it added
    ([tutorial 10](10-levels-and-abilities.md#when-its-body-lacks-what-an-ability-needs)), and **Add the Hits moment**
    puts a moment an ability waits for back on its animation.

In Aseprite you can place them in the art instead: a slice named `head`, `chest` or `cast` (or `point: Tip`).

## Shadow, feet and onion skin

11. Under **Ground shadow**, tick **Draw a shadow under the feet**: a soft shadow is drawn into every frame but the
    portraits, as the game's units have. **-** and **+** beside **Size: 100%** make it smaller or bigger.
12. **Feet on the ground** says whether its feet stay on the ground line in every standing frame, or which frames are
    off and by how much (**... frames 2 to 3: the feet are 5 pixels above the line**). Fix it in your art, or tick
    **Put the feet on the ground line when the art is read**. Jumps, deaths and dodges are left as they are. The
    workbench's list of things to look at says it too ([tutorial 12](12-saving.md)), with **Line up the feet**.
13. Under **Onion skin**, tick **Show the frames before and after**. While a frame is held, the frame before shows in
    orange and the frame after in teal, so you see how much moves between them.

## Bigger, smaller, moved, turned or faded

One animation can be drawn otherwise than the art has it, without drawing it again: an Attack that lunges further
forward, a Death that lies lower, a Cast that glows half see-through.

14. Pick **Attack** on the left. Under **Attack: size, place, turn**, type **120** in **Size (%)** and press Enter: its
    Attack is drawn a fifth bigger, round its feet, and the stage plays it so.
15. **Right (pixels)** and **Up (pixels)** move it (a negative number moves it left or down), **Turn (degrees)** turns
    it clockwise round its feet, and **Shows (%)** fades it (100 shows all of it). Each is typed, or changed by dragging
    its words left or right: the number follows the mouse, and the change is written when you let go.
16. Each change is written into the animation's frames, so the game plays it the same way, and is one step of **Undo**
    on the workbench. **Put it back** draws it as your art has it again. Idle moved still stands where it stands: its
    feet stay where its art puts them, only the picture moves.

## A picture of every animation

17. Under **Picture of every animation**, press **Make the picture**. It says **Saved in your mod as
    source/contact-sheets/ProtoBladeBody.png**: every frame of every animation, numbered, with green, red and
    blue marks on the frames that start, hit and end. The game never reads the `source` folder.

    ![The picture of every animation of Proto Blade](images/t27-contact-sheet.png)

    Its rows are named after its animations, as Mod Studio names them: **IDLE**, **ATTACK**, **DEATH**, **DODGE**,
    **SLAM**, **CAST**, **SPIN**, **HURT**, **VICTORY** and **WALK**, each with its frames and frames a second. The
    poses its hero's page adds for the fight's portraits ([tutorial 31](31-hero-page.md)) aren't on it: they are no
    animation.

## If something goes wrong

- **"This needs the art it was drawn from. Pick the art again on the workbench to use it."**: the shadow and the feet
  are drawn when the art is read. Press **Change** under **Body and animations** and pick its art again.
- **"Its timing and points are the game's own and can't be changed here."**: it has a game unit's body. Give it your
  own art to change them.
- **"The settings file can't be read"**: `flipbook.json`, in its frames' folder
  (`assets/units/ProtoBladeBody/`), has a mistake, usually from changing it by hand. Nothing here changes until
  it's fixed or taken away.

## Where next

- [Animations and stand-ins](08-animations.md), or [big art and Detail](28-big-art-and-detail.md).
