# 47. Change the game's own heroes, enemies and abilities

## What you'll make

A **balance change** in Bog Raiders: the game's own **Arcane Wizard** gets more health, and the game's **Ice Lance** a
shorter cooldown. Nothing is copied: everyone who plays with Bog Raiders gets your Arcane Wizard and your Ice Lance in
place of the game's, under the game's own ids. Your mod holds only what you changed, as a
**patch** the game merges into its own file.

In Mod Studio, **Tutorials** at the top, then **Change the game's own**, runs these steps as a guided tutorial.

## Before you start

- The Bog Raiders mod ([tutorial 2](02-first-mod.md)).
- The gallery of the game's units ([tutorial 32](32-start-from-a-game-hero.md)) and the ability library
  ([tutorial 33](33-copy-a-game-ability.md)): changing the game's own starts from the same places.

## Copy, or change the game's own?

- **Make it mine** (and **Make a copy** for an ability) makes a new character or ability of your own, with a new id:
  the game's own stays as it is.
- **Change the game's own** changes the game's unit or ability itself, under its own id. Use it for balance changes
  and reworks of the game's heroes.

## Change a game hero

1. On Bog Raiders' page, press **New character**, then **Pick one** under **Start from a game hero or enemy**.
2. Click the **Arcane Wizard**'s card (type `arcane` in **Name or what it does** to find it).
3. Under **Make it mine**, a card says **Or change the game's own Arcane Wizard itself: players of your mod get your
   changes. Only what you change is saved.** Press **Change the game's own**.

   ![Change the game's own under Make it mine](images/t47-offer.png)

4. The workbench opens with the Arcane Wizard as the game has it, its name the game's own. The button beside **Guide
   me** says **The game's Arcane Wizard: unchanged**.
5. Press **+** beside **Health** twice. The button now says **The game's Arcane Wizard: 1 change** (the health, from 3
   to 5); each other change you make counts too.
6. Press it: **What's different from Arcane Wizard** lists each change with **Undo**. At its foot, **How saving writes
   it** offers **Only what I change** (picked) and **Replace it whole**:
   - **Only what I change**: your mod holds a patch of the game's file with only the values you changed. Everything else
     stays the game's.
   - **Replace it whole**: your mod states the whole Arcane Wizard under the same id, replacing the game's. Pick it when
     you change most of it, or want the game's other values left out of what it reads.

   ![What's different, and how saving writes it](images/t47-differences.png)

7. Press **Save**. Your mod now holds `units/MinionArcaneMage.patch.json` with only the values you changed. Its name,
   story and recruit lines are the game's unless you type your own: then your words are laid over the game's.

## Change a game ability

8. On the ability screen (**Abilities** on the mod's page), press **Copy a game ability** and pick **Ice Lance**.
9. Under **Make a copy**, press **Change the game's own**. The ability screen opens with Ice Lance as the game has it;
   **The game's, changed** under its name in the list.
10. Make its cooldown shorter and press **Save**: `abilities/arcane_ice_lance.patch.json` holds only its cooldown. The
    bar over the sentence says what changed from the game's Ice Lance, with a reset for each change and **Reset all**,
    and **How saving writes it** offers the same two choices as for a hero.

## On the mod's page

11. Back on Bog Raiders' page, **The game's own content this mod changes** lists the Arcane Wizard and Ice Lance, each
    with how many of the game's values it changes (or **replaced whole**) and its file.

    ![The game's own content this mod changes](images/t47-mod-page.png)

12. **Open** opens it on the workbench or the ability screen. **Undo all changes** asks first, then takes the mod's
    changes to it away (its part of the patch, the patch once empty, its words and portraits laid over the game's): the
    game's own plays again.

## A variant of a game ability

Beside **Change the game's own**, **Make a variant** makes an ability of your own that **inherits** the game's: it
sets only what you give it, and everything else comes from the game's ability (now, and if the game's changes). It
opens in the advanced view, where each setting it inherits shows the game's value with **Make it its own**, and under
**Values**, **From arcane_ice_lance** lists the values it inherits with **Change it here** on each.

## Older mods

An older mod that replaced one of the game's heroes (the community's Cleric replaces the game's) is imported as a
patch of the game's hero, replaced whole ([tutorial 44](44-import-older-mods.md)). It now opens on the workbench under
the game's id, and the mod's page lists it among the game's content the mod changes.

## If something goes wrong

- **The game's hero doesn't change in the game:** the mod must be on in the game's Mods menu, and loaded after any
  other mod changing the same unit. Two mods patching one unit both apply, the later one last.
- **A name you typed shows the game's again after saving:** a text the same as the game's isn't written (it stays the
  game's own).

## Where next

- [Recolour a game body](48-recolour-a-game-body.md): the game's look of a unit in other colours, or with a glow.
- [The unit file](45-unit-file.md): every field of the game's unit, with what you change written as the patch.
