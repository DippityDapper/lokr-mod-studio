# 32. Start from a game hero

## What you'll make

**Bog Knight**, a second hero of Bog Raiders, started from one of the game's own heroes instead of from nothing: he
plays at once with Gerald's body, abilities and three levels, and you change only what you want. On the way you meet
**Guide me**, which walks the workbench one section at a time, and the list of what's different from the hero you
started from.

In Mod Studio, **Tutorials** at the top, then **Start from a game hero**, runs these steps as a guided tutorial.

## Before you start

- The Bog Raiders mod ([tutorial 2](02-first-mod.md)).
- Knowing your way round the workbench helps ([tutorial 3](03-first-character.md)).

## Pick who to start from

1. On Bog Raiders' page, press **New character**. At the top of the dialog, **Start from a game hero or enemy** offers
   one of the game's units copied as your own. Press **Pick one**. (Under it, **Or start empty (your own art comes in
   on the workbench):** is the plain form of tutorial 3.)
2. The gallery opens: **Start from: who is your character like?** Each card is one of the game's heroes or enemies,
   with what it mainly does (such as **Tough: holds the front line** or **Shoots from afar**) and three of its numbers.
3. Point at a card: that unit attacks, so you see how it fights.
4. Press **Heroes** or **Enemies** to see only those, or type into **Name or what it does**, such as `shoots`.
   **Previous** and **Next** turn the pages. Press **All** and clear the search when you're done looking.
5. Click **Gerald**'s card. It's marked **Picked**, and the panel on the right says what you get: a body and the
   animations it plays, his abilities, **Its health, armor and damage for each of its 3 levels**, and **It plays at
   once: try it against Orc Warrior**. At the end of that list (scroll it): **Nothing is locked in: change the look,
   name, numbers and abilities on the workbench.**

   ![Gerald picked: what you get from him, and the name to give it](images/t32-gallery.png)

   (In the pictures the game's characters and tiles are shown as stand-ins; in Mod Studio you see the game's own.)
6. Under **Its name** it says `My Gerald`. Type `Bog Knight` instead (the picture above shows it typed already).
7. Press **Make it mine**. The workbench opens with Bog Knight, not saved yet: **Not saved yet: it will be saved as
   BogKnight**. He already plays on the stage, just as Gerald does.

## Let the guide walk you through

8. On your first character, a card at the top of the stats offers: **Your first character? Guide me goes through the
   workbench one section at a time.** Press **Guide me**. (No card? Tick **Guide me** at the start of the line under the
   top: it's there for every character.)
9. The strip shows the seven steps: **1 Body**, **2 Animations**, **3 Portraits**, **4 Stats**, **5 Abilities**,
   **6 Story** and **7 Try it**, each with a tick when it looks good and a cross when something needs a look. Under
   them: **Step 1 of 7: Body**, what the step is for, and how many look good. The section the step is about is open
   and outlined; the others are folded.

   ![Guide me at its first step](images/t32-guide.png)

10. The line under the step says what its check found. For Gerald's body it says **Looks good.** Press **Next:
    Animations** and click each animation to watch it play.
11. Press **Next: Portraits**: a hero's portraits are drawn from the body's portrait pose until you give them pictures
    of your own. Press **Next: Stats**.
12. Press **+** beside **Health** once: **9**. Press it again: the step gets a cross and says **Health at level 1 is
    10, outside the 3 to 9 the game's own have.** It's a warning, not a mistake. Press **-** to go back to 9.
13. Press **Next: Abilities**: his basic attack and the abilities offered at levels 1, 2 and 3. Click a card to see
    it used on the stage.
14. Press **Next: Story**. It says **No story yet: a line or two shows on the hero screen.** Type one under **Story**:
    `A knight who lost his way in the bog.`
15. Press **Next: Try it**, then **Try it** above the stage. Bog Knight attacks, and the step says **Looks good.**
16. Press **Finish**. The guide turns off and the sections unfold as they were. Tick **Guide me** again any time.

## What's different from Gerald

17. Next to **Guide me**, a button counts your changes: **2 changes from Gerald**. Press it.
18. **What's different from Gerald** opens: **Compared with Gerald as the game has it. Undo any line.** Each change is
    a line: **Name: Bog Knight**, **Health at level 1: 8 to 9** and **Its story written**.

    ![What's different from Gerald](images/t32-differences.png)

19. **Undo** beside a line puts Gerald's back; **Undo all** puts back everything but the name (a character always has
    its own, so it isn't counted). **Everything else stays like Gerald.** Press **Close**.
20. Press **Save**: the line under the top says **Bog Knight is saved**. The count stays with him: open him again later
    and it still compares him with Gerald.

## Start from an enemy

21. In the gallery, press **Enemies** and pick one, such as an orc. Your character starts as an enemy, with that unit's
    body, stats and abilities: its abilities used by its AI, off the hero roster ([tutorial 11](11-hero-or-enemy.md)).
    On the workbench, the guide's **Portraits** step says **Not needed for an enemy.**

## If something goes wrong

- **"Nothing matches: try another word":** the search found no unit. Clear it, or press **All**.
- **Make it mine is grey:** the name is empty. Type one.
- **"the game already has a unit called ...":** you kept the name of one of the game's units. Give him another name
  (a new character's id is made from its name).
- **"The body lacks 1 of the animations a fight needs: what plays instead shows under it":** the Animations step found
  a missing animation. See [tutorial 8](08-animations.md).
- **"Not tried yet: press Try it":** the Try it step waits for one try on the stage.
- **Own art on a character started from Asra:** Asra's body plays its attack under names of its own (one for each way
  it aims), and her melee moves (Spider Bite, Shiv, Hit 'n' Run) as **Attack melee**. Your art keeps her body: its
  Attack plays for each of those names, on the stage and in the game, and its stats and abilities stay its own
  ([tutorial 8](08-animations.md)).

## Where next

- Give him [your own art](05-art-aseprite.md), or change his [stats](09-stats.md) and
  [abilities](10-levels-and-abilities.md).
- [Copy a game ability](33-copy-a-game-ability.md): the same idea for abilities.
