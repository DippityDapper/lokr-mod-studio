# 54. Your own section in the developer menu

## What you'll make

Bog Raiders' own cheats in the game's **developer menu** (the key under Escape): a section titled **Bog Raiders** with
a **Summon the swamp** command that shows a note and heals the party, and a key, **Ctrl+Shift+F10**, that runs it from
anywhere. Then you open the menu at your section from Mod Studio, run the command from its card, and run it and the
game's own commands from the **Game** panel.

In Mod Studio, **Tutorials** at the top, then **Your own section in the developer menu**, walks you through it on your
own mod.

## Before you start

- A mod (tutorial [2](02-first-mod.md)). Tutorial [51](51-adds-to-the-game.md) shows the page this one uses, **Adds to
  the game**, with buttons and settings; you don't need it first.
- For the parts in the game, the moddable game started from Mod Studio ([tutorial 21](21-link-to-the-game.md)).

## What the developer menu is

The game's developer menu drops down from the top when you press the key under Escape, in every game (players' too):
the screen's commands (win the fight, reveal the map...), the party's, the run's, the profile's and the game's, each a
row with a button, a switch, a number box, a slider or pickers. The amber **changes your save** tag marks the rows that
change the profile the game plays. For trying an adventure, the atlas has **Unlock an adventure**, **Lock an
adventure**, **Win an adventure** (the atlas opens again and plays what the win unlocks) and **Replay the unlocks**, and
its map has **Show node ids** (each node's id, its quest and where the quest came from), **Go to a node**, **Fight the
boss**, **Reward tier** and **New map** (the same adventure on a new seed). Mods add their own sections after the
game's. Everything here is kept in your mod's `ui/hooks.json`, which the game reads each time it reads your mod: no C#
needed.

## A section of yours

1. Open your mod's page (on the Mods page, **Open** beside it) and click **Adds to the game**.
2. Click **+ Add to the game** and pick **A section in the developer menu**. Two cards come, both written at once:
   - **Command “command1”**: a command reading **Say hello** that shows a note; Mod Studio makes one when your mod has
     none, so your section has something to run;
   - **Your section in the developer menu (the key under Escape)**, titled with your mod's name, one row running it.

   ![+ Add to the game: a section in the developer menu](images/t54-add.png)

3. On the section's card, **Goes in** says which panel: the developer menu, or a panel of your own (**+ Add to the
   game**, **A panel of your own**, opened by a key of yours). The section has its **Id** (your mod's id goes in front
   for the game), its **Title**, and its rows. Each row has the command it **Runs** (your commands are chips under the
   box; type another's with its dot, such as `game.healParty`), **Its control** (**A button**, **On or off**, **A
   number**, **A slider**, **A picker**, **A picker and a number** or **Two pickers**, each setting the command's value
   of that kind), where it **Shows on** (as its command, or the places you pick) and its **Button's words**. **+ Add a
   row** and **+ Add a section** add more.

   ![The section's card](images/t54-section.png)

## The command

4. On the command's card:
   - **Id**: `summon`; **Words**: `Summon the swamp` (what the row and the panel's search show); **Its line**: one line
     saying what it does;
   - **Works on**: any screen, or the places you pick (the title screen, the atlas, the map, a tavern, a fight): the
     menu shows its row only there;
   - **Changes the save**: Yes puts the amber tag on its row; **Counts as a cheat**: Yes marks the session cheated
     when it runs (once cheated, Steam's achievements and scores stay off until the game quits);
   - **When run**: **A note**, **A message**, **A command** (one of yours, or the game's: `game.healParty`), **A web
     page**, **A folder**, **The Mods tab**, **Flip a setting** or **Your C#**, then its words or name under it;
   - **It says**: the words after it ran (`{name}` puts a value in);
   - **+ Add a value** gives it a value the row sets: a number (with its least, most and steps), words, on or off, or a
     choice (words of yours, or picked from the game's lists: the party, the fight's units, items, quests...).

   ![The command's card](images/t54-command.png)

5. Each change is checked as the game reads it before it is written: a value picking from a list the game hasn't is
   refused under the box with the game's own reason. **Advanced** shows the command's JSON in the code box; several
   steps in order (a note, then the game's heal) are typed there.

## A key

6. **+ Add to the game**, **A key**: a key running your command comes (**Key “key1”**). Its **Keys** are
   `Ctrl+Shift+F10` (`BackQuote` is the key under Escape); **Pressed, it** opens a panel or runs a command; **Works
   on** and its **Tip**. Players change its keys in the options window's **MOD SETTINGS** tab, where it is listed under
   your mod.

   ![The key's card](images/t54-key.png)

## See it in the game

7. Start the game (**Start the game**, in the bar). On the section's card, **Show in the game** drops the developer
   menu down in the game, searched at your section's title, so your rows are what it shows. On the command's card it
   opens the panel holding its row; a command on no panel says so.
8. **Press it** on the command runs it in the game (as its row would, with its values' defaults) and says under the
   card what the game answered: **Done in the game: Said hello**, or why not in plain words (it works on a fight and
   the game is on the map, the map is busy...). On the key's card it presses the key.

   ![Press it: the game's answer on the card](images/t54-press.png)

## Run it from the Game panel

9. Open the **Game** panel (**Game**, top left) and click **Commands**. **The game's commands** lists everything the
   game's developer menu and the mods' panels can do, asked of the running game: by section (**This screen**, **The
   party**, ..., yours under its title, then those on no panel), with a search, and the tags **changes your save** and
   **a cheat**. A row of another screen says where it works.
10. Pick a row: its values come on the right, its pickers filled with the game's own choices for the screen it is on
    (the map's nodes, the fight's units...), number boxes with their range. **Run** runs it in the game and says its
    words. Try three: your **Summon the swamp**, the game's **Game speed**, and on the map **Put a quest on a node** (two
    pickers: a node and a quest).

    ![The game's commands](images/t54-commands.png)

## When the game is older than Mod Studio

The developer menu's commands over the link need a game of link protocol 4 (2026-12-28). An older moddable copy says so
("the game is older than this Mod Studio"): run the LoKR Moddable installer again to update it.

## What's behind it

- The hooks: the game's `docs/modding/hooks.md` (panels, commands and keys, the developer menu and its built-in commands).
- The link's requests: `docs/link.md` (`commands`, `runCommand`, `pressKey`, `show` `panel`).
