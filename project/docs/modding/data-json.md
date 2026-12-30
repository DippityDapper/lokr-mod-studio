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
- **Items:** `{id: {fields}}`. `mapCanUseOnTarget` and `mapUseHandler` are hooks
  `(ItemInstance instance, Hero target)` returning bool and void
  (`Ironhide.Legends.Content/Data/BasicItems.cs`).
- **Map modifiers:** `{id: {category, level, icon, visible, events}}`. Event handlers are hooks
  `(AbilityContext, MapHeroModifierInstance)`.
- **Custom:** `{name: value}`, merged into `DataJson.Custom` (`eventPriorities`, which event
  priorities read as `{"custom": path}`).
- **Values:**
  - `{"lazy": v}` is a function returning v;
  - `{"config": "a.b"}` is the config value, read at load as the Lua did;
  - `{"hook": name}` is a C# method.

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
