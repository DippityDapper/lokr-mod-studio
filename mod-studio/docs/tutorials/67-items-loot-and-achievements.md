# 67. Items, loot and achievements

## What you'll make

**Items** are what the party carries on the map: potions, tools, keys. A **loot table** is what a quest's reward draws,
or what a quest's store sells. An **achievement** is earned by a click on the map's scenery, a quest's step or your C#,
and listed after the game's on its Achievements screen. You'll make lantern oil with an animated icon that heals as the
game's potion does, a camp's store, and an achievement of your own.

The checks are the game's own rules, a loot table is drawn by the game's own draw, and an achievement is read as the
game reads it.

## Before you start

- A mod of your own, and its quests ([tutorial 63](63-quests-of-your-own.md)): a quest's rewards, its store step and
  its replies name these.
- Art: the tutorials' `docs/tutorials/art/items/` (drawn for Mod Studio), or your own, still or animated. In Mod
  Studio, **Tutorials**, **Items, loot and achievements** walks you through these steps in the program.

## An item

1. On your mod's page, click **Adventures**, then **New item…** on the Items card. Type `Lantern oil` (its id,
   `lanternOil`, is made from it), keep **Nothing: a key item** and **Make it**. It has no icon yet: empty means empty,
   and **What the game finds** says the game needs one. (**An Example**, on New item…, New loot table… and New
   achievement…, makes and saves this tutorial's lantern oil, a store selling it and the miller at once.)
2. Under **Its icon**, click **My own picture…** and pick the folder `oil`: an animated icon plays wherever the game
   shows the item (the inventory, a store, rewards). **The game's icon of…** gives it the icon of one of the game's items
   instead.
3. Under **What using it does**: **Nothing: a key item** (a dialog's reply asks for it, as the game's rope and torch),
   **Works like one of the game's…** (one of its 14 behaviours, with your numbers), or **C# of your own** (your
   `[ContentHooks]` methods). Pick **Works like one of the game's…**, then **Healing Potion**, and set its `health` to 2.
4. **Its price** is what a store asks (30 gold). **When it's used**: as it's picked up, and on a hero.
5. Type its description in **This item** (Writing in another language switches what you write). Click **Save**:
   `items/lanternOil.json`, its icon as `art/items/item_lanternOil/` frames, and `ITEM_lanternOil_NAME` and
   `ITEM_lanternOil_DESCRIPTION` in your strings.

   ![Lantern oil, its animated icon and what using it does](images/t67-item.png)

## A store

6. Back on the Adventures page, on the Loot tables and stores card, click **New store…**, type `campStore` and **Make
   it**: a store's shelves, a **one of** drawn four times, with nothing in it yet (the game says it has nothing to draw).
7. In the one of's box, click **+ An item** and **Pick an item…**: your Lantern oil. Add the game's Healing Potion and
   Torch the same way. **Slots** say how often each is picked (3 against 1: three times as often). **+ Any of** holds
   entries each drawn by its **chance**; **+ Another table** draws another table (the game's `lowLoot`, say).
8. Click **Try a draw ×20**: the game's own draw, twenty times in a row from a seed of its own (a run's randomness is
   never touched), what the draws gave in all, and the first draw as a store's shelves, each item at its base cost.
   **Another seed** draws again.

   ![The store's shelves tried twenty times by the game's draw](images/t67-loot.png)

9. Click **Save**: `loottables/campStore.json`. A quest's store step sells it:
   `{"helper": "ShowStoreOfTable", "args": ["campStore", 10]}` (the quest screen's store step picks it); a loot reward
   draws from it.

## Change the game's items and tables

On the Adventures page, **Change a game item…** and **Change a game table…** open one of the game's items, loot
tables or stores' shelves. Change what you like and **Save**: your mod writes only what differs, so the rest stays as
the game has it. **Put the game's back** undoes your changes.

## An achievement

10. Back on the Adventures page, click **New achievement…**, type `The miller` and **Make it**.
11. Click **My own picture…** and pick the folder `star`. Set **Earned** to 5 (a click's counter or a quest step adds
    one each time), and **Hidden until earned** if players shouldn't see it first.
12. **What earns it** lists what of your mod's gives it: a scenery click on a map or a spawnable piece (When clicked…,
    Adds to an achievement), a quest's step `{"helper": "AchievementIncrement", "args": ["theMiller", 1]}`, or your
    C#. Click **Save**: `achievements/theMiller.json` and its icon in `art/achievements/`.

    ![The miller, its icon, goal and what earns it](images/t67-achievement.png)

Your mod's achievements are in the game only: Steam never hears of them. Items with animated icons and achievements
need the game's content API 3.31: saving raises your mod's `gameApi` when it names an older one. The formats are the
game's `docs/modding/data-json.md`.
