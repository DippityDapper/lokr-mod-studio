# 19. Trying an ability

## What you'll make

Fire Slash tried on the stage until it does what you meant: played with the game's own fight rules, aimed at
different enemies, and read in **What happened**, so you know what it really does before any player sees it.

## Before you start

- Fire Slash on the ability screen, tried by Proto Blade ([tutorial 14](14-kinds-and-targets.md), Before you start).

## The little fight

The stage is a small fight of its own: the character trying the ability on the left (here Proto Blade), three of the
game's orc warriors on the right (**1** next to it, **2** and **3** further away), and, for an ability that helps, one
of the game's heroes beside it. The ability is played with the same rules as the game's fights, so the numbers are the
ones a player would see.

## Play it

1. Press **Play it** (it reads **Play again** once the ability has played: with **Play after every change** ticked,
   it plays by itself when you open it and after each change). Proto Blade uses the ability: it plays its animation, the
   hits land at the moment they would in the game, the damage floats over each unit hit, health bars drop, and
   statuses appear beside them. Every unit on the stage keeps its health bar, also before anything has played and when
   the ability can't be used where it is aimed.

   ![Fire Slash being played](images/t19-playing.png)

2. When it's done, read **What happened**, beside the stage. One line per unit touched, then the ones it didn't
   touch:
   - **Orc Warrior 1: 8 magic damage, health 9 to 1, a burn for 2 turns.**
   - **Not touched: Orc Warrior 2, Orc Warrior 3.**

   Other things it can say: **missed**, **dodged it**, **defeated**, **healed 6, health 3 to 9**, **armor 4 to 0**,
   **nothing changed**.
3. The button now says **Play again**. Hits vary a little each time, as in the game: play it a few times to see the
   range.

## Aim it elsewhere

4. Click another enemy or hex on the board. The ability is aimed there, its reach and area are shown, and **What
   happened** says what it's aimed at and how far away (**Aimed at Orc Warrior 1, 1 hex away.**). If it can't reach,
   it says so, and the checks offer a fix ([tutorial 15](15-reach-and-areas.md)).

   ![Aimed at an enemy out of reach](images/t19-aimed.png)

5. The legend under the stage names each colour: **... 's reach**, **What it hits**, **What it's aimed at**, **Out of
   reach**.

## Play after every change

6. Leave **Play after every change** ticked: the ability plays by itself when you open it, and each change to the
   sentence plays it again, so you see each change's effect at once. Untick it to play only when you press
   **Play it**.

## Who tries it

7. The note on the left says who: **Tried on the stage by Proto Blade.** Opened from a character's workbench
   (its card's **Edit**, or **+ New ability**), that character tries it, with its stats and its body's animations;
   opened from the mod page's **Abilities**, whoever was last picked for it does, else the character of yours that has
   it (a hero before an enemy; one open on the workbench as it is there), else the game's Gerald.
8. **Pick who tries it**, under the note, picks someone else: your mod's characters, the game's heroes or its enemies
   ([tutorial 13](13-first-ability.md#pick-who-tries-it)). The stage, what happened, the checks and the skill card
   follow them; your changes stay.

## If something goes wrong

- **"... never used it":** the ability couldn't be used at all (out of reach, wrong target). The lines before say why.
- **"it was used, but nothing happened to anyone":** it hit no one, or did nothing the rules count (a push into a
  wall, say).
- **"it hadn't finished after 30 seconds":** something in the ability keeps it going. Check its parts.
- **"the game didn't load this ability":** its file has a mistake, or the mod is switched off. The checks say more.
- **"the game's rules stopped with ...":** something unexpected happened while it was played. Mod Studio's log says
  more.

## Where next

- [Checks and their fixes](20-ability-checks.md).
- Try it in a whole fight, turn by turn, without the game: [a quick fight](40-quick-fight.md) (**Quick fight**, under
  **Play it**).
- Try it in the real game: [connecting to the game](21-link-to-the-game.md), then **Try in game**, under **Play it**
  ([tutorial 42](42-show-and-try-in-game.md)).
