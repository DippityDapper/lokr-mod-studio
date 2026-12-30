# 21. Connecting to the game

## What you'll make

Mod Studio connected to a running moddable game, so the two talk to each other: Mod Studio always shows where the game
is, and can ask it to read your mods again, start a test fight with your character, and more. Nothing goes over the
network: the game listens only on your own computer.

In Mod Studio, **Tutorials** at the top, then **Try it in the game**, runs these steps as a guided tutorial.

## Before you start

- A moddable game ([tutorial 1](01-install.md)) and Mod Studio.
- Mod Studio and the game reading **the same mods folder** ([tutorial 2](02-first-mod.md), step 2): the moddable
  game's Mods folder is the simplest.

## Developer mode

The game listens for Mod Studio only in **developer mode**, the `-dev` option when it starts. Without it, it's the
ordinary game.

## Start the game from Mod Studio

1. Look under Mod Studio's top bar: the **Game** button there says **Not running**, with a grey square.

   ![The Game button: no game running (and, on this computer, no game found, so no Start the game button)](images/t21-not-running.png)

2. If Mod Studio found a moddable game built on this computer, the top bar has a green **Start the game** button.
   Press it: Mod Studio starts the game in developer mode, reading Mod Studio's mods folder, and the **Game** button
   says **Starting…**. If there's no such button, start the game yourself (below).
3. When the game is up, the **Game** button says **Title screen · on your own profile** with a green square, and the
   bar shows **Reload mods** in place of **Start the game**.

   ![Connected: the game at its title screen](images/t21-connected.png)

## Or start it yourself

When there's no **Start the game** button (Mod Studio found no moddable game for this system), start the game
yourself with `-dev`:

- the moddable copy with Mod Studio in it (tutorial 1): Steam's **Play**, when its launch option is in developer mode
  (the installer's "in developer mode", or `python builder/lokr-game.py steam-launch on --dev`); or
  `LoKR Moddable\play-moddable.cmd -dev` on Windows, `LoKR Moddable/play-moddable.sh -dev` on Linux;
- the moddable game built with Unity: `reconstructed-project/builds/linux/legends.x86_64 -dev` on Linux,
  `reconstructed-project\builds\windows\legends.exe -dev` on Windows.

To make it read Mod Studio's mods folder, add `-mods "<the folder>"` after `-dev`. Mod Studio connects by itself as
soon as the game is up: it keeps trying every two seconds.

## Where the game is

4. Play the game a little: the **Game** button follows it as it goes, without you asking, in a few words: **Title
   screen**, **Atlas: roster, Gerald**, **Map: Krum'Thak's Dominion, node n7**, **Test fight: Cave Wolves room 2,
   round 3, Gerald's turn**. After the place, it says which profile the game plays on (**· on your own profile**,
   or a test profile: [tutorial 24](24-test-profiles.md)).
5. Press the **Game** button. A panel drops down: **Where the game is**, in more lines, with **Edit this** beside what
   Mod Studio can open; **Play test…**; in a fight, the fight controls and its units; and **More…**. Press the button
   again to fold it. [Tutorial 41](41-game-button.md) goes through it all.
6. When something in the game waits for a click (a new unlock on the atlas, a comic or a book on the map, the victory
   sign after a fight), the button says so, and **Click through** beside it clicks it for you.
7. If the strip warns **the game reads another mods folder**, the game doesn't see what Mod Studio makes. Start it
   from Mod Studio, or give it `-mods` with Mod Studio's folder. If it says **This game is older than your mod needs:
   game 3.25, mod 3.26**, the game skips the mod open (its `mod.json` names the content API it needs as `gameApi`,
   raised only when you use a setting that needs a newer game, such as Sharp pixels): update or rebuild the game;
   Send to game and Show in game say it too.

## Reload mods

8. Press **Reload mods**. The game reads every mod again where it is, and the strip says how it went: **Reloaded the
   mods**, **Reloaded the mods, the fight starts again** in a fight, or **not loaded: ...** naming a mod the game
   couldn't load.

At the title screen everything is read again; on the map or the atlas the content is read again and the party's
heroes take their new definitions; in a fight, the fight starts again. Most of the time you won't need it: changes go
to the game as you make them ([tutorial 22](22-live-changes.md)).

In developer mode the game has keys of its own too: **F5** reloads the mods, **F8** lists the mods' problems.

## If something goes wrong

- **No Start the game button, or "Can't find the game to start":** Mod Studio found no moddable game built on this
  computer for this system. Start it yourself with `-dev` (above).
- **The Game button stays on "Not running" with the game open:** the game wasn't started with `-dev`. Quit it and
  start it again with `-dev`.
- **The Game button says something is waiting for a click, and Click through can't:** a message asking a question
  waits for its answer in the game; answer it there. A book asking you to choose shows **Choose a reply** instead.
- **"Can't reload: the game is busy ...":** it was changing screens. Try again in a moment.
- **A second Mod Studio took the game over:** the game talks to one Mod Studio at a time; the newest connection wins.

## Where next

- [Live changes and Send to game](22-live-changes.md).
- [The Game button: fight controls and Click through](41-game-button.md).
