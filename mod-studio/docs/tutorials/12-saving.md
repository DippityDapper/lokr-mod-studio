# 12. Saving, checks and leaving

## What you'll make

A character saved into your mod, with nothing left for the game to trip over. You learn what Save writes, how the
things to look at and their fixes work, and what happens when you leave a character with changes not saved.

## Before you start

- A character on the workbench (tutorials [3](03-first-character.md) to [11](11-hero-or-enemy.md)).

## Check before you save

1. Look at the button at the top right of the workbench, just left of **Save**:
   - **Ready to play** (green): nothing to look at; the game can use the character as it is.
   - **5 things to look at** (red, for a new hero): click it for the list.
2. In the list, each red line is a problem and the blue button beside it is its fix: **Add an ability to pick at
   level 1**, **Pick a body**, **Type its name**, **Give it health at level 2**, **Put it on the hero roster** ...
   Pressing a fix either fixes it at once or opens what you need to fix it (a picker, the name box).
3. **Good to know** lists what isn't wrong but is worth knowing, such as **It has no story yet**.

   ![The things to look at, with their fixes](images/t03-problems.png)

You can save at any time, problems and all: the list is there to help, not to stop you.

## The game's own checks

Stop changing things for a moment and the game checks the character itself, in the background (a few milliseconds a
frame, never while you click or drag). It reads it as **Save** would write it, changes not saved included, with
everything else open in Mod Studio, and runs its own unit check on each of its levels: its body, its abilities, and two
short duels against the game's orc warrior (an enemy fights Gerald), one played by set moves and one by the game's AI.
It checks each ability of your mod it uses too.

- The list's first line says how they stand: **The game's own checks found nothing wrong: won its duel against Orc
  Warrior in 7.0 s, won its duel against Orc Warrior under the AI in 9.1 s**, or how many problems they found, or that
  they are checking your latest changes.
- What they find joins the list, beside the part it is about: **Its walking speed is 0, so a fight hangs for good once
  it walks** (beside its stats, with the fix **Set visualMoveSpeed at level 1 to 1.58**, Gerald's speed), **The game's
  duel against Orc Warrior never ended (600 seconds of game time)** (beside its abilities), an ability of yours the
  game can't read, or an error the game logged reading your mod, in the game's own words after Mod Studio's. A
  finding about one of your abilities names it: **Its ability b7_spare_blast: nothing in it uses its value spare**.

The list also says:

| The list says | What's wrong | Its fix |
|---|---|---|
| at its highest level it has 7 skills to use at once: the skill bar shows them all, but its keys 1 to 5 reach only the first 5 | more skills than the keys reach (a note) | none: a player clicks the others |
| its feet are off the ground line in 2 standing frames, the first: Walk frame 1: the feet 20 pixels above the line | its frames stand above or below the ground (measured in the background) | **Line up the feet** (art read from a file), else **Open Timing and points** ([tutorial 27](27-timing-and-points.md)) |
| in its Stand pose its head is above the frame of the fight's turn order and its turn portrait, so the game shows its body there, not its face | a fight portrait pose with no head in its frame, or no Head point | **Draw its portraits from its pose** (saving then places them), when Mod Studio can |
| Each step plays no sound, where the game's Bravebark plays one | moments without a sound the game's heroes (or enemies) have, one note for all of them | **Use Bravebark's sounds** (or **Use the game's sounds**) |

## Save

4. Press **Save**. The line under the top row says **Proto Blade is saved**, and the button says **Saved**
   until you change something again.

   ![Proto Blade saved](images/t12-saved.png)

5. From now on its id stays as it is, even if you rename it: saves and other mods know the character by it.

Save writes the game's own files for it into your mod's folder:

| File | What it holds |
|---|---|
| `units/ProtoBlade.json` | its levels, stats, body and abilities |
| `roster/...json` | its place on the hero roster (heroes only) |
| `strings/en.json` | its name and story in English (another language in its own file, such as `strings/fr.json`) |
| `assets/units/ProtoBladeBody/` | its frames, when it has your own art: a folder of numbered pictures per animation and `flipbook.json` (frame rate, feet, size). These are written each time Mod Studio reads your art, before you save. |
| `source/studio/characters/ProtoBlade.json` | what only Mod Studio needs (where its art files are); the game never reads `source/` |

Only files whose contents changed are written. Anything in them that Mod Studio doesn't show is kept as it was. Its
portraits, its own sound files and its words in other languages add files of their own when it has them
([tutorials 31](31-hero-page.md), [36](36-sounds.md) and [37](37-words-icons-and-languages.md)).

## Leaving with changes not saved

6. Change something (rename it `Proto Blade the Bold`, say) and press the back arrow without saving. Mod Studio asks
   **Leave without saving?**

   ![Leave without saving?](images/t12-leave.png)

7. Choose:
   - **Save and go back**: saves, then goes back to the mod's page.
   - **Keep them for later**: goes back without saving, but keeps the changes. The mod's page marks it in red
     (**its changes aren't saved yet**), and **Open** brings it back with them.
   - **Stay**: back to the workbench.

   ![The mod page: a character with changes kept for later](images/t12-mod-page-kept.png)

8. Changes kept for later last until Mod Studio closes. **Save before you close Mod Studio**: closing it doesn't ask.

## If something goes wrong

- **"Couldn't save: the computer doesn't let Mod Studio change ...":** a folder of the mod is read-only. Nothing was
  saved and nothing was changed; the message names the folders. Let Mod Studio write there (the folder's permissions),
  then save again. Every change in Mod Studio works this way: an effect's setting, a sound, the languages, a copy, a
  delete, Play test's setups and your settings are left as they were when they can't be written, and Mod Studio says
  which folder. When it says so in a message of its own, **Show the folder**, its first button (then **Close**, and
  **Report a bug** last), opens that folder in your computer's file manager (the nearest folder still there, if it has
  gone since). If the disk is full, the message says so.
- **"The art saved is read in, but its fight portraits ("Turn order", "Its turn") weren't fitted to its new frames, so
  the game can't load its body until they are":** you saved your art at another size, and Mod Studio couldn't move the
  hero's fight portraits to match, because their folder is read-only. They are kept as they were, and the stage shows a
  game hero in the body's place meanwhile. **Body and animations** says it whole and names the folder. Let Mod Studio
  write there, then save the art or the character again: either fits them. A repaint read back into a read-only folder
  says the same kind of thing, and changes nothing.
- **A character you made doesn't appear on the mod page:** it was never saved and Mod Studio was closed. Make it again.
- **The game shows old stats:** the game reads the files when it reloads. Send it to the game
  ([tutorial 22](22-live-changes.md)).

## Where next

- [Your first ability](13-first-ability.md).
- [Connecting to the game](21-link-to-the-game.md), to try your character in a fight.
