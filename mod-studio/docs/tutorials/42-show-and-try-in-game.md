# 42. Show in game and Try in game

## What you'll make

Proto Blade shown in the running game with one click, wherever it is: on the hero roster, in the party's details, or in
the fight. Then Fire Slash used in the game the same way: aimed on Proto Blade's turn and cast, or, when no fight is
going on, a quick test fight where it has it. Mod Studio picks what to ask the game from where it is, and says what it
will do before you click.

## Before you start

- Mod Studio connected to the game ([tutorial 21](21-link-to-the-game.md)).
- Proto Blade, saved ([tutorial 3](03-first-character.md)), and its ability Fire Slash
  ([tutorial 13](13-first-ability.md)).

## Show in game

1. Open Proto Blade on the workbench. **Show in game** is on the line under the top row, beside **Sounds** and
   **Words**. With no game connected it is grey, and the line under it says **Send to game and Show in game need the
   game running in developer mode**.
2. Go to the atlas in the game. The line under **Show in game** now says what it will do: **Show in game opens the
   roster on Proto Blade**.
3. Press **Show in game**. The game opens its hero roster on Proto Blade, and the line says **The game's roster shows
   Proto Blade**.

   ![Show in game on the atlas: the game's roster shows Proto Blade](images/t42-shown.png)

   (In these pictures a stand-in answers for the game, and the stage's characters and tiles are stand-ins too.)

4. What it does depends on where the game is:
   - On the atlas: opens the roster on it.
   - On a map, with it in the party: opens its details.
   - In a fight it is in: opens its details in the fight.
   - In a test fight it isn't in: the button says **Swap into this fight**, and puts it in place of the party's
     first member.
   - Anywhere else, the button is grey and the line says why (**Proto Blade isn't in this adventure's party**).

## When the game waits for a click

5. If the game waits for a click on something it shows (a new unlock on the atlas, a comic or a book on the map), the
   **Game** button says so (**Atlas: a new unlock is waiting for a click**, with **Click through** beside it), the
   button says **Close it and show**, and the line says what it clicks through first: **In the game, a new unlock is
   waiting for a click: Close it and show clicks through first, then opens the roster on Proto Blade**.
6. Press it: Mod Studio clicks it through, then shows it.

   ![Close it and show, while a new unlock waits for a click](images/t42-close-it.png)

   If what waits is still there afterwards, the button turns grey and says so: click it in the game, or use **Click
   through** beside the **Game** button ([tutorial 41](41-game-button.md)). A book asking you to choose a reply waits
   for you to pick one under the **Game** button first.

## Try in game

7. Open Fire Slash on the ability screen (from Proto Blade's card, **Edit**). **Try in game** is under **Play it**.
8. Before it asks anything, Try in game makes the game read Fire Slash as it is now: while live changes go
   ([tutorial 22](22-live-changes.md)) it is sent at once, unsaved; otherwise it is saved first.
9. With the game at the title, on the atlas or on a map, the line says **Try in game starts a test fight where Proto
   Blade has Fire Slash**. Press it: the game starts **Cave Wolves** (the fight the button beside it names, **In Cave
   Wolves**: press that to pick another) with Proto Blade at level 1 and Fire Slash as its level 1 ability, and the line
   says **The game started a test fight where Proto Blade has Fire Slash**. (On a map, the saved run is kept.) The game
   skips the fight's intro and runs fast until Proto Blade's first turn (**Start test fights quickly** in **Settings**,
   on until you untick it).
10. On Proto Blade's turn in a fight, the line says who it aims at: **It's Proto Blade's turn: Try in game aims Fire
    Slash at Orc Warrior**. Press it: the game aims it, with the chance to hit (**Aimed at Orc Warrior in the game, 75%
    to hit: press Cast in game to use it**), and the button says **Cast in game**.

    ![Aimed in the game: Cast in game uses it](images/t42-try-aim.png)

    (In this picture the stand-in game's test fight has Gerald trying an ability called Ember Cut.)

11. Press **Cast in game**: Proto Blade uses Fire Slash in the fight, and the line says **Used it on Orc Warrior in the
    game**.

## If something goes wrong

- **"Show in game needs the game running in developer mode":** connect the game first ([tutorial
  21](21-link-to-the-game.md)).
- **"In the game, open the atlas, a map or a fight to show Proto Blade there":** the game is at its title or
  another screen. Go to the atlas.
- **"Proto Blade is an enemy: enemies show only in a fight":** start a test fight with it
  ([tutorial 23](23-test-fights.md)).
- **"Can't show it in the game: the game doesn't have ... (send it to the game first)":** it isn't saved, or the game
  reads another mods folder. Press **Send to game** ([tutorial 22](22-live-changes.md)).
- **"Can't use it in the game: Proto Blade can't reach there":** aim again, or move nearer in the game.
- **"... can't be used now (its cooldown, the action points left or its own condition)":** wait for its next turn.
- **"this game doesn't know that request yet (it needs a newer moddable game)":** build the game again
  ([tutorial 1](01-install.md)).

## Where next

- [Test fights and play tests](23-test-fights.md).
- [Test profiles, Go to and Run](24-test-profiles.md).
