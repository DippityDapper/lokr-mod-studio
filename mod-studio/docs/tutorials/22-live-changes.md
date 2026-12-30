# 22. Live changes and Send to game

## What you'll make

Proto Blade changing in the running game as you change it in Mod Studio: a stat raised on the workbench shows on it in a
fight, a new hero appears on the roster at once. You also use **Send to game**, which saves it and puts it into the
fight.

## Before you start

- Mod Studio connected to the game, both reading the same mods folder ([tutorial 21](21-link-to-the-game.md)).
- Proto Blade, saved ([tutorial 3](03-first-character.md)).

## Live in the game

1. Open Proto Blade on the workbench. While a game is connected, the line under the top row ends in a small note with a
   ticked box: **Live in the game**.
2. Press **+** beside its **Health**. Within a moment the change goes to the game, and the note says what the game did
   with it, for example:
   - **Proto Blade refreshed in the fight**: it's in the fight going on, and has its new stats now (the
     damage it already took stays taken);
   - **Proto Blade added to the roster** or **updated on the roster**: on the atlas, the hero roster shows it
     at once;
   - **Proto Blade sent. The game isn't showing it right now**: the game has it, and will use it when it next
     appears.

   ![The live note on the workbench: the change sent](images/t22-live.png)

3. Change its art, its abilities or its name: each goes the same way. Changes made on the ability screen go live
   too (its note is under the list of abilities).

Your changes aren't saved yet: the game holds them in memory only, on top of your mod's files. Press **Save** to keep
them; the game then reads the saved files again, and the note says **Saved; the game has read it again**.

Some changes can't show at once, and the note says when they will: **... shows next time: it is read when a fight
starts** (a change to a fight that's already going), or **... : it is read when a run starts**.

## Pausing

4. Untick **Live in the game** to stop sending changes, for every screen: the note says **Paused: the game gets your
   changes when you save**. Tick it again to send what's waiting.

## Send to game

5. Press **Send to game**, at the top right of the workbench. It saves Proto Blade, and the game reads its files again.
   The line says **The game has it now: start a test fight with it from the mod page, or send it during one to swap it
   in**.

   ![After Send to game](images/t22-send.png)

6. During a test fight ([tutorial 23](23-test-fights.md)), **Send to game** also makes sure Proto Blade is in the fight,
   at the level shown:
   - Already in it, it is refreshed where it stands, and nobody is taken out: **The game has it now: already in the
     fight, so refreshed there**.
   - Another of its levels in it gives its place to the level shown: **The game has it now: level 2 is in the fight, in
     place of level 1**.
   - Not in it, it takes the place of the party's first hero: **The game has it now: Proto Blade took Gerald's place in
     the fight**.
7. **Show in game**, under **Send to game**, asks the game to show it where it is: on the roster, in the party's
   details, or in the fight ([tutorial 42](42-show-and-try-in-game.md)).

## The game's problems with your mod

8. If the game finds a problem in your mod when it reads it, the note says so: **The game found a problem: ...**
   (only your mod's problems, not other mods').

## If something goes wrong

- **There's no Live in the game note:** no game is connected ([tutorial 21](21-link-to-the-game.md)).
- **"Not live: the game reads mods from another folder":** the game reads another mods folder than Mod Studio. Start it
  from Mod Studio, or give it `-mods` with Mod Studio's folder.
- **"Send to game needs the game running in developer mode":** start the game with Steam's Play (installed with the
  installer) or Mod Studio's **Start the game**, or with `-dev` when you built it by hand.
- **"The game couldn't take the change: ...":** it says why. Fix that, then change something again or save.

## Where next

- [Test fights and play tests](23-test-fights.md).
