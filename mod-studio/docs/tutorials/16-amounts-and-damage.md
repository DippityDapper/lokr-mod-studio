# 16. Amounts and damage types

## What you'll make

Fire Slash's damage set the way you want: tied to Proto Blade's damage stat or a fixed number, with a little luck or
none, and of the right type to get past armor. The same choices set how much a heal gives back.

## Before you start

- Fire Slash on the ability screen, tried by Proto Blade ([tutorial 14](14-kinds-and-targets.md), Before you start).

Tutorial 13 already set some of what this tutorial looks at. Each step here says what to pick; if Fire Slash already
has it, just read along. The pictures were taken partway through, so the sentence in them may not match yours
exactly.

## How much

1. Click the amount's box, such as **8 (Damage + 2)**: **How much**. At the top, **Or type your own number, or a range
   like 3 to 5**: type a whole number, up to 999, and click how to use it: as it is (**10**), or added to the user's
   damage (**16 (Damage + 10)**). Two numbers, such as **3 to 6**, make an amount picked at random between them each
   time: **3–6** as it is, or **9–12 (Damage + 3 to Damage + 6)** added to the user's damage. Under it, the list has two
   sorts of amount:
   - **From the user's damage stat:** **6 (Damage)** deals exactly Proto Blade's damage; **7 (Damage + 1)**, **8 (Damage
     + 2)** ... deal more; **5 (Damage − 1)** less; **5–7 (Damage ± 1)** a little more or less each time. The number in
     front is what it comes to for Proto Blade now, and it follows its stat: raise its damage on the workbench, and the
     ability grows with it.
   - **A fixed number:** **1**, **2**, **3** ... whatever the user's stats.

   ![How much](images/t16-amount-choices.png)

2. Pick **8 (Damage + 2)**. The skill card says *dealing 8 magic damage*, and the next **Play it** (**Play again** once
   it has played) deals it.

Choose from the damage stat for a character's own attacks, so they stay right as you tune the character; a fixed
number for abilities that should hit the same whoever uses them.

## What kind of damage

3. Click the damage type's box, such as **physical**: **What kind of damage**.
   - **physical**: armor soaks it first; only what's left reaches health.
   - **magic**: not soaked by armor: straight to health.
   - **true**: also straight to health.
   - **armor**: takes only armor, never health (the game's armor damage): for abilities that break a shield first.

   Other abilities and effects in the game can react to a hit's type, so pick the one that fits the ability.

   ![What kind of damage](images/t16-type-choices.png)

4. Pick **magic** and press **Play it**. **What happened** shows how the hit went through: the damage, and the
   enemy's armor and health before and after (**8 magic damage, health 9 to 1**, or **armor 4 to 0, health 9 to
   5** for a physical hit on an armored enemy).

## Heals

5. For an ability that heals (a **Heal**, or **then heals** after another effect), the same **How much** list sets the
   health it gives back. **What happened** says **healed 6, health 3 to 9**, and the stage floats **+6** over the unit.

## If something goes wrong

- **"a hit does no damage":** its amount comes to 0. Press the fix, **Make it deal ...**, or pick another amount.
- **What happened says "a hit did no damage":** the enemy's armor took it all. Use magic or true damage, or deal more.
- **The number in front of an amount isn't what you expected:** it is worked out from the user's damage stat at the
  level shown on the workbench. The character trying it is named on the left: **Tried on the stage by ...**, and
  **Pick who tries it** under it changes who.

## Where next

- [Statuses and "then"](17-statuses-and-then.md).
