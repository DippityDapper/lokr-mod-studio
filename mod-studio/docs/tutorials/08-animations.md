# 8. Animations and stand-ins

## What you'll make

Nothing new: you learn which animations the game plays for a character and when, how to see them on the stage, and
what happens when a body doesn't have one. Knowing this, you draw only what your character needs.

## Before you start

- A character with a body: a game unit's ([tutorial 4](04-game-body-and-size.md)) or your own art (tutorials
  [5](05-art-aseprite.md) to [7](07-art-png-frames.md)). The pictures use Proto Blade from its Aseprite file.

## The animations the game plays

| In Mod Studio | When the game plays it | Loops |
|---|---|---|
| **Idle** | standing still, most of the time; **every body needs it** | yes |
| **Fidget** | now and then while standing, as an extra | no |
| **Walk** | moving from hex to hex | yes |
| **Run** | running, where the game or an ability asks for it | yes |
| **Attack** | the basic attack and most strikes | no |
| **Special attack** | abilities that ask for it | no |
| **Cast**, **Cast 2**, **Cast 3**, **Cast 4** | spells and other abilities that ask for them | no |
| **Hurt** | being hit | no |
| **Death** | being defeated | no |
| **Dodge** | dodging a hit | no |
| **Victory** | winning the fight | yes |
| **Appear** | appearing, where the game asks for it | no |
| **Talk** | talking, where the game asks for it | no |

Each ability says which animation its user plays ([tutorial 18](18-cooldown-cost-and-look.md)), so an ability you
make can ask for **Cast 2** while another plays **Attack**. With your own art, its chip names your animation too:
**Cast 2 (zap_v2)**.

