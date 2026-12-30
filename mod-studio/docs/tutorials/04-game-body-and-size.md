# 4. A game unit's body, and size

## What you'll make

Proto Blade wearing the body of one of the game's units: its look and all its animations, while its stats and
abilities stay its own. It's the quickest way to a character that looks finished. Then you learn how big a character is
drawn, and how to compare it with the game's own heroes.

## Before you start

- Proto Blade on the workbench ([tutorial 3](03-first-character.md)).

## Borrow a game unit's body

1. Open Proto Blade on the workbench. Under **Body and animations** it says **The body of Gerald**: a new hero starts
   with his.
2. Press **Change** beside it. Mod Studio asks **Where its body comes from**:
   - **A game unit's body**: the look and animations of one of the game's units, or of another mod's character.
   - **Repaint a game body**: a game unit's animations with its parts painted over by you
     ([tutorial 30](30-repaint-a-game-body.md)).
   - **My own art**: your drawings ([tutorials 5](05-art-aseprite.md) to [7](07-art-png-frames.md), and
     [26](26-art-photoshop.md)).

   ![Where its body comes from: a game unit's body, a repaint or my own art](images/t04-body-choice.png)

3. Press **A game unit's body**. A list of every unit opens, with a search box at the top.
4. Type part of a name, such as `orc`. The list narrows to the units whose name or id holds it. Each line shows the
   unit's name and where it comes from (**a hero of the game**, **a unit of the game**, or the mod it's from), after its
   level when the unit has several (**level 2 · a hero of the game**).

   ![Picking a game unit's body, searched for "orc"](images/t04-body-picker.png)

5. Click one, such as **Orc Archer**. The stage draws Proto Blade with that body at once, and the line under the stage
   says **It has the body of ... now.** The animation list now lists that body's animations.
6. Click a few animations to see them. When you're happy, press **Save**.

To go back to Gerald's body, press **Change** again and pick Gerald (`RLHumanGeraldLightSeekerLvl1`).

## Compare its size

7. Press **Size guide** above the stage. A see-through game hero stands on the stage near Proto Blade (**For size: a
   game hero**), to compare heights. For an enemy tried against a hero, the guide is one of the game's enemies instead.

   ![The size guide: a see-through game hero near Proto Blade](images/t04-size-guide.png)

   (In this picture Proto Blade already has its own art, from [tutorial 5](05-art-aseprite.md).)

8. Press **Size guide** again to take it away.

A game unit's body is always drawn at the game's own size. Your own art has a size you choose:

9. Once it has your own art (tutorials [5](05-art-aseprite.md) to [7](07-art-png-frames.md)), **Body and
   animations** shows **Size**, as a share of a game hero's height (**100%**: as tall
   as a game hero), with **-** and **+** to make it smaller or bigger, and **Hero size** to make it exactly a game
   hero's height.
10. The first time Mod Studio reads your art, it sizes it as tall as a game hero for you and says so: **Your art is
    read and stands ... pixels tall: it is sized as tall as a game hero (Size 100%)**. Press **+** or **-** and the
    line follows: **Your art is now 110% of a game hero's height. Hero size makes it as tall as one again.** Size
    always reads the same, after saving and reopening too, and **Undo** at the top takes a size change back.
11. For a size of your own, type it in the box beside **or type:** under the buttons (**250** for two and a half times
    a game hero's height, **37.5** for a little imp) and press Enter. It takes any size from 5% to 1000%, past the
    buttons' 10% to 400%; anything else is refused with the reason under the box (**1200 is more than 1000, the most
    it can be**), and the size stays as it was.

The size is saved with your art's frames, so the game draws your character exactly as tall as the stage does.

## How big to draw

- **Draw your character about 300 to 500 pixels tall**, about the size the game's own characters are drawn at.
  Smaller art works too, pixel art above all: the Pixel Prototype heroes of the tutorials' example art are about 40
  pixels tall, drawn with sharp pixels (**Pixel art**, [tutorial 7](07-art-png-frames.md#clean-edges-and-pixel-art))
  so they stay crisp when the game shows them large. Smooth art drawn small looks soft.
- Keep the same canvas size for all of a character's animations, with the feet near the bottom.
- Art drawn bigger is fine: Mod Studio makes its frames smaller for the game by itself, and **Detail** says how much is
  kept ([tutorial 28](28-big-art-and-detail.md)).
- All of a character's different pictures must fit together into one picture of 4096 by 4096 pixels. Mod Studio
  shrinks the frames until they do and says by how much; only art with a great many frames can still overflow, and a
  note says so. Fewer frames fix it.

## If something goes wrong

- **Its own stats changed when the body changed:** they didn't; only the look changes. Its stats and abilities stay
  its own.
- **The body you picked has no walk (or attack):** some of the game's units don't have every animation. The list
  says which are missing and what plays instead ([tutorial 8](08-animations.md)).
- **There's no Size line:** Size is for your own art; a game unit's body is drawn at the game's size.

## Where next

- Your own art: [Aseprite](05-art-aseprite.md), [Krita](06-art-krita.md) or [PNG frames](07-art-png-frames.md).
- [Animations and stand-ins](08-animations.md).
