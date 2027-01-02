# 40. A quick fight

## What you'll make

A short fight inside Mod Studio: Proto Blade and its abilities against the units on its workbench's stage (the orc
warrior it is tried against, and here a second one), turn by turn, with the game's own rules and its AI playing the
enemies, and its animations, effects and sounds as the game plays them. No game needs to be running. You skip to any
unit's turn, play any unit yourself (an enemy too), test it with the tools (refill its turn, reset cooldowns, set
health, put statuses on, change its level, add or take out units, play the turn again), change the fight (its level,
allies, enemies, a fight of the game), play a fight of the game or a mod on its own battlefield with its cutscenes, and
watch a change on the workbench apply to the fight at once, everyone keeping their damage.

In Mod Studio, **Tutorials** at the top, then **A quick fight**, runs these steps as a guided tutorial.

## Before you start

- Proto Blade, saved, with Fire Slash on its **Level 1** card (tutorials [3](03-first-character.md),
  [10](10-levels-and-abilities.md) and [13](13-first-ability.md)).

## Start a quick fight

1. Open Proto Blade on the workbench at **Level** **1**. A quick fight starts with the units on its stage: one orc
   warrior to start with. For this page, add a second with **+ Enemy** above the stage. Then press **Quick fight**.
2. **Quick fight: Proto Blade** opens. Across the top: the back arrow, **Proto Blade against 2 × Orc
   Warrior** (**against Orc Warrior** with only the one), **Change the fight**, the seed (**Seed** and a number),
   **Restart** and **New seed**. Under it, a line says what's going on. Over the board, the turn order: everyone's
   portrait in the order they play, with **Sound** and **Zoom** beside it. In the middle, the board: Proto Blade on the
   left, the orcs on the right, numbered **1** and **2**, each with its bar over its head as in the game: a pip for each
   point of health (green for your side, red for enemies) and its armor's pips over them. On the right, **Turn order**
   in words and **What happened**. (An enemy character, such as Grub, fights Gerald instead.)

## Your turn

3. The line says **Round 1: your turn with Proto Blade, 1 action left. Click an enemy to use Swing on it, or
   an empty hex to walk there.** Along the bottom of the board is its action bar, laid out as the game's: its portrait,
   its name, its **Actions** and **Walk** left as pips, then its abilities as their own icons in the game's order, Swing
   first, each with its key (**1**, **2**, ... as in the game) and its cost (a yellow pip for one action, blue for two),
   its name for it and its cost under it; then **Walk** (with the hexes of walk it has left) and **End turn**. **Swing**
   is picked, and its reach is lit on the board. Point at an ability to read the game's own tooltip for it: its
   description with its numbers filled in, its cooldown, then what it's used on and how far it reaches, such as **Swing:
   used on an enemy, next to Proto Blade; 1 action. On one farther away, the first click walks Proto Blade
   up to it and the second uses Swing, as in the game.**

   ![Proto Blade's first turn](images/t40-your-turn.png)

   (In the pictures its abilities are Swing and Shield of Retribution, the game's ability picked for its level 1 in
   tutorial 10; yours show whatever its level 1 card holds.)

   (In these pictures the game's characters and tiles are shown as stand-ins; in Mod Studio you see the game's own.)
4. Point at an orc. The board shows where Swing would land. When it can be used there, a chip over the orc's bar says
   what it would take, worked out with the game's own rules: its damage (**−3**, or **−2 to −3** when the rolls change
   it), the part its armor takes, **defeated** when it would fall, and its chance to miss; the line says it in words,
   such as **Swing: Orc Warrior 1 takes 3 damage.** When the orc is farther away, the walk up to it is drawn too. When
   Swing can't be used there, the line says why: **Too far: your unit can't walk next to it and use Swing this turn.**

   ![Swing aimed at an orc](images/t40-aim.png)

5. Press **Walk**: **Round 1: your turn with Proto Blade. Click a lit hex to walk there.** Point at a lit hex
   halfway to the orcs: its walk is drawn on the board as the game draws it, hex by hex to where it stops, with how many
   hexes it costs, and the line says **A click walks Proto Blade 2 hexes; 0 left after it.** Click it. It walks
   there. A walk costs no action, only hexes of walk, so its turn goes on: it could still use an ability. Press **End
   turn** for the orcs to play.

   ![Its walk drawn](images/t40-walk.png)

   (With **Swing** picked, a click on an orc farther away walks it up next to it first, as in the game: pointing at it
   says **A click walks Proto Blade up to Orc Warrior 1; a second click then uses Swing on it.** After the walk
   the line says **Click Orc Warrior 1 again to use Swing on it.**, and that second click strikes.)
6. The orcs play with the game's AI: **Round 1: Orc Warrior 1 is playing.** **What happened** says each moment in
   words: **Orc Warrior 1 uses Melee Attack on Proto Blade**, then what it lost. **Why?** under a line the AI
   played opens its reasoning for that turn: the board as it decided, what it picked and why, and every option it
   weighed with its score ([tutorial 35](35-how-enemies-fight.md)).
