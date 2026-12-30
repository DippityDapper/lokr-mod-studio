# 50. More kinds of ability

## What you'll make

The sentence can say more than strikes, shots, blasts, heals, statuses, pushes, pulls and dashes. In this tutorial
you try each of the further kinds:

- a **summon**: "Proto Blade summons Golem next to itself for 3 turns";
- a **cleanse**, a **teleport** and a **swap**: "cleanses a burn from one ally", "teleports next to one enemy",
  "swaps places with one ally";
- **several times**: "..., 3 times";
- an **if**, and **one or the other at random**: "then if it has a burn, gives it a stun, otherwise gives it poison";
- **a formula of your own** in any amount: "= stat(%CASTER, #attackDamage) * 2";
- **always on**, a trait: "Proto Blade always has +2 armor, and when hit deals 1 true damage back";
- **a status of your own**, on its card: its name, icon, what it changes while it is on, what it does each turn and
  when hit.

Each one is written into the same ability file as the Advanced view and the flow view use, so you can switch views at
any time; the game reads it as it reads its own abilities.

## Before you start

- A mod with a character to try abilities with ([tutorial 13](13-first-ability.md) made one: Proto Blade).
- The ability screen open on a new ability ([tutorial 13](13-first-ability.md), steps 1 to 3).

The in-program tutorial **More kinds of ability** (Tutorials menu, Abilities) walks through the same steps.

## The new kinds

1. Click **New ability**. **What it does** now has thirteen kinds, three to a row. The new ones:
   - **Summon**: calls a unit to fight beside it.
   - **Cleanse**: takes a status off someone.
   - **Teleport**: appears somewhere else at once.
   - **Swap places**: trades places with someone.
   - **Always on**: a trait, never used, always there.
2. You can also change an ability's kind later by clicking its verb in the sentence (**strikes**, **summons**, ...).

   ![What it does: thirteen kinds](images/t13-kinds.png)

## A summon

3. Pick **Summon**. The sentence: **Proto Blade summons Golem next to itself for 3 turns.**
4. Click **Golem**: **Which unit it summons** lists your mod's own units first, then the game's, then the other mods'.
   Pick one. It appears on Proto Blade's side and plays as it does (the AI plays it for an enemy).
