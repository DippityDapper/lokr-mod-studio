# 35. How enemies fight

## What you'll make

Grub the Zombie using Fire Slash in fights, and falling back when he is badly hurt. The game's AI plays enemies: on
each of their turns it scores every use of every ability they have on everyone in reach, and does the best. You set
how it moves Grub, how it picks Fire Slash's target (from a ready-made way, or like one of the game's abilities), share
that AI with your mod's other abilities, and watch it think, turn by turn, with the game's own rules, here and in a
quick fight.

In Mod Studio, **Tutorials** at the top, then **How enemies fight**, runs these steps as a guided tutorial.

## Before you start

- Grub the Zombie, an enemy ([tutorial 7](07-art-png-frames.md), [tutorial 11](11-hero-or-enemy.md)).
- Fire Slash ([tutorial 13](13-first-ability.md)).

## Give Grub an ability

1. Open Grub on the workbench. In **Abilities**, under **Its abilities, used by its AI**, click **+ Pick one**, type
   `fire` and pick **Fire Slash**.
2. Two things change. At the left of **Abilities**, under **Hide**, the **How it fights** button turns red: **How it
   fights (!)**. And the things to look at count one more: **Enemies will never use Fire Slash: it has no AI the game
   reads.** An ability made on the ability screen has no AI yet, and without one an enemy never uses it. Its fix,
   **Set how it fights**, opens the same window as the red button. Press **How it fights (!)**.

## How it fights

3. **How Grub the Zombie fights** opens: **The game's AI plays enemies: how it moves them, and how it picks each of
   their abilities.** On the left, **How it moves** and **Its abilities**; on the right, **Watch it think**.
4. **How it moves** lists the game's four ways, each with what it does and which of the game's units move so. Grub's
   is **Walks toward an enemy it can't reach yet**. Click **Walks to the nearest enemy**: *Walks to the nearest enemy
   by its path, then strikes (as the trolls do).*
5. **Its abilities** has a card for each. His basic attack, the game's **Melee Attack**, says **Uses Melee Attack on
   the nearest enemy in reach.** and **The game's own ability: its AI is as the game made it.** Fire Slash's says, in
   red, **Enemies will never use Fire Slash: it has no AI.**
6. On Fire Slash's card, press **Give it an AI: Closest first**. The card now says **Uses Fire Slash on the nearest
   enemy in reach.** This is saved into Fire Slash's file at once.

   ![How Grub the Zombie fights](images/t35-how-it-fights.png)

## Retreats when weak

7. Under **How it moves**, tick **Retreats when weak**. Beside it, **below 30 % health**: *Below 30% of its health it
   steps away from enemies instead of striking, as the game's trolls do.* Mod Studio writes a move skill of Grub's own
   into your mod (the game's RetreatIfWeakAI) and adds it to his abilities; it is saved with him. The game turns the
   plain walk off for any move skill, so his way of moving becomes **Walks to the nearest enemy**, as the trolls'.
8. Type `40` in the box and press Enter: now he falls back below 40% of his health.
9. A new heading, **Its own moves**, lists his move skill, **Retreats when weak**, with what it does: *Steps away from
   enemies when it is hurt.* Press **Change** on it. **How Retreats when weak moves its unit** opens: on the left, under
   **What it does**, each of its actions with its settings as the game reads them (such as how far it may walk away);
   in the middle its brain, edited as an ability's AI is (below); on the right Watch it think with Grub given it. Press
   **Cancel**. A move skill of the game's own shows **Copy into the mod** instead: the copy takes its place in Grub's
   abilities, and you change the copy.

## Watch it think

10. **Watch it think** plays a little fight: Grub faces Gerald and a second hero, who is hurt, with an Orc Warrior of
    his side beside him, hurt too. The board shows them as numbered hexes, with their health under it.
11. Under the tab **Action 1**, **Picked: ...** says what Grub chose on his turn, and why: the use that scored most
    wins, and *using an ability always comes before walking, and walking before passing*. Then every use it weighed,
    with its score as a bar and how it was made (**weight 2 × ... from what it looks at**, and each part's measure).
    **Not weighed** lists what it left out and why: out of reach, on cooldown, too few action points.
12. Press **Let the AI play 3 rounds**. Everyone plays under the AI for three rounds. **◀** and **▶** step through
    every decision (**Round 1: Grub the Zombie (3 of 14)**, ...), each with that moment's board and choice. **Think
    again** goes back to one turn. With **Think after every change** ticked, it thinks again after each change you
    make.

    ![Watching the AI play three rounds](images/t35-rounds.png)

## How enemies use Fire Slash

13. On Fire Slash's card, press **Change**. **How enemies use Fire Slash** opens, with **Cancel** and **Save and
    close**.
14. **Start from**, on the left: **No AI**, the ready-made ways (**Closest first**, **Finisher**, **Healer**,
    **Farthest first**, **Opens with it**, **Hits the most**, **Only when a script casts it**), **Your own**, and
    **Like the game's…**.
    Click **Finisher**: *The enemy closest to dying first; the nearer one wins a tie.* **Its score** says **Uses Fire
    Slash on the enemy closest to dying.**, and Watch it think thinks again.

    ![How enemies use Fire Slash](images/t35-ability-ai.png)

15. Click **Like the game's…**. A list of the game's abilities with an AI opens, those most like Fire Slash first (by
    whom they are used on, a hex or a unit, an area, melee, a status), each with what its AI goes for. Type a few
    letters of a name to narrow it. Click one: under the list it says what its AI does (what it goes for, its
    **Weight**, and each thing it looks at). **Use its AI** copies it onto Fire Slash as the game writes it (Undo takes
    it back in one step). **Its score** then says **Like ...'s, copied from the game.**
16. **Weight**, with **-** and **+**: *How much it counts against the enemy's other abilities (the game's basic attacks
    have about 2.4; a buff opening a fight 5).*
17. **What it looks at**: *Each part gives 0 to 1; the parts are multiplied, so one at 0 rules a target out.* Each part
    has **On**, its name, what it looks at (such as **Health its target misses**) with how that's measured, and a
    graph: what it **measured** along the bottom, what it **gives** up the side. Drag a handle to bend the curve. The
    red line marks the target of its best use (**Red line, for ...**).
18. Under the graph, **Shape: ...** offers common shapes (**Rises**, **Falls**, **Only when yes**, **S-curve**, ...),
    **Curve: ...** the curve's kind, and **Its numbers** the curve as numbers. Under them, the part's settings, such as
    **Out of**. Any change makes it **Your own**; **+ What else it looks at** adds a part.
19. Press **Save and close**. Fire Slash's card follows. Press **Done**, then **Save** on the workbench (Grub's way of
    moving is his, saved with him).

