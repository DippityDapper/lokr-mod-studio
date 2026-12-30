# 18. Cooldown, cost and the look

## What you'll make

The last parts of Fire Slash: how often it can be used, what it costs, which animation Proto Blade plays, and how
players see it in the fight: its name, its icon and its skill card.

## Before you start

- Fire Slash on the ability screen, tried by Proto Blade ([tutorial 14](14-kinds-and-targets.md), Before you start).

Tutorial 13 already set some of what this tutorial looks at. Each step here says what to pick; if Fire Slash already
has it, just read along. The pictures were taken partway through, so the sentence in them may not match yours
exactly.

## Cooldown: when it can be used again

1. Under the sentence: **Ready again on the next turn. Costs 1 action point.** (or **after 3 turns**, if you set it in
   tutorial 13). Click the cooldown's box: **Turns before it can be used again**, a stepper. Its line says what the
   number means, such as **It can be used every turn.**

   ![Turns before it can be used again](images/t18-cooldown-choices.png)

2. Press **+** or **−** until it says **after 3 turns** (it may already, from tutorial 13). Its line now says *Once
   used, it rests 3 turns before it can be used again.* Under the stepper, **or type:** takes any cooldown up to 99
   turns.

A strong ability with no cooldown gets a check: **It is strong and has no cooldown, so it can be used every turn**,
with the fix **Wait 2 turns between uses**.

## Cost: action points

3. Click **1 action point**: **What it costs**, a stepper. Its line compares it with the user: **Proto Blade
   has 2 action points a turn; this uses 1.**

   ![What it costs](images/t18-cost-choices.png)

4. Below 1, the stepper offers **as much as an attack**: whatever the user's own attack costs. **or type:** takes any
   cost from 0 (free) to 20.

An ability that costs more than the user has a turn gets a check (**it costs 3, but ... has only 2 action points a
turn**) with a fix, **Make it cost 2**.

## The animation

5. The last line says how it looks: **As it does this, Proto Blade plays Attack.** Click **Attack**: **What its
   user plays**. The list has the animations of the user's body, by the names Mod Studio gives them: **Attack**,
   **Cast**, **Cast 2** ..., then any other the body has (its own art's animations by their own names). Under the list,
   **or a name of your own:** takes any animation's name, one the body has or one its art will have.

   ![What its user plays](images/t18-animation-choices.png)

6. Pick one; **Play it** (**Play again** once it has played) shows Proto Blade playing it as it uses the ability.

If the body of the character using the ability has no such animation, the checks say what plays instead
([tutorial 8](08-animations.md)).

The same line goes on: **It shows no effect on Proto Blade and no effect on each unit it hits. It plays no
sound.** Those boxes pick its effects (one of the game's, or one of your own:
[tutorial 38](38-effects-and-projectiles.md)) and its sounds ([tutorial 36](36-sounds.md)). An ability that shoots
also says what it shoots there.

## The name and the skill card

7. On the right, **In the game** shows the skill card players read in a fight: the icon, the name, the cost and
   cooldown (**1 action point, Cooldown: 3 turns**), and a description written from your sentence. It changes as you
   change the sentence.
8. Press **Rename** to change the name players see. Type it and press **Done**. Before the first save, **Id** in the
   same box sets the id the game knows it by (else it is made from the name); after, the box says its id, which
   stays.

## The icon

9. Press **Change icon** under the card. **Pick an icon** opens with the game's skill icons. Type part of a name in
   the search box over them (`fire`, say) and the icons narrow at once; **Enter** picks the one left.

   ![Pick an icon](images/t18-icon-dialog.png)

   (In these pictures the game's icons are shown as coloured placeholders.)
10. Click one. It goes on the card, and on the ability's button in the fight. **No icon** takes it away (the checks
    will say its button is blank). **My own picture...** uses a picture you drew
    ([tutorial 37](37-words-icons-and-languages.md)).

## If something goes wrong

- **The cooldown stepper won't go higher (or lower):** it has a lowest and a highest number (from every turn up to
  6 turns).
- **The animation you want isn't in the list:** the user's body doesn't have it. Draw it (tutorials
  [5](05-art-aseprite.md) to [7](07-art-png-frames.md)), or pick another.
- **The skill card's text isn't what you'd write:** it's made from the sentence; the name is yours to change with
  **Rename**.

## Where next

- [Trying an ability](19-trying-abilities.md).