5. Click **next to itself** to choose **On a hex** instead; the sentence then says how far away the hex can be.
6. Click **for 3 turns**: a stepper. Past 4 turns, **for good**: it stays until it falls.
7. Click **Play**. The summon appears on the stage; after its turns it is taken away, as the game takes its own
   summons away (a status of the ability's own, **Summoned**, whose end removes it).

   ![A summon](images/t50-summon.png)

   (In these pictures the game's characters and tiles are shown as stand-ins; in Mod Studio you see the game's own.)

A unit you summon needs a name: when it has none, the checks say so (the fight would show it without one). Name it on
its workbench.

## Cleanse, teleport and swap

8. **Cleanse**: "Proto Blade cleanses a burn from one ally up to 3 hexes away." Click **a burn** to pick another of the
   game's statuses or one of your mod's own. **one ally** can also be **itself**, **one enemy** (to take a shield off
   it) or **every ally** in an area.
9. **Teleport**: "Proto Blade teleports to a hex up to 4 hexes away." Click **to a hex** to aim it at **one enemy** or
   **one ally** instead: then click **next to** to choose who moves: **Its user, next to the target** (a shadow step) or
   **The target, next to its user** (a hook). Add "then hits it" for a strike as it lands.
10. **Swap places**: "Proto Blade swaps places with one ally up to 4 hexes away." The target can be an enemy too.

A cleanse can also be a "then" part: **Add "then …"** offers **Take a status off**, **Restore armor** and **Finish it
off** beside damage, heals, statuses, pushes and pulls. **Finish it off** comes with an if: "then if it has less than 3
health, finishes it off" (click **3** to change it, or **it has less than** to drop the if).

## Several times

11. Make a strike again (click **summons**, pick **Strike**).
12. Click **Add "then …"** and pick **Several times**. The sentence ends with **2 times**. Click it for a stepper, or
    type up to 9. Everything the ability does, its "then" parts too, happens that many times, each time as if it were
    used again: three hits, three status checks.

## If, otherwise, and one or the other

13. Click **Add "then …"** and pick **If …**. A new part: **then if it has a burn, gives it a stun for 1 turn.**
14. Click **it has** to change what it asks: **If it has a status**, **If it is low on health** ("if it has less than
    5 health"; click **5** to change it), **One or the other at random**, or **Always (no "if")** to drop the if.
15. Click **gives** to change what it does when it holds, as for any "then" part.
16. An if can say what it does otherwise: pick **One or the other at random** from **+** (**Add "then …"**) to see
    both: **then at random gives it a stun for 1 turn or hits it for ...**. Click either part's verb to change it, and
    the **✖** after the second part to take it out (for an if: **Nothing otherwise**).

    ![An if, and what it does otherwise](images/t50-if.png)

## A formula of your own

17. Click the damage (**6 (Damage)**). Under the box for a number of your own, **Or a formula of your own** is a code
    box for formulas: it colours what you type and completes names, stats and functions.
18. Type `stat(%CASTER, #attackDamage) * 2` and press Enter. Under the box, what it comes to for the caster on the
    stage: **= 12 for Proto Blade** (its damage, 6, twice). The sentence shows **= stat(%CASTER,
    #attackDamage) * 2**, and the stage plays it. A formula the game can't read is refused with the reason, and a
    value's name alone (`%damage`) is refused too: the game reads a formula named that way as 0.

    ![A formula of your own](images/t50-formula.png)

## Always on

19. Click the verb and pick **Always on**. The sentence: **Proto Blade always has +2 armor.** An always-on ability has
    no cooldown, cost or look: it is a trait, given to Proto Blade with its other skills, never used.
20. Click **+2 armor**: **What it always has**, its card.
    - **While it is on**: each stat it changes, with its value typed, **adds** or **multiplies** (click to switch), and
      **Take out**. **Add a stat it changes** lists health, armor, damage, move, ranged range and the rest.
    - **States**: switches such as **can't be knocked back**, **can't be stunned**, **can't burn**.
    - **An effect on the unit while it is on**: an effect's name, the game's or one of your own (made on the effects
      screen, with a shader preset for a tint or a glow).
    - **At the start of each of its turns**: **Nothing**, **Heals itself** or **Takes damage**, with how much.
    - **When it is hit**: **Nothing**, **Heals itself** or **Deals damage back** (to the one who hit it), with how much
      and what kind of damage.

    ![What it always has](images/t50-always-card.png)

21. Click **Done**. The sentence follows: **Proto Blade always has +2 armor, can't be knocked back, and when hit deals 1
    true damage back.** **Add …** after it adds **At the start of each turn …** or **When hit …** directly.

    ![An always-on trait](images/t50-always.png)

The game's own simple traits (Stoic Stance, Thickbark, Warm Blooded and others) open this way too.

## A status of your own

22. Make a **Give a status** ability. Click its status (**a stun**): under the game's statuses, **+ A new status of
    your own…** opens a status card.
23. The card is the always-on one's, with a **Name**, a **Description** (what players read on its icon) and an
    **Icon** above it: its picture, its name (typed, if you know it) and **Pick an icon...**, which opens the icons
    the game's statuses show beside a unit's health (search them by name). **My own picture...** there makes one
    from a PNG or an art file, written into your mod as `assets/images/Asst_EncounterModifierIcons_<its id>.png` at
    the game's 64 pixels; your own are listed first after that. **Cancel** comes back to the card as it was. Its id
    (shown at the top, such as `withering_hex_status`) is shared by every ability of your mod: any of them can give it,
    cleanse it or ask for it in an if.
24. Fill it in and click **Done**: the ability gives your status. Its chip offers **Change … on its card…** after that.
25. The status's choices list **Your mod's own statuses** once each, with the abilities giving them (**given by Hex,
    Withering Touch**). The quick fight's tools card lists them too.

Every other field and event of a status is in the Advanced view of the ability defining it (its Modifiers).

## When the sentence can't say it

An ability doing more than these kinds (an if inside an if, a summon followed by a teleport, a status with an event
the card hasn't) opens in the Advanced view, with a line saying why, as before ([tutorial 20](20-ability-checks.md)).
Nothing you write there is lost: the sentence comes back when the ability fits it again.

## What's next

- [Tutorial 34](34-advanced-ability-editor.md): the Advanced view, every part of an ability.
- [Tutorial 40](40-quick-fight.md): try your summons and traits in a quick fight.
