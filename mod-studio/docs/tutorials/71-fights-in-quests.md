# 71. Fights in quests

## What you'll make

The Lantern Well ([tutorial 63](63-quests-of-your-own.md)) fighting your own **Bog Ambush**
([tutorial 70](70-fights.md)) and then a second room of your own: the party walks in, fights on, and the quest's
rewards come once the last room is won. You'll play the quest headless through both rooms by the game's own run code.

A quest's fight is the fights its `encounters` lists (the game's `docs/modding/quest-json.md`, Fights over several
rooms). With one, it is one battlefield; with several, they are rooms fought one after the other, each laid beside the
one before.

## Before you start

- The Lantern Well from [tutorial 63](63-quests-of-your-own.md), with a reply that starts its fight.
- Bog Ambush from [tutorial 70](70-fights.md).
- In Mod Studio, **Tutorials**, **Fights in quests** walks you through these steps in the program.

## The quest's fight

1. On your mod's Adventures page, open The Lantern Well. On **On the map**, **Its fights** lists the quest's fights,
   each with where it comes from and what its first room meets.
2. Take out the game fight the quest had, then click **Pick a fight…**. Your mod's fights come first, then the game's
   and other mods', each said with its adventure and its enemies. Pick **Bog Ambush**.

   ![Its fights: Bog Ambush and a second room, each with where it comes from](images/t71-fights.png)

## A second room

3. Click **+ New fight…**, leave **Empty**, name it `Bog Depths` and click **Make it**. It is made (not saved yet) and
   added after Bog Ambush: the two are now **Room 1** and **Room 2**. **Up** moves a room earlier; **Open** opens one
   of your mod's on the encounter screen.
4. Open Bog Depths. On **Where**, click **Walk the party in**: its opening first walks the party to its places, as a
   later room's should. Without it, the room's units come to the party.
5. On **Who's here**, add a unit or two, then **Save** and go **Back**.

   Once a room is won, its end plays and the next room starts beside it: its units, its own steps and its opening. The
   party keeps its health. A room before the last ends with the move-on button, as the game's default end does; an end
   that shows the fight's results ends the whole fight there. On a fight's own screen, **Then the party goes on to…**
   does the same from the fight's side: the rooms that always follow it, wherever it is fought.

## Play it and save

6. On the quest screen, click **Play it headless**: the game's own run code plays a new run with the quest on its
   first node, the reply taken, the fight fought through both rooms by the game's AI, for three seeds.
7. Click **Save**. The quest's fights go into `quests/LanternWell.json` in order:

```json
"encounters": ["combat_bogAmbush", "combat_bogDepths"]
```

8. **Try in game** plays the quest in the running game: the party reaches its node, takes the reply, and fights both
   rooms as a player would.

## What's next

- [40. A quick fight](40-quick-fight.md): a fight inside Mod Studio with your characters.
- [25. Get your mod ready to share](25-sharing.md).
