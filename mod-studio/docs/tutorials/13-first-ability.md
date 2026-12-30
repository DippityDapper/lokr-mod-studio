# 13. Your first ability

## What you'll make

**Fire Slash**: Proto Blade strikes an enemy up close for magic damage and sets it burning. You make it on the **ability
screen**, where an ability is written as a sentence: each part in a box is a choice you click to change, and the
stage below plays the ability on enemies with the game's own fight rules, so you see what it really does.

In Mod Studio, **Tutorials** at the top, then **Your first ability**, runs these steps as a guided tutorial.

## Before you start

- Proto Blade, saved ([tutorial 3](03-first-character.md)): it tries the ability on the stage.

## Start a new ability

1. Open Proto Blade on the workbench. In **Abilities**, click **+ New ability**, at the end of the strip.

   (From Bog Raiders' page, **Abilities** opens the ability screen too: an ability one of your characters has (its
   basic attack, a skill or a level pick) is tried by that character, a hero before an enemy, and one no character has
   yet by the game's Gerald; from a character's workbench, that character tries them. **Pick who tries it** changes
   who: [below](#pick-who-tries-it).)
2. Mod Studio asks what the ability mainly does: **A new ability**, with eight kinds. Everything can be changed after.
   (**Copy a game ability**, under the kinds, starts from one of the game's own instead:
   [tutorial 33](33-copy-a-game-ability.md).)

   ![A new ability: the eight kinds](images/t13-kinds.png)

   (A working ability with an icon, ready to give a character: **New character**, **Examples…**, then **A buff** or
   **An area ability**: [tutorial 3](03-first-character.md#start-from-an-example).)
3. Press **Strike**: *hits with its weapon, up close*.

## Read the screen

![A new strike, not changed yet](images/t13-first-sentence.png)

4. **The sentence**, at the top: **Proto Blade strikes one enemy up close, dealing 6 (Damage) physical
   damage.** (The number is Proto Blade's damage stat: 6 if you raised it in [tutorial 9](09-stats.md), 4 if not.) The
   parts in boxes are its choices. Under it: **Ready again on the next turn. Costs 1 action point.** and a line about
   how it looks: **As it does this, Proto Blade plays Attack. It shows no effect on Proto Blade and no effect on each
   unit it hits. It plays no sound.** At the top right of the card, **Sentence** is picked; **Advanced** shows every
   part of the ability as the game reads it ([tutorial 34](34-advanced-ability-editor.md)).
5. **The stage**, below: Proto Blade on the left, three enemies on the right, numbered **1**, **2** and **3**. The hexes
   it can reach are lit, the one it's aiming at is marked. Beside it, **Play it**, **Try in game** ([tutorial
   42](42-show-and-try-in-game.md)), **Quick fight** ([tutorial 40](40-quick-fight.md)) and what happened.
6. **On the left:** **Back**, the abilities in this mod (the new one says **Not saved yet**), **+ New ability**,
   **Copy a game ability**, **Sounds** and **Words** ([tutorials 36](36-sounds.md) and
   [37](37-words-icons-and-languages.md)), who tries it (**Tried on the stage by Proto Blade.**) with **Pick
   who tries it** under it, and **How enemies use it** ([tutorial 35](35-how-enemies-fight.md)).
7. **On the right:** **Save**, the **Checks** (what to look at, each with a fix), and **In the game**: the skill card
   players will read, written from your sentence.

## Pick who tries it

Under **Tried on the stage by Proto Blade.** on the left, **Pick who tries it** (or **Who tries it** among the
buttons over the stage) opens **Who tries it**: your
mod's characters first (the one whose workbench you came from at the top, as it is there, unsaved changes and all),
then the game's heroes and the game's enemies, each with its portrait. Type in the search box to find one by name.
**tries it now** marks who tries it.

![Who tries it: Bog Raiders' characters first](images/t13-tried-by.png)

Click one and the stage draws them where Proto Blade stood, with their own body, animations and stats; the sentence, the
look's choices, the checks and the skill card are written for them. Your changes to the ability stay, and so does
**Undo**. Mod Studio remembers who tries each ability: open it again from the mod page and they try it again, even
when another of your characters has it (opened from a character's workbench, that character tries it). Keep Proto Blade
for this tutorial.

## Name it

8. Under the skill card, press **Rename**. Type `Fire Slash` in **Name** (the name players see on the skill card) and
   press **Done**. The window's title says **Ability: Fire Slash**. Under the card, **Id when saved: fire_slash** is
   the id the game will know it by, made from the name. To give it another (`blade_fire_slash`, say, as a mod's other
   abilities are named), type it in **Id** under the name in the same box before you save: a letter first, then
   letters, digits and `_`; Mod Studio says at once when one can't be used. Once saved, the id stays.

## Change the sentence

9. Click **6 (Damage)**. A list opens under it: **How much**. Pick **8 (Damage + 2)**: two more than Proto Blade's
   damage stat (so 6 if its damage is 4). The box changes, pulses once, and the skill card follows.
10. Click **physical**: **What kind of damage**. Pick **magic**.
11. Click **Add "then ..."** after the sentence: **Then it...** Pick **A status**. The sentence grows: **..., then
    gives it a stun for 1 turn.**
12. Click **a stun** and pick **a burn**. Click **for 1 turn**: a small stepper opens; press **+** once for **for 2
    turns**. Its line says what that means: *Counted on the target's own turns: it wears off after 2 of them.*
13. Click **on the next turn** (in *Ready again ...*) and press **+** three times: **after 3 turns**. Strong abilities
    should rest between uses.

## Play it

14. Press **Play it** (it reads **Play again** once the ability has played: it plays by itself when you open it and
    after each change, while **Play after every change** is ticked). Proto Blade strikes enemy 1 on the stage: the
    damage floats over it, its health bar drops, and a burn is put on it. **What happened** says it in words: **Orc
    Warrior 1: 8 magic damage, health 9 to 1, a burn for 2 turns. Not touched: Orc Warrior 2, Orc Warrior 3.**

    ![Fire Slash played: what happened](images/t13-sentence.png)

15. Leave **Play after every change** ticked (under the stage): each change you make plays it again by itself.

## Give it an icon and save

16. The **Checks** say **It has no icon, so its button in the fight is blank.** Press its fix, **Pick an icon** (or
    **Change icon** under the card), and click an icon ([tutorial 18](18-cooldown-cost-and-look.md)). The checks now
    say **All good: Proto Blade can use Fire Slash in a fight.**
17. Press **Save**. Mod Studio goes back to where you came from, and the strip under the top bar says **Fire Slash saved
    into Bog Raiders.** You came from Proto Blade's workbench, so you're back there, and Fire Slash is on its first
    empty ability card (for a new hero, **Level 1**). Had you opened the ability screen from the mod page, you'd be back
    there, as in the picture.

    ![Back on the mod page after saving from there](images/t13-saved.png)

Saving writes the ability into your mod as the game reads it: `abilities/fire_slash.json` (its id: the one you typed,
else made from its name), with its name and description in `strings/en.json`.

## If something goes wrong

- **Back asks "Save the changes to Fire Slash?":** you changed it since saving. **Don't save** throws the changes away.
- **"... isn't in the game or this mod yet, so Gerald tries it":** the character you came from isn't saved yet. Save it
  on the workbench, then open the ability again, or pick someone else with **Pick who tries it**.
- **What happened says it's out of reach:** the enemy it's aimed at is too far. Click a nearer enemy, or let it reach
  further ([tutorial 15](15-reach-and-areas.md)).
- **The sentence says it does more than a sentence can say:** it opens in the **Advanced** view instead ([tutorial
  20](20-ability-checks.md) and [tutorial 34](34-advanced-ability-editor.md)).

## Where next

The next tutorials go through each part of the sentence:
[what it does and who it's used on](14-kinds-and-targets.md), [reach and areas](15-reach-and-areas.md),
[amounts and damage types](16-amounts-and-damage.md), [statuses and "then"](17-statuses-and-then.md),
[cooldown, cost and the look](18-cooldown-cost-and-look.md).
