# 66. Markers and comics of your own

## What you'll make

A node's **marker** is what the map shows where a quest is: a picture for each of its states. A **comic** is pages of
pictures a quest shows, one tap at a time. You'll make a camp that catches fire after a won fight and shows its ashes
after, and a two-page comic whose second page gets two panels, one of them animated.

Mod Studio builds the marker with the game's own code and switches its states with the game's own marker, and plays the
comic with the game's own comic player. The checks are the game's too.

## Before you start

- A mod of your own, and its quests ([tutorial 63](63-quests-of-your-own.md)): a quest's **Marker** and its comic step
  are where these are used.
- Art: the tutorials' `docs/tutorials/art/markers-and-comics/` (drawn for Mod Studio), or your own. A picture is a PNG,
  a folder of PNG frames (`0.png`, `1.png`, ...), or an Aseprite, Krita or Photoshop file (its first animation). In Mod
  Studio, **Tutorials**, **Markers and comics of your own** walks you through these steps in the program.

## A marker

1. On your mod's page, click **Adventures**, then **New marker…** on the Markers card. Name it `MyCamp` (a quest's
   marker is named by its folder) and **Make it**. The marker screen opens empty: the game's `default` state, with no
   picture. (**An Example** makes and saves this tutorial's camp at once, and on New comic… its comic, from the same
   pictures, drawn for Mod Studio.)
2. Under **default**, at **Then shows…**, click **My own picture…** and pick `camp.png`. The preview at the top draws
   the marker as the game builds one: standing on its node (the dot), fading in as a node is revealed.
3. Click **+ solved**: the state the game sets after a won fight. At its **Plays first…**, pick the folder
   `camp-burning` (animated: it plays once as the state starts), and at **Then shows…** pick `camp-ashes.png`. Give it a
   sound with **A sound…** if you like: one of your mod's or the game's.
4. Click **Show solved** over the preview: the game's marker switches to it, plays the fire once, then shows the ashes.

   ![The camp's states in words, the preview built by the game's code](images/t66-marker.png)

- **escaped** is the state after leaving or losing the fight (without it, the game uses solved). **+ A state of its
  own** adds one a quest's step switches to: `{"setNodeVisualState": "burning"}`.
- **Where it stands** moves it from its node (in map units) and sizes it (1: 100 pixels of a picture are one map unit).
- **Which quests show it** lists your quests naming it; **What the game finds** is the game's check of `marker.json`.

5. Click **Save** (Ctrl+S). Mod Studio writes `assets/scenario/MyCamp/marker.json` and your pictures beside it (a still
   as `<name>.png`, an animated one as a folder of frames):

   ```json
   {
   	"states": {
   		"default": { "picture": "MyCamp_default" },
   		"solved": { "into": "MyCamp_solved_into", "picture": "MyCamp_solved" }
   	}
   }
   ```

   A quest shows it with `"visual": "MyCamp"`; the quest screen's **Marker** offers your markers beside the game's. The
   format is the game's `docs/modding/markers-and-comics.md`.

To replace one of the game's markers or comics, click **Replace a game one…** in its **New** window and pick it: yours
takes its name, and the game shows yours wherever it shows that one. It starts empty, with your own pictures to give it.

## A comic

6. Back on the Adventures page, on the Comics card, click **New comic…**, name it `MyIntro` and **Make it**.
7. Click **+ A page…** and pick `page1.png`, then again with `page2.png`. Each page is fitted to the screen.
8. On page 2, click **+ A panel…** and pick `page2-left.png`, then the folder `page2-right` (a lantern that flickers).
   Panels are drawn over their page one tap at a time: draw each the page's size, clear around it. Drag a page up or
   down, or a panel left or right, to move it.
9. Under **Music**, **The game's comic music** plays while it shows; **The map's music goes on** is the default.
10. Click **Play the comic**: the game's own comic player shows it over the whole window. A click, Enter or Esc goes on;
    a click while a picture is still coming in shows it at once, as in the game.

    ![The comic's pages and panels](images/t66-comic.png)

11. Click **Save**: `assets/scenario/MyIntro/comic.json` and its pictures. A quest's step shows it with
    `{"comic": "MyIntro"}`. The words under the pictures are the game's; the comic's own words are in its pictures, so
    they aren't translated.

    ![The comic played by the game's comic player](images/t66-play.png)

Markers and comics need the game's content API 3.31: saving raises your mod's `gameApi` when it names an older one.
