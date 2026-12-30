# 17. Statuses and "then"

## What you'll make

Fire Slash's second part: after the hit, **then** it gives the enemy a burn. You learn the statuses an ability can put
on a unit, how long they last, and the other things a "then" part can do.

## Before you start

- Fire Slash on the ability screen, tried by Proto Blade ([tutorial 14](14-kinds-and-targets.md), Before you start).

Tutorial 13 already set some of what this tutorial looks at. Each step here says what to pick; if Fire Slash already
has it, just read along. The pictures were taken partway through, so the sentence in them may not match yours
exactly.

## Add a "then" part

1. If Fire Slash already ends in **..., then gives it a burn ...** (from tutorial 13), it has its "then" part: read
   steps 1 to 3 and go on at step 4. Otherwise, after the sentence, click **Add "then ..."**: **Then it...** The
   choices: **Damage**, **Heal**, **A status**, **Push**, **Pull**.

   ![Then it...: what the second part does](images/t17-then-choices.png)

2. Pick **A status**. The sentence grows: **..., then gives it a stun for 1 turn.** The skill card follows.
3. To take a "then" part out again, click the **✖** box after it.

A "then" part happens to **it** (the target) by default. Click **it** to choose **Itself** instead, for an ability
that hits an enemy and then heals or shields its user. An area ability's "then" happens to **them**, everyone hit.

## Pick a status

4. Click **a stun**: **Which status**. These are the game's own statuses, working as they do in its fights:
   - **a stun**, **sleep**, **a freeze**: the unit is put out of action for a while.
   - **a burn**, **poison**, **bleeding**: damage over its turns.
   - **roots**: it can't move.
   - **−1 move**: it walks less far.
   - **a shield against the next hit**: as it says.
   - **+2 damage**, **+2 armor**: boosts, for abilities that help (scroll the list to see them all).

   ![Which status](images/t17-status-choices.png)

   Under the list:
   - for **−1 move**, **+2 damage** and **+2 armor**, **or type:** sets how strong it is (the move taken, the damage or
     armor added);
   - **Any status of the game's or a mod's…** opens every status there is: your mod's first, then the game's, then
     the other mods';
   - **or a status's id:** takes the id of a status of your own (a letter or _, then letters, digits and _), such as
     one another of your abilities defines.

5. Pick **a burn**.

## How long it lasts

6. Click **for 1 turn**: **How long**, a small stepper with **−** and **+**. Press **+** for **for 2 turns**. Its line
   says what that means: **Counted on the target's own turns: it wears off after 2 of them.** Past **for 4 turns**,
   **+** gives **for good**: it never wears off. Under the stepper, **or type:** takes any number of turns up to 99, or
   **-1** or **for good**.

   ![How long: a stepper and what it means](images/t17-turns.png)

7. Press **Play it** (**Play again** once it has played). On the stage, a small mark appears beside the enemy's health
   bar when the burn is put on, and **What happened** says **a burn for 2 turns**.

## Other "then" parts

- **Damage**: a second hit, *then hits it for 3 physical damage*, with its own amount and type.
- **Heal**: *then heals itself for 3 health*: pick **Itself** for a life-stealing strike.
- **Push** and **Pull**: *then pushes it 1 hex back*. Click the distance to change it; a wall or another unit stops
  the push sooner.

A **Give a status** ability puts a status on as its main part: *gives one enemy a stun for 1 turn*, with the same
choices.

## If something goes wrong

- **Add "then ..." isn't there:** the ability already has as many parts as the sentence can say.
- **The status doesn't show in What happened:** the hit missed, or was dodged (it says so), or the target was
  defeated by the hit first.

## Where next

- [Cooldown, cost and the look](18-cooldown-cost-and-look.md).