## Share it with other abilities

20. Open Fire Slash's **Change** again. Under what it goes for, press **Share it as…**, type `Cautious fighter` and
    press **Share**. The AI is now one of your mod's brains, **CautiousFighter**, and Fire Slash uses it by name:
    **Uses the mod's brain CautiousFighter**, **Used by Fire Slash.** Press **Save and close**.
21. Open another of your mod's abilities the same way. On the left, under **The mod's brains**, click **Uses
    CautiousFighter**: it says what the brain goes for and which abilities use it. Picking it gives this ability the
    same AI, and both are listed as its users.
22. **Edit (all users)** opens the brain itself, **The mod's brain CautiousFighter**: change it, then **Save and close**
    changes every ability using it at once. **Take it out of the mod** leaves each of them its copy as its own.
23. **Make my own copy** keeps the brain's AI on this ability alone, to change apart from the others.

## From the ability screen

24. The ability screen has the same editor. In its side column, **How enemies use it** says what the AI goes for, with
    **Change**. There it opens over the screen with **Done**, and says **Kept with the ability: save the ability to
    keep it.** For a hero's ability, an orc warrior thinks instead: **An orc warrior tries it: Proto Blade is a
    hero, played by the player.** When the ability uses one of the mod's brains, the card says so.

## Why did it do that, in a quick fight

25. Start a quick fight with Grub ([tutorial 40](40-quick-fight.md)) and let it play a few turns. In **What happened**,
    each line the AI played (Grub's, and your side's when the AI plays it) has **Why?** under it.
26. Press **Why?** under one of Grub's lines. **Why Grub the Zombie did that** opens: the board as he decided, **Picked:
    ...** and why, and every option he weighed with its score and how it was made, as in Watch it think, for that very
    turn. Press **Done**.

## If something goes wrong

- **"enemies will never use ...: it has no AI the game reads":** press **Give it an AI: ...** on its card in How it
  fights, or **Change** and pick a way to start from.
- **No Give it an AI button:** the ability is the game's own. Copy it into your mod to give it an AI
  ([tutorial 33](33-copy-a-game-ability.md)).
- **"it looks at nothing, so enemies never pick it":** add a part with **+ What else it looks at**.
- **"its weight is 0, so enemies never pick it on their own (fine for one a script uses)":** raise its **Weight**.
- **"Its basic attack is a melee one: keeping its distance, it would step away from those it has to stand next to":**
  **Keeps its distance** suits archers and casters. Pick another way of moving.
- **"The fight couldn't be played: ..":** Watch it think couldn't play its little fight; Mod Studio's log says why.
- **"The mod has a brain called ... already":** pick another name, or use that brain from **The mod's brains**.
- **"Its AI was changed apart from ... in its file":** the ability's AI was changed in its file (in Advanced, or by
  hand). **Use ... again** puts the brain's back; **Make my own copy** keeps it as it is.
- **Grub doesn't fall back:** he retreats only on a turn he hasn't walked yet, and only below the share of health
  you typed; Watch it think's **Let the AI play 3 rounds** shows when.

## Where next

- [A quick fight](40-quick-fight.md): fight Grub yourself, inside Mod Studio.
- [Test fights](23-test-fights.md): Grub in a real fight in the game.
