# Balance config and data files in JSON

The data-shaped Lua is converted to JSON plus C# hooks. That covers the balance config, loot
tables, items, map modifiers and the custom data table. It follows the same rule as quests: JSON
for data, a named C# hook for behaviour. For the config, constants are JSON, and each formula is a
C# hook.

All of it is read into content fields (`Dictionary<string, object>`, read through
`Model/Content/ContentValues` with the conversions the Lua tables had) and goes through the game's
own parsers: `ConfigContainer.GetConfig<T>`, `LootTableParser`, `ItemParser`,
`MapModifierParser`. Mods add or patch these files like any other content. The Lua files are
gone since K7 (2026-10-18).

In the mod kit (AB20), each item, loot table, map modifier and balance config group (the buff
stores' prices among them) is a prefab whose saving writes its entry: a new one to
`items/<id>.json` (`loottables/`, `mapmodifiers/`), a change of a game entry to the mod's patch of
the game's file (`items/basicItems.patch.json`, `balance/balanceconfig/BalanceConfig.patch.json`:
only what changes). Every game entry is a template there, and a mod's files import as prefabs
(`../../../archive/mod-kit/docs/using.md`, "Data"). A loot table can be a store's offer: a quest's step
`{"helper": "ShowStoreOfTable", "args": [table, reRollPrice]}` opens it (`quest-json.md`).

## Balance config

`Resources/balance/balanceconfig/BalanceConfig.json`, built by `ConfigJsonLoader`.

- Nested objects group the entries (`rewards.loot.low`); `GameConfig` holds them.
- Every entry is a function (`ContentFunction`), as the Lua config's were:
  - a literal or list returns itself (a fresh list each call);
  - `{"hook": "BalanceConfig.RewardsLootLow"}` calls that method with the function's arguments.
- The hooks live in `Assets/Scripts/Ironhide.Legends.Content/Balance/BalanceConfig.cs`. There are
  36: the loot, XP and darkness formulas, dice rolls, item chances, star limits and
  `roster.xpGained(hero)`.

```json
"food": { "low": 1, "lowR": {"hook": "BalanceConfig.RewardsFoodLowR"}, "mid": 3 }
```

```csharp
public static object RewardsLootLow()
{
	return 20 + (4 * Map.Guild().context.GetFloat("lootBonus")) + (5 * Map.IsDifficultyEasyF());
}
```

## Loot tables, items, map modifiers, custom data

These live under `Resources/balance/content/<kind>/<name>.json`, where kind is `loottables`,
`items`, `mapmodifiers` or `custom`. `DataJson` builds them.

- **Loot tables:** an array of `{"id", "items": [...]}`, the Lua entries as they were. `quantity`
  is a number; the loader makes it the function the parser reads.
  - An entry is `{"type": "item", "id"}` (an item, or a unit in a recruit table),
    `{"type": "itemList", "id"}` (another table), or `allOf`, `oneOf` and `anyOf` holding entries
    in `"items"`. A `oneOf` draws one of them by its `slots` (default 1); an `anyOf` draws each
    with its `chance` (0 to 1, default 1); a mod's C# can add types (`[LootEntryType]`).
- **Items:** `{id: {fields}}`: `icon`, `baseCost`, `autoConsume` (used when picked up),
  `targetUnit` (used on a hero), `parameters` (numbers the hooks read) and the hooks
  `mapCanUseOnTarget` and `mapUseHandler`, `(ItemInstance instance, Hero target)` returning bool
  and void (`Ironhide.Legends.Content/Data/BasicItems.cs`; a mod's own items use the game's 14,
  with their own `parameters`, or the mod's C#). An item with neither hook is a key item: it only
  answers dialogs that ask for it.
  - `icon` names a picture: one of the game's, or the mod's own, still or animated (a folder of
    frames, `mod-assets.md`, "Animated pictures"). An animated icon plays wherever the game draws
    an item's icon: the inventory, the store, rewards, a reply needing the item and the defeat
    screen's log (content API 3.31). A dialog line's picture (`quest-json.md`) plays the same way.
  - Text: `ITEM_<id>_NAME` and `ITEM_<id>_DESCRIPTION` in the mod's `strings/`.
- **Map modifiers:** `{id: {category, level, icon, visible, events}}`. Event handlers are hooks
  `(AbilityContext, MapHeroModifierInstance)`.
- **Custom:** `{name: value}`, merged into `DataJson.Custom` (`eventPriorities`, which event
  priorities read as `{"custom": path}`).
- **Values:**
  - `{"lazy": v}` is a function returning v;
  - `{"config": "a.b"}` is the config value, read at load as the Lua did;
  - `{"hook": name}` is a C# method.

## Checks

The game checks items and loot tables by one set of rules (`ItemRules`, content API 3.31), the
same at load, in `tools/check-content.sh --items` and in Mod Studio:

- an item that isn't an object, a setting the game doesn't read (a warning), a value of the wrong
  kind (`baseCost` a whole number, the switches true or false, `parameters` numbers or
  `{"config": path}`, a hook `{"hook": "Class.Method"}`), no icon or an icon that isn't there (or an animated one whose frames
  are broken), a hook that isn't there, an item used when picked up with no `mapUseHandler`;
