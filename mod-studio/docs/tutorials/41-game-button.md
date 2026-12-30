# 41. The Game button: fight controls and Click through

## What you'll make

Nothing new: you learn the **Game** button under Mod Studio's top bar, which follows the running game wherever it is
and drives it for you. In a test fight you win, lose or restart it from Mod Studio, change a unit's health or who plays
it, add an enemy, and read what happened, without touching the game. When the game waits for a click, Mod Studio
clicks it for you.

## Before you start

- Mod Studio connected to the game ([tutorial 21](21-link-to-the-game.md)).
- A test fight to try the fight controls in ([tutorial 23](23-test-fights.md)): **Fight with it** beside Proto Blade on
  Bog Raiders' page, then **Play**.

## Where the game is

1. Look at the **Game** button: a green square, then where the game is in a few words, such as **Atlas: roster,
   Gerald** or **Map: Krum'Thak's Dominion, node n7**, and the profile it plays on (**· on your own profile**).
2. Press it. A panel drops down over the page. **Where the game is** says it in more lines: the screen, what is open on
   it, the run's adventure, node, gold and heroes, the profile. **Edit this** beside a character of your mod opens it
   on the workbench.
3. At the top right, **Play test…** sets up a test fight ([tutorial 23](23-test-fights.md)). At the bottom, **More…**
   shows **Test profiles**, **Go to**, **Run** and **Snapshots** ([tutorial 24](24-test-profiles.md)); **Less** folds
   them again.
4. Press the **Game** button again to fold the panel.

## In a test fight

5. Start a test fight with **Fight with it** (then **Play** in the dialog it opens), and press the **Game** button. It
   now says the fight, the room, the round and whose turn it is: **Test fight: Cave Wolves room 2, round 3, Gerald's
   turn**.
6. Under **Where the game is**, a line says **This is a test fight: the game saves nothing until you leave it.
   Leaving goes back to the game's title screen and reads your save again.**, with **Leave the test fight** beside it.
   Under it, **Fight controls** has three rows:
   - **Fight**: **Win**, **Lose**, **Beat the enemies** (every enemy defeated), **Restart the fight**, **Restart the
     room** and **Next room**.
   - **Help**: **Heal everyone**, **Refill actions**, **Unlimited actions** and **AI plays my side** (each says
     whether it is **on** or **off**).
   - **Time**: **Pause** (then **Go on**), **Step a turn**, and **Speed** with **−** and **+**.

   ![The Game button's panel in a test fight: where the game is, the fight controls, what happened](images/t41-fight.png)

   (In these pictures the test fight is played by a stand-in for the game, with Gerald and a Bog Troll of a mod.)

7. Press **Win**. A line under the controls says **Win: done**, then **The fight is won** once the game has decided.
8. On the right, **What happened** lists the fight's actions as they happen, round by round and turn by turn: who used
   what on whom, the damage, statuses put on, units defeated.

## The units in the fight

9. Under the controls, **... units in the fight** lists each unit: its side, who plays it, its health, armor,
   actions and statuses. Your side's cards are blue, the enemy's red; a neutral unit no one plays, such as a villager,
   has a grey card that says **neutral**.
10. Press **Controls** on one. Its card opens:
    - **Health**: **−** and **+**, **Full**, and **Defeat** (or **Revive** for a defeated one). Under them, **or
      type:** its exact health (**1** up to its most, said beside it as **of 40**), sent when you press Enter or
      click away.
    - **Played by**: **You**, **AI** or **No one**.
    - **Status**: press the status button and pick one from the game's statuses (**Stunned**, say), set its turns
      with **−** and **+** (past 9 turns comes **for good**: it never runs out), or type them under them (up to 999,
      or **for good**, or **-1**), then press **Put on**; **Take off** lists the statuses it has, each with a **×**.
      A number Mod Studio can't send says why under its box.

    ![A unit's controls: health, who plays it, statuses](images/t41-unit.png)

11. At the top of the list, **Add a unit**: press **Pick a unit…** and pick one from the list (such as Orc Warrior, or
    one of your mod's characters), pick **Your side** or **Enemy side**, and press **Add**. It joins the fight at once,
    at the end of the list, so **Add** stays where it was for the next one.

If the game can't do something, the line says why, in words (**Next room: room 3 of 3 is the last**, in a fight's last
room).

## When the game waits for a click

The game sometimes stops and waits for a click: a new unlock on the atlas, a comic or a book on the map, the victory
sign after a fight. The **Game** button says so first (**Atlas: a new unlock is waiting for a click**), and the panel's
first line says it too.

12. Press **Click through** beside the **Game** button (with the panel open, it is on the panel's first line). Mod
    Studio clicks it in the game and says **Clicked through the unlock reveal** for a moment.

    ![A new unlock waiting for a click, with Click through](images/t41-waiting.png)

13. A book asking you to choose shows **Choose a reply** instead. Press it: the panel lists the book's replies,
    **Reply 1**, **Reply 2** ..., in the order the book lists them. Press one to pick it in the game.

A message asking a question has no click to give: answer it in the game.

## If something goes wrong

- **"No game is connected: start the moddable game with Steam's Play (installed with the installer), or with -dev (built by hand).":** connect the game first
  ([tutorial 21](21-link-to-the-game.md)).
- **The fight controls aren't there:** the game isn't in a fight. Start a test fight with **Fight with it** or
  **Play test…**.
- **"Win: ..." says the game couldn't:** the game was between turns or changing rooms. Try again in a moment.
- **"Couldn't click through: ...":** what waits isn't something the game lets Mod Studio click. Click it in the game.
- **Click through is grey:** the game is on your own profile, where it takes only your own clicks. Hover it to read
  so (outside a fight a line under it says it too, while in a fight the controls keep their place); click it in the
  game, or use a test profile ([tutorial 24](24-test-profiles.md)).
- **The panel says "This game tells only where it is":** the game is older than Mod Studio. Build it again
  ([tutorial 1](01-install.md)).

## Where next

- [Show in game and Try in game](42-show-and-try-in-game.md).
- [Test fights and play tests](23-test-fights.md).
