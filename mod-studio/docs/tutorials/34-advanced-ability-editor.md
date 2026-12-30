# 34. The advanced ability editor

## What you'll make

Fire Slash with something the sentence can't say: when its hit lands, it also takes 1 health straight from the unit
hit, past its armor. You do it in the ability screen's **Advanced** view: every part of an ability as the game reads
it, each in plain words with the game's own name small beside it.

## Before you start

- Fire Slash ([tutorial 13](13-first-ability.md)); the checks ([tutorial 20](20-ability-checks.md)) help too.

## Open the advanced view

1. Open Fire Slash on the ability screen (on Proto Blade's workbench, click its card, then **Edit**).
2. At the top right of the sentence's card, press **Advanced**, beside **Sentence**. The card's heading says **Fire
   Slash, every part**, and under it **No problems in its parts**; **Undo** is beside **Sentence**, where the sentence
   view has it. On the left is the tree; on the right, the part picked. The stage, the **Checks** and the skill card
   stay where they were. The stage aims an ability as its settings say, even one the sentence can't show: one used
   **on a hex** (`POINT_TARGET`) is aimed at a hex, so click an empty hex to aim there (a click on a unit aims at its
   hex).

## Read the tree

3. The tree lists Fire Slash's parts (click a ▾ to fold one):
   - **Settings**: how it's used, its reach, timing and cost, look and text.
   - **Values**: its numbers and formulas by name, such as `%damage`: Proto Blade's damage plus 2.
   - **When it strikes**: the moment Proto Blade's animation strikes. In it a **Hit**, with **First (its damage)**
     holding **Add damage to the hit**, and **When it lands** holding **Give a modifier**: the burn.
   - **Its own modifiers**: statuses this ability makes itself (none: the burn is the game's own). With an AI, there's
     an **AI** part too ([tutorial 35](35-how-enemies-fight.md)).
4. Click **Settings**. The panel says **Every part of the ability, as the game reads it. Pick a part on the left to
   change it.**, then its settings by section: **Using it**, **Reach**, **Area**, **Timing and cost**, **Look**,
   **Text and family**. Each has its plain name with the game's beside it (**How it is used** `AbilityBehavior`), and
   chips, numbers or switches to change it. A setting Fire Slash leaves out says what the game uses instead, such as
   **not set: the game uses 0**, with **Set** to give it a value of its own.

   ![Fire Slash in the advanced view, its settings picked](images/t34-tree.png)

   (In these pictures the game's characters and tiles are shown as stand-ins; in Mod Studio you see the game's own.)

## Look at an action

5. Click **Give a modifier** in the tree. The panel shows its name, **In the file: ApplyModifier**, what it does, and
   **Up**, **Down**, **Duplicate**, **Copy**, **Paste after**, **Switch off**, **Delete** and **+ Add an action**.
   Under them, each of its parameters: **Modifier** (`modifier_burning`, the game's burn, with **Pick a modifier…**
   under it and what it names in words beside that), **Who** (`%HITTARGET`), **For turns**, **Restart its turns**.
   Formulas and names like `%HITTARGET` are in a code font, coloured by what they are: names, stats, functions,
   numbers. At the bottom, **As JSON**: the action as the file writes it, in a code box with numbered lines and its
   keys, texts and numbers coloured. Type into it as in a code editor: Tab indents, Enter keeps the indent, brackets
   and quotes close themselves, and Ctrl+Z undoes your typing. When you click away, it's taken if it reads as JSON;
   if not, the mistake is marked on its line (**Line 3, column 5: a , or } should be here**) and nothing changes.
   Under it: **Format** (indents it neatly), **Copy**, **Undo my changes** (back to what it was when you picked the
   action) and **Bigger…**, which opens it full size with **Find** (Ctrl+F).
6. Press **Switch off**. The action greys in the tree, and the panel says **Switched off: kept in the file, but the
   game doesn't run it.** The stage plays Fire Slash again: no burn this time. Press **Switch on**.

## Add an action

7. With **Give a modifier** still picked, press its **+ Add an action**. **Add an action** opens: **Used most in the
   game's abilities** first, then every action by group (**Damage and healing**, **Statuses and stats**, **Moving**,
   ...), each with its plain name, the game's name and what it does.

   ![Adding an action](images/t34-add-action.png)

   (This picture and the one of a problem below show another ability open, a copy of the game's Brutal Strike; the
   list and the problems work the same for Fire Slash.)

8. Type `health` into **Search actions** and click **Take health**: *Takes health straight away, past armor and
   shields.* It goes into **When it lands**, after the burn, and is picked.
9. Beside **Who**, press **Names**. **Who or where** lists what can go there: **Its values**, **Made by the actions
   around it**, **The game's names here**. Click `%HITTARGET`, *the unit hit*. (Or type into **Who**: `%HIT` lists
   the names starting with it, each with what it stands for; Up and Down pick one, Tab or Enter puts it in.)
10. **Health** should say `1` (if not, type `1` and press Enter). The stage plays it again: **What happened** shows the
    orc losing one more health than before.
11. Press **Sentence**. The sentence can't say this, so it says **This ability does more than the sentence can say.**
    and **Change it in Advanced, where every part of it is.** Press **Advanced** to go back. (**Undo** takes changes
    back one at a time; when an ability can be said as a sentence after all, **Edit it as a sentence** appears.)

## Pick names instead of typing them

