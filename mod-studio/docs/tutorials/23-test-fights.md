# 23. Test fights and play tests

## What you'll make

Proto Blade in a real fight in the running game, started from Mod Studio: a quick **test fight** with **Fight with it**,
then a **play test** you set up once (the fight, the party, their levels and skills) and save to play again with one
click. Both use the same **Play test** dialog. Nothing is saved in the game during them, so your own runs are safe.

## Before you start

- Mod Studio connected to the game ([tutorial 21](21-link-to-the-game.md)).
- Proto Blade, saved ([tutorial 3](03-first-character.md)).

## A quick test fight

1. On Bog Raiders' page, each character has **Fight with it** (green while a game is connected) and **Swap in**.
2. Press **Fight with it** beside Proto Blade. **Play test** opens with Proto Blade first in the **Party**, at level 1.
   The fight is the one you played last (the first time, **Cave Wolves**), and the rest of the party is who you had
   there (the first time, Gerald); the party keeps to the game's party size.

   ![Play test, opened by Fight with it](images/t23-fight-dialog.png)

3. Press **Play**. The game goes straight to that fight with that party, wherever it was; the **Game** button says
   **Test fight: Cave Wolves**, with the room, the round and whose turn it is. Play it in the game. (The dialog stays
   open; **Close** it, or change the fight and press **Play** again.)
4. While a test fight goes on, change Proto Blade on the workbench: the changes show on it in the fight at once
   ([tutorial 22](22-live-changes.md)).
5. **Swap in** (on the mod page) puts a character into the test fight going on, in place of the party's first hero,
   keeping that hero's share of health, cooldowns and effects. Mod Studio says **Swapped in ... (replaced ...)**.
   Pressed on that hero's own turn, the game ends the turn first and the character comes in as the next turn starts;
   Mod Studio says so (**...'s turn ended first**), and the Game panel's **What happened** files the swap under it.

**To end a test fight**, press the **Game** button, then **Leave the test fight**, beside the line saying it is a test
fight, above **Fight controls**: the game goes back to its title screen and reads your save again. **Win**, **Lose** and
**Restart the fight** are in **Fight controls** ([tutorial 41](41-game-button.md)). Or start another test fight, or quit
the game. **Don't use the game's own pause menu to get out of it**: its Forfeit gives up the run saved on your profile.
During a test fight the game saves nothing, so your save is as it was before.

**Once the fight is won or lost**, the game shows its own panel over the battlefield: **Victory** or **Defeat** (with
who fell), **Restart** (the same fight again, same party, levels and skills, with a new seed) and **Exit** (back to the
atlas of the save that was loaded, or to the main menu when none was). Enter restarts, Esc exits. Mod Studio's Game
panel says which one was pressed; its own **Leave the test fight** and **Restart the fight** still work too.

## A play test

A play test is a test fight with more choices, which you can save and play again. **Fight with it** opens it with the
character in the party; it is also on the **Game** button.

6. Press the **Game** button under the top bar, then **Play test…** at the top right of its panel. (It's there on
   every screen, so you can start a play test from the workbench too.) It goes on from what you set up last, so after
   step 2, Proto Blade is in the party already.
7. **Encounter**: press **Choose**, type part of a fight's name or id (such as `swamp`), and click one. One from the
   game says **From the game**; one from your mod, its mod's name. An id that isn't listed can be played as typed.

   ![Choosing an encounter](images/t23-encounters.png)

8. **Party**: Mod Studio starts you with your mod's first character and Gerald (or the character whose **Fight with it**
   you pressed). **Add a hero or character** adds one
   (the count beside **Party**, such as **2 of 4**, says how many more fit), **Change** swaps one, **Remove** takes one
   out.
9. Set each member's **Level** with **−** and **+**. For each level, its skill is shown as a chip (**2 · Glorious
   Swipe**): click it to choose which of that level's skills it plays. The first is what the game gives when you don't
   choose. The chips go onto another line when they don't all fit beside **Change** and **Remove**.

   ![Choosing Gerald's skill for level 2](images/t23-skills.png)

10. **Seed**: leave it blank for a new fight each time. A seed makes the fight come out the same again, to repeat a
    bug (the line under the seed says so until a fight was played).

    ![The play test set up: Proto Blade at level 1 and Gerald at level 3](images/t23-play-test.png)

    (No game was connected when this picture and step 12's were taken, so **Play** is grey in them; this one also says
    so under the setup. With a game connected, **Play** is green and ready, as in the first picture.)

11. Type a name under **Saved setups**, such as `Proto Blade in the swamp`, and press **Save**. The setup is listed:
    **Play** plays it again in one click; **Rename** and **Delete** are beside it.
12. Press **Play**. The game starts the fight, and the dialog says which seed it used: **Playing Swamp Invaders: the
    game used seed 1234567.** The line under **Seed** says it too: press **Keep it** beside it to play with that
    seed again next time. The game skips the fight's
    intro and runs fast until your party's first turn, so you can play in seconds; to watch the intro as players see it,
    untick **Start test fights quickly** in **Settings** (at the top right of the window). Try in game's test
    fights ([tutorial 19](19-trying-abilities.md)) follow the same setting.

    ![A saved setup, and the seed the game used](images/t23-saved.png)

Saved setups are kept by Mod Studio, between sessions.

## If something goes wrong

- **Fight with it is grey:** no game is connected ([tutorial 21](21-link-to-the-game.md)). (The **Game** button's
  **Play test…** opens without a game, so you can set one up, but **Play** stays grey until one is connected.)
- **"No game is connected: start the moddable game with Steam's Play (installed with the installer), or with -dev (built by hand).":** as above.
- **"Couldn't start the play test: the game has no unit ...":** the character isn't saved, or the game doesn't read
  your mods folder. Save it, or press **Reload mods**.
- **"the game is busy ...":** it was changing scenes, or its map was moving. Try again in a moment.
- **Swap in is grey:** no test fight has begun yet (after its opening, the fight proper must have started).
- **The game waits for a click after the fight** (the victory sign): the **Game** button says so; press **Click
  through** beside it.

## Where next

- [Test profiles, Go to and Run](24-test-profiles.md).