7. On its next turn, press **2** (or click Fire Slash's icon) and click the orc next to it. It strikes; **What
   happened** says the damage and the burn. Fire Slash's icon now shows the turns it rests, greyed, with **ready in 3
   turns** under it; pressing **2** then says why it can't be used.
8. **End turn** (or **E**, as in the game, or **Space** or **Enter**) ends its turn whenever you like. As in the game,
   the first press asks: the button says **End it?** and the line **Press End turn again to end Proto Blade's
   turn**; press it again to end the turn. (Untick **End turn asks twice** under the board for one press.) **Esc** or a
   right click cancels an aim (and the question): whatever was picked goes back to Swing.

## The turn order

9. The portraits over the board run in the order the units play, starting with the unit whose turn it is, drawn
   larger and outlined. A **Round 2** card shows where the round ends: the units after it play in the next round.
   Point at a portrait: **Orc Warrior 1: an enemy, the AI plays it**, its health and armor, its statuses with the turns
   they have left, and the abilities it is waiting on, such as **Cooling down: Fire Slash (ready in 2 turns)**.
10. Click an orc's portrait. Its menu offers:
   - **Its turn now**: the fight jumps straight to that orc's turn. Every turn before it is skipped, each unit passing
     at once (its statuses and burns still tick, and a round's end on the way still counts); **What happened** says
     **its turn is skipped**.
   - **Play up to it**: the turns before it play quickly, the AI playing each unit, Proto Blade too.
   - **The AI plays it**: untick it and you play that orc yourself: on its turn its own abilities show on the action
     bar, as Proto Blade's do. Tick it again to give it back to the AI. Any unit works, yours or an enemy, so you can
     try an enemy character as a player would. **Restart** keeps who plays whom; **Change the fight** starts afresh.

   ![An orc's portrait menu](images/t40-turn-order.png)

## Pause, speed, sound and the AI

11. Under the action bar: **Pause** stops after what is playing (the button then says **Play**); **One turn** plays only
    the
   next turn while paused; **Speed** plays at **1×**, **2×** or **4×**. Beside the turn order: **Sound** (**On** or
   **Muted**, and its volume: the fight's own sounds, apart from the interface's sounds in **Settings**) and **Zoom**
   (or the mouse wheel over the board): zoomed in, the camera follows whoever's turn it is.
12. Tick **The AI plays my side**: the game's AI plays Proto Blade too, and you watch the whole fight. Untick it to take
    the hero back.
13. **Turn order**, on the right, says the turn order in words: everyone in the order they act, with health, armor and
    statuses: **» Proto Blade (yours): ...**, the **»** marking whose turn it is.

## Testing tools

14. Press **Tools** on the top bar. A **Tools** card takes the place of **Turn order** on the right, on Proto Blade (the
    unit whose turn it is); the chips under **Unit** pick another. **Refill actions and walk** gives it the actions and
    walk it has a turn; **Reset cooldowns** makes Fire Slash usable again at once. Each tool is said in **What
    happened** and in the line, such as **Tools: Proto Blade's cooldowns reset**.

    ![The Tools card, on Proto Blade](images/t40-tools.png)

15. Pick **Orc Warrior 1** and type **3** under **Health**, then **Enter**: **Tools: Orc Warrior 1's health set to 3**,
    and its bar shows it. **0** defeats it. A number it can't have is refused under the box, with why.
16. **Status**: click **Pick a status…**, search, and pick one of the game's or your mods' statuses; type its **Turns**
    (or **-1** for good) and press **Put on**. Its chip under **On it** takes it off again.
17. Pick Proto Blade and press **Lvl 2**: it becomes its level 2 in place, keeping the damage it took, as the game does
    when a hero changes while it fights. **Take out of the fight** takes the picked unit off the board.
18. **Add a unit**: **Pick a unit…** (yours or the game's), **Your side** or **Enemy**, then **Add on a free hex**, or
    **Pick a hex** and click an empty hex on the board (**Esc** cancels). It joins the turn order.
19. **Restart the turn** puts the fight back at the start of the turn playing now, as it was: try the same turn another
    way. **Reset every unit's cooldowns** is beside it. A portrait's menu has **Tools for it** too; **Close** brings
    **Turn order** back.

## The end

20. When one side is down, a banner covers the board: **You won**, **You lost**, or **A draw** (both sides still
    standing after 30 rounds), with how many rounds it took, and **Restart**, **New seed** and **Change the fight**.
21. **How it went**, on the right, adds it up: the rounds, and for each unit the damage dealt and taken, healing, the
    enemies it defeated, and whether it's still standing.

    ![The end of a quick fight](images/t40-the-end.png)

22. **Restart** plays the very same fight again: the same seed gives the same rolls. The line says **Started again
    with the same seed (...)**. **New seed** plays another one.

## Change the fight

23. Press **Change the fight**. Under **Your side**: Proto Blade, its **Level** (**1**, **2**, **3**), and for each
    level up to it, **Ability chosen at level 2:** with that level's choices: click the one it plays.
24. **Allies, played by the AI:** **+ Ally** adds one of the game's heroes or one of your characters (up to four).
25. **Enemies**: each one a chip, such as **Orc Warrior ×**: click it to take it out. **+ Enemy** adds any unit of
    the game or a mod. **From an encounter…** takes the enemies of a fight's first room instead, such as **Cave
    Wolves**: **The first room of Cave Wolves.**
    An ally or enemy with more than one level, such as a hero, has **level** and a box beside its chip: type the level
    it fights at (**1** to its levels). A level it hasn't is refused under the chips, with why, and the level stays.
26. **Seed**: type a number to play a fight you've seen before. Press **Fight**: it starts again as you set it.

    ![Change the fight](images/t40-change.png)

## On a fight's battlefield

27. In **Change the fight**, under **Where**, press **On a fight's battlefield…** and pick a fight, such as **Shrine**
    (a fight of the game; your mods' fights are in the list too). The line says **In Shrine, on its own battlefield: its
    enemies, rules and cutscenes as the game plays them.**, and under it how many of your side its battlefield seats:
    Proto Blade leads the party, and **+ Ally** fills the other seats. The enemies come with the fight. Press **Fight**.
28. The board is the fight's own battlefield now, built live by the game's code: its ground, props and scenery, its
    hexes (tiles only where units can stand), the party on its party places and the enemies where the fight puts them.
    Its opening plays on the stage as the game plays it: the camera moves where the game's does, a line a unit says shows
    in a balloon over it, and the Fight! sign shows. **What happened** says each under **The fight's opening cutscene**,
    and the line says them as they come. Shrine's legend says **Stop this wicked ritual!**; Proto Blade isn't one of the
    game's legends, so that line is skipped and said: **Skipped, as no one has the role it names: ShowComment (Legend)**
    (with Gerald leading, the balloon shows over him).

    ![A fight on its own battlefield](images/t40-battlefield.png)
29. Then it is fought as in the game: the fight's rules say who wins, its events play their steps (**Its script played:
    ...**), and a step naming a role no one has in this fight, such as a second party member when you fight alone, is
    skipped and said (**Skipped, as no one has the role it names: ...**). Your turn, the turn order, the tools,
    **Restart** and **New seed** work as on the quick fight's board. **Back to the board** in **Change the fight**
    brings the quick fight's board and its enemies back.
30. The same fight box plays fights from other screens too: **Play it in Mod Studio** in **Play test** (the fight, party,
    levels and seed set there; no game needed), **Try it in Mod Studio** on a fight's screen
    ([tutorial 70](70-fights.md); its changes played unsaved), and **Walk around it** on a place's screen
    ([tutorial 69](69-a-place-to-fight.md): Gerald alone on the place, nothing ending the fight).

## Change Proto Blade while it's on

31. Press the back arrow. On the workbench, press **+** beside **Damage**, then **Quick fight** again. The fight goes on
    where it was, with your change in it: everyone keeps their damage and place, and Proto Blade deals the new damage,
    as the game refreshes a fight in place. **What happened** says **Your change applied in place**, with who took it.
    The same happens after a change on the ability screen, a save, or your art file saved again (it is drawn again),
    even before you save in Mod Studio, and while the quick fight shows. A change the fight can't take in place starts
    it again with the same seed and says why: such as **the units changed**, when the level it fights at is taken away.
32. On the ability screen, **Quick fight** is beside the board, under **Play it**: Proto Blade fights with the ability
    open, as it is now. Nothing is asked and nothing is saved: with unsaved changes, **What happened** starts with
    **Fire Slash plays as you changed it, not saved yet**, and the back arrow brings you to the ability, still changed,
    to save.

## If something goes wrong

- **"That is out of Fire Slash's reach":** click a nearer unit, or walk closer first.
- **"It isn't your turn yet":** wait for the enemies' turns, or press **Play** if it's paused.
- **"It is Proto Blade's turn already.":** **Its turn now** and **Play up to it** are for another unit's
  portrait; the unit whose turn it is plays now.
- **"This fight can't be played. What happened says why":** such as **a side has nobody on it**: add an enemy in
  **Change the fight**.
- **"... has no enemies in its first room that the program can read.":** pick another encounter, or add enemies one
  by one.
- **"The stage couldn't be drawn; the fight still plays in What happened":** Mod Studio's log says why.
- **"Orc Warrior 1 is defeated or has left the fight.":** the tools work on units standing: pick another chip.
- **Restart the turn** is greyed: no turn has started yet. Let the fight reach its first turn.
- **"the game can't set this fight up: ..."**: such as a party bigger than its battlefield seats: take an ally off.
- The quick fight's board is a small one with no walls or water. **From an encounter…** gives a fight's enemies on it;
  to play the fight on its own battlefield, pick it under **Where** instead.
- A fight of several rooms is played through all of them, but the stage shows its first room; later rooms are said in
  **What happened**. A comic of the game's is said but not shown (your mods' comics play over the window).

## Where next

- [How enemies fight](35-how-enemies-fight.md): why the orcs do what they do.
- [Test fights and play tests](23-test-fights.md): the same character in the real game.
