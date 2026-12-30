# 20. Checks and their fixes

## What you'll make

An ability with nothing left in its **Checks**. You learn what each check means, how its one-click fix works, and what
the screen does with an ability that does more than the sentence can say.

## Before you start

- An ability on the ability screen ([tutorial 13](13-first-ability.md)).

## Read the checks

1. Look at **Checks**, on the right of the ability screen. Each check is a short line with a mark, and most have a
   button with blue words under them: its fix.

   ![Checks on a new ability: no icon, and its fix](images/t20-checks.png)

2. Press a fix. It changes the ability at once (the sentence and the skill card follow) and plays it again.
3. When nothing is left, the checks say **All good: Proto Blade can use Fire Slash in a fight.**

## What each check means

| The check says | What's wrong | Its fix |
|---|---|---|
| it has no icon, so its button in the fight is blank | no icon | **Pick an icon** |
| it is strong and has no cooldown, so it can be used every turn | a strong ability usable every turn | **Wait 2 turns between uses** |
| ... is 4 hexes away, out of ...'s reach | the enemy it's aimed at is too far | **Make it reach up to 4 hexes away** |
| ... is too close for ... to use it on | it has a shortest reach | **Let it be used up close** |
| a hit does no damage | an amount that comes to 0 | **Make it deal ...** |
| it costs 3, but ... has only 2 action points a turn | more than the user can pay | **Make it cost 2** |
| its user's body has no ... animation, so it plays ... instead | the user's body lacks that animation | **Play ... instead** |
| ... plays the body's Attack for its Special attack | the one trying it has no animation of that name: the game plays a stand-in | **Play its Attack instead**, or on the workbench **Choose what plays as ...** and **Draw a ... in your art** |
| ...'s shot starts from its cast point instead: the body has no ... point | its shot or cast effect starts from a point the one trying it lacks | **Add a ... point (on the workbench)** |
| ...: the ... it plays never fires the ... moment, so ... | what waits for that moment never comes | **Add the ... moment (on the workbench)** |
| nothing is ever in its reach | a reach of nothing | pick another reach |
| its least reach, ..., is beyond its reach, ... | its shortest reach is longer than its longest | pick another reach |
| it can't be used on ... | the target doesn't fit the kind | aim at another unit |

Checks about aiming (out of reach, too close, can't be used on) are about the unit you aimed at on the stage: aim
elsewhere and they may go away by themselves. Checks about the body (an animation, a point or a moment it lacks) are
about who tries it, once the stage has drawn them: the fixes **(on the workbench)** open your character there (asking
to save the ability first) and do it, as [tutorial
10](10-levels-and-abilities.md#when-its-body-lacks-what-an-ability-needs) shows. The others are about the ability
itself.

## The game's own checks, and who uses it

Stop changing it for a moment and the game checks the ability itself, in the background: it reads your mod with the
ability as it is now (saved or not) and runs its own ability check. What it finds joins **Checks**:

| The check says | What's wrong | Its fix |
|---|---|---|
| the game can't read ... at OnAbilityAction › ... › AddDamage › Type, so it doesn't load and no unit can use it (the game says: "...") | a part the game can't read; in **Advanced** the line is marked where the game stopped | change that part |
| its icon ... is in neither the game's pictures nor the mod's, so it shows without one | an icon name nothing has a picture of | **Pick an icon** |
| no unit has it yet: give it to a character as its basic attack, one it always has or a pick | no character of the game or your mods has it (its skills, picks or skill pool) | open a character and give it to it |
| nothing in it uses its value ... (Advanced abilities) | a value the ability never reads | **Take out the value ...** (also in **Advanced**, on the value) |

Above the checks, **Used by** names who has the ability: each character of your mod is a link that opens it on the
workbench (asking first to save the ability's changes), the game's units by name.

You can save with checks left: they're there to help, not to stop you.

## Abilities the sentence can't say

The sentence covers the common kinds of ability. The game's abilities can do much more (several hits in a row,
summons, conditions...), and so can an ability file written by hand. Mod Studio never changes what it can't show in
the sentence: such an ability opens in the **Advanced** view, where every part of it can be changed.

4. You'll meet this with a copy of one of the game's bigger abilities ([tutorial 33](33-copy-a-game-ability.md)), or
   an ability file written by hand or copied in from elsewhere, like the example in the picture
   (`studio_tutorial_chain`, a copy of a game ability with a different cooldown). Open such an ability (from
   **Abilities in this mod**, or a character's card). The card's heading says **studio_tutorial_chain, every part**,
   and **Advanced** is picked at its top right: a tree of the ability's parts on the left, the part picked beside it.

   ![An ability beyond the sentence, in the Advanced view](images/t20-advanced.png)

5. You can still **Play it** on the stage, read its checks and see its skill card. In the list of abilities, it's
   marked **Advanced**. **Sentence** shows what the sentence would say, and that it does more than that.
6. Change it in the **Advanced** view ([tutorial 34](34-advanced-ability-editor.md)): every action the game's
   abilities can do, each in plain words, with problems marked where they are and a one-click fix for most.

## If something goes wrong

- **A fix didn't fix it:** another part of the ability causes it too. Read the check again after the fix.
- **"the game didn't load this ability: is the mod switched off, or does its file have a mistake?":** a file edited
  by hand has a JSON mistake. Mod Studio's log, and the game's own checks ([tutorial 21](21-link-to-the-game.md)), say
  where.

## Where next

- [Connecting to the game](21-link-to-the-game.md): try your character and abilities in the real game.
