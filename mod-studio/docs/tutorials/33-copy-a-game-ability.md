# 33. Copy a game ability

## What you'll make

**Bog Smash**, an ability of Proto Blade's made from a copy of the game's **Melee Attack**: it starts exactly like the
game's, you change only what you want, and the ability screen lists what you changed, each with a way back. You also
copy one of the game's bigger abilities, one that does more than the sentence can say, and put a game ability on a card
as it is.

In Mod Studio, **Tutorials** at the top, then **Copy a game ability**, runs these steps as a guided tutorial.

## Before you start

- Proto Blade, saved ([tutorial 3](03-first-character.md)).
- The ability screen and its sentence ([tutorial 13](13-first-ability.md)).

## Open the library

1. Open Proto Blade on the workbench and click **+ New ability**. **A new ability** asks what it mainly does; under the
   eight kinds, press **Copy a game ability**. (On the ability screen, **Copy a game ability** under **+ New ability**,
   in the side list, opens it too.)
2. The library opens (**Reading the game's abilities...** the first time, for a moment). On the left, **Abilities**:
   **The game's and this mod's: copy one and change what you want.** They're grouped under headings (**Melee**,
   **Ranged**, **Area**, ...), each with its icon, its name and what it does. In the middle, the one picked. On the
   right, a preview of it on a small board.
3. Type `melee attack` into **Name or what it does**. The chips under the box (**All**, **Melee**, **Ranged**,
   **Area**, **Heal**, ...) show one group only; **This mod's** shows your own.
4. Click **Melee Attack**. The middle says **From the game: read only.**, its description, then **What it does** row
   by row (**What it does**, **Used on**, **Damage**, **Reach**, **Ready again**, **Costs**) and **How it looks**
   (**Animation**, **Cast effect**, **Hit effect**). On the right, **Plays on a loop**: **Proto Blade uses it
   on the orcs, again and again.**, and **What it does on this board** says what each try did.

   ![The library with Melee Attack picked](images/t33-library.png)

   (In these pictures the game's characters and tiles are shown as stand-ins, icons as coloured squares, and the
   game's own descriptions of its abilities as a line saying where each shows; in Mod Studio you see the game's own.)

## Make a copy and change it

5. Above the button: **Your copy starts exactly like Melee Attack. Change only what you want: the game's own stays as
   it is.** Press **Make a copy**.
6. The ability screen opens with **Melee Attack copy**, already written into Bog Raiders. In the side column, under
   the abilities in this mod: **Copied from Melee Attack: nothing changed yet**.
7. Under the skill card, press **Rename**, type `Bog Smash` and press **Done**.
8. In the sentence, click the amount, **5–7 (Damage ± 1)** (with Proto Blade's damage at 6), and pick **8 (Damage +
   2)**.
9. Click **on the next turn** and press **+** once: **after 2 turns**. The side column now says **Changed from Melee
   Attack: 2 things**.
10. Click it. **Changed from Melee Attack** lists each change with what it was: **Amount: was 5–7 (Damage ± 1), now 8
    (Damage + 2)** and **Ready again: was on the next turn, now after 2 turns**, each with **Reset**.

    ![What changed from Melee Attack](images/t33-changes.png)

11. Press **Reset** beside **Ready again**: it's **on the next turn** again, and the count says **1 thing**. (**Reset
    all**, under the count, puts every change back.)
12. Press **Save**. You came from Proto Blade's workbench, so you're back there, with Bog Smash on its first empty
    ability card. The copy keeps the id it got when it was made, from its first name: `melee_attack_copy`.

## Copy one that does more

Most of the game's abilities do more than the sentence can say (several hits, conditions, summons...). You can still
copy them.

13. Open the library again (**+ New ability**, then **Copy a game ability**). Press **Area** and click an ability
    marked **Advanced** under its name, such as **Abominable Growl**.
14. **What it does** says **It does more than the sentence can say: your copy keeps all of it, and is changed in the
    advanced view.**, with only **Ready again** and **Costs**. The preview still plays it.

    ![An advanced ability in the library](images/t33-advanced.png)

15. Press **Make a copy**. The copy opens in the ability screen's **Advanced** view, with everything the game's does
    ([tutorial 34](34-advanced-ability-editor.md)). Its count of changes works as before, but changes there are put
    back in the advanced view itself (with **Undo**), so its list has no **Reset**. Its **Sentence** view only says
    **Change it in Advanced, where every part of it is.** Its settings start with **The whole ability as JSON…**: the
    copy as the game reads it, to read or change by hand in a code box. Every name in it (a unit it summons, a status,
    an effect, a sound, an icon, an animation) has its picker, such as **Pick a modifier…**, so you can make the copy
    use your own; drag its actions in the tree to change their order, and **Copy** and **Paste after** to take one from
    another ability. In the in-program tutorial, the **Make it yours** step
    frames the advanced view for such a copy, and a change made there ticks the step off.

## From a character's card

16. On Proto Blade's workbench, click one of its **Level 2** cards, then **Change** under the stage. The library opens
    on the ability that's on the card.
17. Pick another game ability. Beside **Make a copy** there's **Use it as it is**: press it, and the card takes the
    game's ability unchanged (nothing is copied into your mod). Proto Blade tries it on the stage at once.
18. **Make a copy** here makes the copy, puts it on the card and opens it on the ability screen to change. **Back**
    returns to the workbench without changing the card.

## If something goes wrong

- **"No ability matches":** the search found nothing. Clear it, or press **All**.
- **"The abilities couldn't be read: ..":** Mod Studio's log says why (`mod-studio/output/run-studio.log`).
- **Copied from ..., which is no longer there to compare with:** the copy came from one of your mod's abilities that
  was deleted or renamed since. The copy itself is fine; there's just nothing to list changes against.
- **The list of changes has no Reset:** the copy does more than the sentence can say. Change it back in the advanced
  view, or with **Undo** there.

## Where next

- [The advanced ability editor](34-advanced-ability-editor.md): every part of an ability.
- [How enemies fight](35-how-enemies-fight.md): give a copied ability to an enemy.