12. Click **Hit** in the tree. Under **Effect** (`EffectName`), press **Pick an effect…**: your mods' effects and the
    game's, with a search box, and **+ New from art…**, **+ New particle effect…** and **+ Variant of an effect…** to
    make one, as the sentence's look chips have. Click one: it goes into **Effect** as the game reads it, and the line
    beside **Pick an effect…** says what it is. Press **Undo** to put the old one back.
13. Every field that names something of the game's has its picker the same way: **Pick a unit…** for what a summon
    makes (your mod's units first, then the game's, then your other mods'), **Pick an ability…**, **Pick a modifier…**
    (this ability's own first), **Pick a projectile…**, **Pick a sound…** (with **My own file...** beside it), **Pick an
    icon…** (with **My own picture...**) and **Pick an animation…** (what Proto Blade plays). Each writes the name the
    way the game reads that field: some fields want `#` before the name, and the picker puts it there for you. You can
    still type any name the game takes into the field.

## Move actions around

14. Drag **Take health** in the tree, and hold it over the top half of **Give a modifier**: a line shows where it will
    go, the list it goes into is tinted, and beside the pointer it says **Take health: before Give a modifier**. Let
    go: it moves there and stays picked. Over an event or a list (**When it lands**, **If it holds**, **Otherwise**) it
    goes first in it, as in a **For each**'s lists; over the middle of an action holding one list (**Repeat**, **Wait,
    then**) it goes last in that list; over **+ Add an action**, last in that event. It can't go inside itself. **Undo**
    takes a move back, and **Up** and **Down** move it from the keyboard.

    ![Dragging an action in the tree](images/t34-drag.png)

15. **Copy** puts an action on the clipboard; **Paste after**, on another action, puts a copy after it, and **Paste
    here**, on an event or a list, last in it. It pastes into another ability too, and into a text editor as its JSON
    (and back). With a part picked in the tree, **Ctrl+C** and **Ctrl+V** do the same. **Duplicate** copies an action
    right after itself.

## Values, formulas and problems

16. Click **Values**: **Numbers and formulas by name. Actions read a value as %name, a formula as expr(%name); ...**
    Fire Slash's `damage` is of the kind **Formula**; **+ Add a value** adds another.
17. Click **Take health** and type `%damage` into **Health**. The chip at the top turns into **1 problem in its parts**,
    and under the field: **The value damage is a formula, so %damage reads 0 here: write expr(%damage).**

    ![A problem and its fix](images/t34-problem.png)

18. Press its fix, **Write expr(%damage)**. The problem goes, and the stage shows the hit taking as much health as
    Fire Slash deals. Too strong: press **Undo** twice, back to `1`.
19. Beside a formula's field, **f(x)** opens **Writing a formula**: how formulas are written, the `expr()` trap, the
    names it can read, and **Functions**, every function the game has (click one to put it in). Typing does the same:
    `%` lists the names, `#` the stats, a word the functions; a part of a formula the game can't read is underlined
    where it is. The problems chip at the top lists every problem with where it is; click one to go there.
20. Under each formula, what it comes to for the character on the stage, worked out as the game works it out: `damage`
    says **= 8 for Proto Blade**. A formula that reads the unit it is used on (`%TARGET`, a hit) says **depends
    on the target**; one picked at random says so after its number.

## The whole ability as JSON

21. Click **Settings**, then **The whole ability as JSON…** at its top. Every part of Fire Slash opens as the game
    reads it, full size, with its line numbers and the problems on their lines. Ctrl+F finds a word (Enter goes to
    the next). **Apply** takes your changes as one change (**Undo** takes it back); **Cancel** leaves it as it was.

## A status of its own

22. Under **Its own modifiers**, press **+ Add a modifier**: **Modifier fire_slash_status**, with **No action of this
    ability gives it yet.** Its fields: **Name players read**, **Description players read**, **Stats added**, **Stats
    multiplied**, **States while it lasts**, **Icon on its unit**, and more. **+ Add an event to the modifier** gives it
    actions of its own, such as **As its unit's turn starts**.
23. A modifier is given by a **Give a modifier** naming it in **Modifier**. You don't need this one: press **Delete this
    modifier**.

## Save

24. Press **Save**. Fire Slash is saved as the game reads it, every part, and the list marks it **Advanced**. Parts
    Mod Studio has no words for are kept as they were.

## If something goes wrong

- **"... needs ...; without it the ability doesn't load":** a needed parameter is empty. Press **Add it (...)**.
- **"the game has no action ..., so the ability doesn't load":** a file edited by hand names an action the game hasn't.
  Delete it and add the right one from **Add an action**.
- **"the game never sends this event, so its actions never run":** move its actions to another event.
- **"the game can't read this formula, so the ability doesn't load: ...":** the line under the field says what's
  wrong, and the place is underlined in the field. **f(x)** shows how formulas are written.
- **"Line 3, column 5: a , or } should be here" under a JSON box:** it only takes JSON that reads. Fix the marked
  line, or press **Undo my changes**.
- **"no ability defines the modifier ...":** **Modifier** names a status no ability has. Check its spelling.
- **"the status ... shows an icon in the fight but has no name or description in English ...":** a modifier of its
  own with an **Icon on its unit** shows that icon over its unit, and a player who clicks it reads nothing. Write its
  **Name players read** and **Description players read** on its part (pressing the warning picks it).
- **"It has no description yet: write one in Advanced (Settings, under Text and family)":** the sentence no longer
  writes the skill card's words for it. Write them under **Description players read**.

## Where next

- [How enemies fight](35-how-enemies-fight.md): the AI that picks an enemy's abilities.
- [A quick fight](40-quick-fight.md): try Fire Slash in a fight inside Mod Studio.
