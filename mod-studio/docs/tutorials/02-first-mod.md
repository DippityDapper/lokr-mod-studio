# 2. Your first mod

## What you'll make

A mod called **Bog Raiders**: an empty folder of your own that Mod Studio fills as you make characters and abilities.
Every later tutorial works in it. On the way you pick where your mods live, and see where Mod Studio's settings and
its guided tutorials are.

In Mod Studio, **Tutorials** at the top, then **Your first mod**, runs these steps as a guided tutorial.

## Before you start

- Mod Studio installed ([tutorial 1](01-install.md)), or built by hand.

## Pick where your mods live

1. Start Mod Studio.
   - **Installed with the installer** ([tutorial 1](01-install.md)), it opens straight on the moddable game's own
     **Mods** folder (`LoKR Moddable/game/Mods`), the best choice: go on at **Make the mod** (step 4). You can change
     the folder later with **Change folder**.
   - **Started on its own** (built by hand, or moved away from the modded game), the first time it shows **Where do
     you keep your mods?**: steps 2 and 3.

   ![The Mods folder page, with a suggested folder and "Another folder"](images/t02-folder.png)

2. Look at the folders it suggests. Each card says what the folder is and where it is:
   - **the moddable game's Mods folder**: the folder your moddable game reads mods from. This is the best choice:
     the game sees your mods as you make them, and live changes ([tutorial 22](22-live-changes.md)) work.
   - **a folder of your own in Documents** (`LoKR Mods`): a safe place when no game is found yet. "It doesn't exist
     yet" only means Mod Studio makes it when you pick it.
3. Press **Use** on the folder you want. Or, under **Another folder**, press **Browse…** to pick a folder in a file
   picker ([tutorial 29](29-file-picker.md)), or type its whole path, and press **Use** there. (The pictures were taken
   on a computer with no game found, so they show only the Documents folder.)

   Mod Studio opens in that folder from now on. You can change it any time with **Change folder**.

## Make the mod

4. You now see **Your mods**, with the folder's path under it. It's empty: **No mods here yet**.

   ![Your mods, still empty](images/t02-mods-empty.png)

5. Press **New mod**.
6. Type the **Mod name**: `Bog Raiders`. This is the name players read in the game's Mods menu.
7. Look at the **Mod id** under it: Mod Studio made `bog-raiders` from the name. The id names the mod's folder, so it
   is lowercase letters, digits, dots, dashes and underscores only. Leave it as it is.

   ![The New mod dialog with Bog Raiders typed](images/t02-new-mod.png)

8. Press **Make mod**. Mod Studio makes the folder `bog-raiders` with its `mod.json` inside (the mod's id, name and
   version, `0.1.0`).

   The list now shows **Bog Raiders**, with its id, version and **no characters yet**.

   ![Your mods, with Bog Raiders](images/t02-mods.png)

## Open it

9. Press **Open** on Bog Raiders. This is the mod's own page: its name, id and version, and its folder. At the bottom,
   **Its settings** holds what the game reads from its `mod.json`: its version and the mods it needs
   ([tutorial 25](25-sharing.md)).

   ![Bog Raiders' page: no characters yet](images/t02-mod-page.png)

10. Look at the buttons at the top:
    - **All mods** goes back to the list.
    - **Abilities** opens the ability screen ([tutorial 13](13-first-ability.md)).
    - **Effects** opens the effects screen: projectiles and effects of your own ([tutorial 38](38-effects-and-projectiles.md)).
    - **Languages** shows your mod's words in each of its languages ([tutorial 37](37-words-icons-and-languages.md)).
    - **New character** makes a character ([tutorial 3](03-first-character.md)).

    Under the top bar, the **Game** button says where the running game is (**Not running** for now). It opens the
    tools that try your mod in the game: play tests, test profiles, Go to and Run
    ([tutorials 21](21-link-to-the-game.md) to [24](24-test-profiles.md)).

## Settings, and the guided tutorials

11. Press **Settings**, at the top right of the window. **Report a bug** at the top sends what went wrong in Mod
    Studio itself, with its logs ([tutorial 43](43-report-a-bug.md)). Under **Language**, pick another language with
    **Use**, if your Mod Studio has one; the whole window changes at once. **UI size** sets
    how large the words, buttons and panels are: **Auto** draws a 1920x1080 window as it always has and a bigger window
    a little larger, with more room on it; a size of your own (85% to 200%) changes the window at once, and a size too
    large for your window is greyed (point at it to see the window it needs). Scroll down for the rest: **Sounds** has
    **Interface sounds**, on until you turn it off, for the clicks Mod Studio's buttons and screens make (sounds you
    play on purpose, such as a character's, still play). **Files** says
    which file picker **Browse…** opens ([tutorial 29](29-file-picker.md)). **Test fights** has **Start test fights
    quickly** ([tutorial 23](23-test-fights.md)). **About** shows Mod Studio's version and the credits for its look and
    font.

    ![Settings: Report a bug, the language and UI size](images/t02-settings.png)

12. Press **Close**.
13. Beside **Settings**, **Tutorials** opens the guided tutorials: many of these written tutorials also run inside Mod Studio,
    one step at a time, framing what to click and ticking each step off once you've done it. Use the program as usual
    while one runs; **Hide** folds its card away. Where a screen has no free corner for the card (the workbench, the
    ability screen), it stands in a column at the window's right edge, and the screen folds a side panel the step
    doesn't need into a strip meanwhile (click the strip to open it again); while a window such as Play test is open,
    the card stands beside it.

## If something goes wrong

- **A red card says a folder can't be used:** it says why. The usual reasons: the path isn't whole (give it from the
  top of the drive, such as `C:\Users\you\Documents\LoKR Mods` or `/home/you/Documents/LoKR Mods`), it's a mod's
  own folder (pick the folder that holds the mods), or it's inside the game's own files (they're replaced when the
  game is updated).
- **Make mod says the id is taken:** a mod or folder with that id is already there. Change the id.
- **A mod in the list has a red line:** the game wouldn't load it, and the line says why (often its `mod.json`). Its
  page says **The game won't load it** with the same reason.
- **Your mods don't show in the game:** Mod Studio and the game read different folders. Press **Change folder** and
  pick the game's Mods folder, or move your mod's folder there.

## Where next

[Your first character](03-first-character.md), or a working hero with free art in one click: an Example
([tutorial 3](03-first-character.md#start-from-an-example)).