The names in this table are what Mod Studio shows. Your art's animations can have any names: each plays as one of
these (or more than one, or none) as you set it under **Your animations** ([tutorial
5](05-art-aseprite.md#what-each-tag-plays-as)). The **More…** of a **Plays as** button has the rest of the game's
special animations: the facing variants of the attacks (**Attack aimed 45°** and the like, for views that aim), a
**Still** pose, the portrait poses, moods such as **Angry** and **Afraid**, and teleporting in and out.

## See them on the stage

1. Open Proto Blade on the workbench. In **Body and animations**, under **The game's animations** (with your own art,
   below **Your animations**), it lists its animations, the main ones first (Idle, Walk, Attack, Hurt, Death, Cast, Cast
   2, Talk). Each line says **Loops**, or how long it lasts, or, for one its body lacks, what plays instead. With your
   own art, each also says which of your animations it comes **From**.
2. Click **Attack**. It attacks on the stage, the label at the stage's bottom right says **Playing: Attack**, and the
   line under the stage says **Attack plays on the stage.** An animation that loops keeps playing; one that doesn't
   plays once, then it stands again.

   ![Proto Blade's Attack playing on the stage](images/t08-animation-playing.png)

3. Scroll down the list. At its end, a button **... more animations** shows the rest (Run, Special attack, Dodge,
   Victory, and a few that some of the game's units have for special moments, such as **Badly hurt**, **Frozen**,
   **Afraid** or **Heroic pose**), and **Fewer animations** hides them again.

## When an animation is missing

A body that lacks an animation doesn't break the game: something else plays in its place, as in the game itself.
The list says what, on each missing animation's line:

- **Missing: ... plays instead**: another of its animations plays in its place. With your own art, Mod Studio names
  it: a missing **Cast 2** plays **Cast**, a missing **Run** plays **Walk**, and most others play **Idle** (it stands).
- **Missing: it stands instead**: a game unit's body that lacks it stands still.
- **Missing: a stand-in plays**: something else plays in its place.

4. Click a missing animation, such as **Talk** for Proto Blade (its art has no talk). What plays is its stand-in: for
   Proto Blade, it simply stands. The list's line for it says so: **Missing: Idle plays instead**, and so does the line
   under the stage: **Its body has no Talk, so Idle plays instead, as in the game.** (For a game unit's body that lacks
   it: **... so it stands instead, as in the game.**)

   ![The animation list at Talk: missing, Idle plays instead](images/t08-animation-list.png)

   (In this picture the **Abilities** panel is folded, with its **Hide**, to give the list more room.)

5. To fill it in, add the animation to your art (a tag, a file or a folder named `Dodge`) and save: it appears in the
   list at once. Or give it one you have: press the **From** button on **Dodge** (it says **Pick one**) and pick one of
   your animations. One animation can play as several: Proto Blade's `Attack` can be its **Special attack** too.

   ![The From choices of Attack: each of Proto Blade's tags, and Nothing](images/t08-from-choices.png)

   **Nothing** in that list takes it away again: the stand-in plays, as the line under it says.

## Moves like

Your own art is played by one of the game's bodies, its **view**: it decides which animations the fight asks for (and
by what names), how long it waits for each one's hit, and where effects start until you place the points. A hero made
with **New character** moves like Gerald, an enemy like an orc warrior, and art keeps the body it had when you change
it.

4. With your own art, **Body and animations** has a **Moves like** row under the size and detail: press the name on it
   (**Gerald**) and pick another of the game's heroes and enemies, such as **Orc Warrior**. The stage plays your art in
   that body at once, and **Undo** takes it back.
5. A few of the game's bodies play some of their animations by names your art can't have (an attack for each way they
   aim, under names of their own). Then a red line under **Moves like** says so, and your art stands still for those:
   pick another, such as Gerald or an orc warrior.

One animation bigger, smaller, moved, turned or faded (an Attack that lunges further, a Death that lies lower) is on
the timing page: [tutorial 27](27-timing-and-points.md#bigger-smaller-moved-turned-or-faded).

## What to draw first

- **Idle** is the one Mod Studio requires: without it, a body can't be used.
- Then **Walk**, **Attack** and **Hurt**: players see them every turn.
- Then **Death**, and the animation each of the character's abilities plays.
- **Victory**, **Dodge** and the rest when you have time: their stand-ins are fine to start with.

## If something goes wrong

- **The ability checks say "its user's body has no ... animation, so it plays ... instead":** the ability asks for an
  animation the body lacks. Draw it, or let the ability play another ([tutorial 20](20-ability-checks.md)).
- **You started from a game hero such as Asra, the Dwarf, Bruxa or Gerald:** their bodies play their attack and their
  abilities' own moves under names of their own (Asra and the Dwarf one attack for each way they aim, Bruxa her voodoo
  blast; Asra's **Attack melee** for Spider Bite, Shiv and Hit 'n' Run, Gerald's **Special attack 2** and **3**, Bruxa's
  voodoo spells). Your art needs only its **Attack**: it plays for each of those attack names, on the stage and in the
  game, and the list shows it as your Attack. A move your art lacks plays the nearest it has, on the stage and in the
  game alike, and the list says which on its line: Asra's **Attack melee** and **Special attack** play your
  **Attack**, a voodoo spell your **Cast** (your **Attack** without a Cast). To give one its own look, add an animation
  of that name to your art. The game's note after **Send to game** says the same in the game's names ("Spider Bite,
  Shiv and Hit 'n' Run play its Attack (it has no AttackMelee)").
- **An ability's card says "Plays Attack", or the things to look at say "... plays the body's Attack for its Special
  attack":** the ability asks for an animation your art doesn't have, so the game plays a stand-in. Its **Choose what
  plays as ...** shows that animation here with its **From** choices: pick one of your animations to play as it, or
  draw one of that name ([tutorial 10](10-levels-and-abilities.md#when-its-body-lacks-what-an-ability-needs)).
- **Your animation doesn't show in the game's animations:** its tag, file or folder name isn't one the game knows (see
  the table above, and the names in [tutorial 5](05-art-aseprite.md#draw-it-in-aseprite)), so it keeps its own name,
  and only an ability that names it plays it. Under **Your animations**, press its **Plays as** and pick what it plays
  as.
- **"This body plays some of its animations by names your art can't have":** the body picked under **Moves like**
  aims its attacks under names of its own. Pick another under **Moves like**.
- **An animation says "Not drawn as ...: ... is set to it too and comes later":** two of your animations play as the
  same one, and only the later is used. Set one of them to play as something else.

## Where next

- [Stats and what they mean](09-stats.md).