- a loot table that isn't `{"id", "items"}`, an entry naming neither an item nor a unit, an
  `itemList` naming a table that isn't there, a table including itself (a draw would never end),
  an entry type the game and the mods don't know, a `oneOf` with nothing to draw, a `quantity`,
  `slots` or `chance` of the wrong kind;
- two items or two loot tables of one id.

**At load** a broken item or table is left out, not the game: a file that isn't JSON, an item the
parser can't read (a hook that isn't there, a value of the wrong kind), a table with an unknown
entry type, and a second table of an id (the first loaded is kept) are each logged and put in the
content report's errors as `<mod>: Loot table <id> in <file> not loaded: ...`. Until 3.31 a second
table of an id, or an item's hook that wasn't there, stopped the game from starting. The rest of
what the rules find in a mod's files are warnings, `<mod>: items/<file>: <problem>`.

**A draw without a run:** `LootDraw.Draw(table, seed)` draws a table's JSON with the game's own
parser and a randomness of that seed (`LootDraw.Draws(table, seed, 20)` twenty in a row), as
Mod Studio's Try a draw does; the run's randomness is untouched.

## Achievements

A mod's own achievements (content API 3.31) are files of its own, one each:
`achievements/<id>.json`.

```json
{ "id": "myMod_miller", "icon": "miller_star", "goal": 5, "hidden": false }
```

- `id`: the achievement's id (default: the file's name). It can't be one of the game's.
- `icon`: a picture, the mod's or the game's, still or animated; without it the picture named
  `achievement_icon_<id>`.
- `goal`: how many times it is earned before it completes (default 1).
- `hidden`: `true` leaves it off the Achievements screen until it is earned.
- Its name and description are the mod's text, `ACHIEVEMENT_<id>_NAME` and `ACHIEVEMENT_<id>_DESC`
  in `strings/`.

They come after the game's on the game's Achievements screen, their progress kept on the profile.
They are in the game only: Steam never hears of them. What earns one:

- a click on the map's scenery (`map-json.md`: a click's or its `then`'s `"achievement"`, each
  click or once its counter reaches its `times`);
- a quest step, `{"helper": "AchievementIncrement", "args": ["myMod_miller", 1]}` (`quest-json.md`);
- C#: `MetagameManager.instance.Player.AchievementManager.IncrementProgress(id, 0, 1)`.

A file that isn't JSON, an id the game has or another file has, a `goal` that isn't a whole
number of 1 or more, or a `hidden` that isn't true or false leaves it out, with an error in the
content report (`<mod>: achievements/<file> not loaded, ...`); a setting the game doesn't read and
an icon that isn't there are warnings. `tools/check-content.sh --mods` checks them too.
The game's own achievements are changed as before, by `balance/achievements/AchievementsConfig.patch.json`.

## Proof

Both tests below ran against the Lua until it was removed, and passed at their last run; they
are kept in `backups/k7-retired-equivalence-tests`.

- **`ConfigJsonEquivalenceTests`:** every config key evaluates the same from the same random
  state, both as is and on easy difficulty with loot, XP and darkness bonuses (so every term of
  every formula counts). A changed constant fails with its path.
- **`DataJsonEquivalenceTests`:** for each data file, the game's parsers get the same from the
  JSON as from the Lua.
  - Loot tables are compared over 20 seeded draws per table.
  - Items are compared field by field, then `mapCanUseOnTarget` for every hero, then
    `mapUseHandler` for every hero from a save snapshot. That last part compares the whole save
    afterwards, with fresh GUIDs blanked.
  - Map modifiers and custom data are compared as values.

## Not converted

- **`questscustomfunctions/obelisks.txt`:** `custom.obelisks.checkDarkness` was dead code (nothing
  called it), so it went with the Lua.

## Shipped quirk kept

- **Loot `chanceSlots` is ignored.** The loot tables give oneOf choices `chanceSlots` weights (127
  entries), but `LootTableParser` reads `slots`. So every choice has weight 1. The shipped
  `Ironhide.Legends.dll` has no `chanceSlots` string, so this is the real game's behaviour, not a
  decompilation artefact. The JSON keeps `chanceSlots` as written.

## Shipped bug fixed

- **Loot `anyOf` chances (AB10, 2026-11-16).** Each item of an `anyOf` drops when a roll in [0, 1)
  is below its `chance` (default 1). The game rolled an integer there, always 0, so every item with
  any chance always dropped. No shipped loot table uses `anyOf`, so only mods' tables change.
