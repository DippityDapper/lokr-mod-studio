# Checking new content (units, encounters, quests, adventures, items, text, mods)

One command checks a unit definition or an encounter with no scene, in seconds:

```bash
tools/check-content.sh --units OrcWarrior --encounters combat_swampInvaders
```

The Editor must not have the project open. The run takes ~15–20 s, mostly Unity starting; each
check itself takes milliseconds. Exit code 0 means no errors. The report is printed and kept in
`test-output/content-check.txt`.

## Checking a content package

`tools/check-content.sh --package mountain/trolls` (several: `--package forest,heroes/gerald`) runs
the unit, ability, encounter and quest checks on everything in one of the game's content packages
(`Resources/packages/`, listed in its `index.json`; workstream V). Region packages hold many quests,
each played headless, so they take minutes; family and hero packages take seconds.

## Mods folder

Content can come from mods instead of edits to the project. Each mod is a folder under
`ExportedProject/Mods/`. In a player build it sits next to the game's data folder, unless the player
picked another folder in the title screen's Mods menu (Change; kept as `"modsFolder"` in the game's
`mod-settings.json`, Use default goes back) or started the game with `-mods <folder>`, which wins
over both. The Editor always reads its project's `Mods/` (the folder a player picked in its own Mods
menu aside), since that's where the mod kit edits mods.

```
Mods/
  my-mod/
    mod.json                                  { "id": "my-mod", "version": "1.0.0", "gameApi": "2.1", "dependencies": [], "loadAfter": [] }
    units/MyUnits.json                        a new file in a package kind folder: adds content (modding/ability-unit-json.md)
    abilities/my_ability.json                 the mod is a package; or packages/<name>/abilities/... for several
    balance/unitdefinitions/MyUnits.json      the older layout, mirroring Resources paths, loads the same
    balance/unitdefinitions/HeroDefinitions.json  same name as a core file in that folder: replaces it
    balance/heroroster/HeroRoster.json        same path as a core single file: replaces it
    balance/upgrades/UpgradesConfig.patch.json    a patch: merges into the core file
    scripts/MyHooks.cs                        C# compiled at load (modding/mod-csharp.md)
    assets/images/Asst_MiniPortraitMyHero.png an image: adds or replaces the sprite with that name (modding/mod-assets.md)
    strings/en.json                           the mod's text, merged by key (below); strings/de.json etc. translate it
    languages/uk.json                         a new language (below)
```

- **Mirror `Resources` paths.** Files mirror `Assets/Resources` paths. Case doesn't matter, and the
  extension can be `.txt`, `.json`, `.lua`, `.bytes`, `.csv` or `.xml`.
  - Content loaded as a folder (unit definitions, abilities, encounters, quests, and the items,
    loot tables, map modifiers and custom data under `balance/content`) takes every file under
    the folder.
  - A mod file with the same name as a core file anywhere under that folder replaces the core
    file (and `name.patch.json` patches it): the name matters, not the subfolder, so files the
    game later moves into subfolders (2026-10-27) are still found.
  - Single-file content (hero roster, adventures, achievements, upgrades, unit stats, arena,
    quest assigners, localization tables) is replaced whole by a mod file at the same path. For
    text, use `strings/` (below); to change a few base-game texts a JSON patch also works
    (`localization/en_US.patch.json`). Localization tables are JSON; a line-format table is refused.
  - Paths are the ones the game loads, which is the file's place under `Resources`. One file
    sits in a nested `Resources` folder: the arena combat list loads as `ArenaDefinitions`, so a
    mod's copy or patch goes at the mod's root (`ArenaDefinitions.patch.json`).
- **Patches.** A file named `<name>.patch.<ext>` at a file's path merges into that file instead
  of replacing it. This works for single-file content and for one file inside a folder (for
  example one unit in `EnemiesDefinitions_Orcs.txt`). Patches stack in load order on top of the
  core file, or on top of the last mod that replaced the whole file. The patch format follows the
  file it patches:
  - JSON: objects merge key by key. An array of objects that all have an `id`, `categoryId`,
    `combatId`, `variantId` or `name` merges entry by entry: same id merges into the entry, new ids
    go at the end. Any other value (a number, a string, a list of strings) is replaced. `"$remove"`
    in an object drops properties (`"$remove": { "someKey": true }`) or array entries by id
    (`"$remove": { "levels": ["mighty5"] }`). `"$append"` adds values to the end of a list,
    skipping ones it has (`"$append": { "quests": ["MyQuest"] }`); that is how a mod offers its
    quest in an existing adventure:

    ```json
    { "adventures": [ { "id": "forest", "questGroups": [
        { "name": "subNodes", "$append": { "quests": ["MyQuest"] } } ] } ] }
    ```
    (`balance/questsassigners/questAssigner-forest.patch.json`). A file that is itself an array of
    entries with ids (a file of several quests, such as `BuriedLoot.json`) is patched by an array,
    entry by entry: `[{ "id": "BuriedLootMountains", "visual": "MyVisual" }]`. Comments (`//`,
    `/* */`) are allowed.

    ```json
    {
      "categories": [
        { "categoryId": "mighty", "icon": "MyIcon",
          "$remove": { "levels": ["mighty5"] },
          "levels": [ { "id": "mighty1", "icon": "MyLevelIcon" }, { "id": "mighty6", "icon": "New" } ] }
      ]
    }
    ```
  - Unit definitions, unit stats and abilities are JSON too, so the same rules apply. One unit
    inside a folder file:

    ```json
    { "units": { "OrcWarrior": { "stats": { "health_max": 12, "$remove": { "initiativeModifier": true } } } } }
    ```
    An ability's action list is an array, so a patch replaces it whole. KeyValues patches
    (`name.patch.txt`) are no longer read.
  - A patch that isn't valid JSON (the error names the line), or that has no file
    to patch, is skipped and listed as an error in the report.
  - A patch of another mod's file (one it adds, or its replacement of the game's) applies only
    when the patching mod loads after that mod, so it depends on it; one loading before is
    dropped and listed as a conflict naming the dependency to add.
- **Text.** `strings/<language>.json` holds a mod's text as one JSON object of `"KEY": "text"`
  pairs (comments allowed, `\n` for a line break). A mod holding several packages can keep each
  one's text with it, in `packages/<package>/strings/<language>.json`; it loads the same way.
  The game's own text is split the same way: what one content package alone uses is in
  that package's `strings/` folder (`Resources/packages/<package>/strings/en_US.json`, `de.json`,
  `QUEST_en_US.json`, ..., named after the table it belongs to), the rest stays in
  `Resources/localization/`. The game loads each table with its packages' parts, so nothing a mod
  does changes: a key in `strings/` overrides the game's wherever the game keeps it, and a patch of
  a game table (`localization/en_US.patch.json`) still applies to its keys that moved.

  ```json
  {
    "UNIT_MY_ORC_NAME_0001": "Grumbol",
    "SKILL_my_smash_NAME": "Smash",
    "SKILL_my_smash_DESCRIPTION": "Damages every unit within a <style=\"highlight\">{aoeRadius}-hex</style> radius."
  }
  ```
  In skill and effect text, `{name}` shows the ability's variable of that name (an `AbilitySpecial` value), rounded, and
  `<style="highlight">` or `<style="concept">` style a phrase (quotes inside JSON text are `\"`).
  - The language is the file name: `en`, `en-gb`, `de`, `es`, `fr`, `fr-ca`, `it`, `nl`, `pt`,
    `ru`, `tr`, `ja`, `ko`, `zh-hans`, `zh-hant` or `ar` (the game's own names such as `en_US`
    work too; case and `_`/`-` don't matter).
  - Texts merge into the game's by key. A mod's key replaces the base game's text; two mods
    setting the same key is reported as a conflict, and the later mod wins.
  - In another language, text the mod doesn't translate shows in the mod's English.
  - Keys the game looks up: unit names `UNIT_<Name>_NAME_0001` (`_0002`… add variants picked at
    random; `<Name>` is the definition's `Name`), hero lore `UNIT_<Name>_LORE`, skills
    `SKILL_<id>_NAME`/`_DESCRIPTION` (or the ability's `LocalizationId`), effects with an icon
    `COMBAT_MODIFIER_<id>_TITLE`/`_DESCRIPTION`, items `ITEM_<id>_NAME`/`_DESCRIPTION`, map
    modifiers `MAPBUFF_<id>_NAME`, adventures `ADVENTURE_BRIEF_<id>_TITLE`/`_DESCRIPTION`,
    achievements `ACHIEVEMENT_<id>_NAME`/`_DESC`, arena diversifiers
    `ARENA_DIVERSIFIER_<id>_NAME`/`_DESCRIPTION`. Quest and encounter text is written in English in
    the quest itself; its translations use the keys `<questid>.<n>` (`modding/quest-json.md`).
  - `--strings` checks all of this (below).
- **New languages.** `languages/<id>.json` adds a language to the options menu:
  `{ "name": "Українська", "base": "ru" }`. The file name is its id (lower-case letters, digits,
  `-`; not one of the game's languages), and its text is `strings/<id>.json` over English. It
  uses its base language's font, localized pictures (victory signs) and text direction, so pick
  a base whose font has its letters; `--strings` warns about characters it lacks. The player's
  choice is kept by id, and if the mod is removed the game falls back to the device language.
  `"cultures": ["uk", "uk-UA"]` names the device languages it is the default for (unset: its id):
  a player whose device is set to one starts in it until they pick a language, where the game has
  no language of that culture (a German device stays German).
- **Adventures and the roster.** Fields the game used to hardcode:
  - per adventure, in its own file, `adventures/<id>.json` (the game's are in their region's
    package; `adventures/<id>.patch.json` changes one of them): `id`, `unlockAchievement`,
    `victoryAchievements`, `isTutorial` (one adventure must have it), `tutorialParty` (the heroes a
    tutorial run starts with; unset: the player's party), `showCreditsOnWin`, `mapZoom` (the map
    camera starts this much farther out; unset 1), `startNode` and `bossNode` (unset `start` and
    `boss`);
  - in `balance/adventures/AdventuresConfig.json` (a patch is enough): `loseQuest`, whose
    `onLoseCombat` cinematic plays after a lost fight (unset `devLoseQuest`), and the adventures'
    order (each id; a mod's own adventures come after the game's). Its entries are laid over the
    adventures' files, so a patch of it written before each adventure had its own file (2026-11-08)
    still changes, adds and removes adventures;
  - per hero, in its own file, `roster/<id>.json` (the game's are in their hero's package;
    `roster/<id>.patch.json` changes one of them; the id is the hero's unit's `UniqueId`): `id`,
    `locked` (until its unlock achievement is won), `unlockAchievement`, and `legend` (true: with
    the legends, who lead a party; unset: with the companions), which places a hero the list
    doesn't name; and `recruit`, its recruit offer: met in the game's taverns and on the road
    beside the game's own heroes, for `gold` or `gems`, by its `weight`, once a hero tagged
    `requiresTag` is in the party and `unlockAchievement` is won, in the `quests` named (unset:
    all of them), its lines `RECRUIT_<id>_TALK`, `_TEXT` and `_JOIN` in the mod's strings; on a game
    hero it replaces the game's own offer of it (`modding/quest-json.md`, "Recruits from the hero
    roster");
  - in `balance/heroroster/HeroRoster.json` (a patch is enough): `defaultParty`, the party a new
    profile starts with (unset: the first heroes that start unlocked), and the heroes' order under
    `legends` and `companions` (each id; a mod's own heroes come after the game's, in the list
    their file names). Its entries are laid over the heroes' files, so a patch of it written before
    each hero had its own file (2026-11-16) still changes, adds and removes heroes.

  - per atlas, in its own file, `atlases/<id>.json` (the game's is `main`; `atlases/main.patch.json`
    adds polaroids to it): its polaroids, each the adventure it starts, where it stands, its size,
    its look (none: empty) or its own pictures (still or animated), and `unlockedBy` (an adventure
    that must be won first); its art (an image, `game:table` or a plain surface), camera box, zoom,
    its own polaroid parts, order and music (`modding/atlas-json.md`). `--mods` checks each atlas a
    mod adds or patches (`ContentCheck.CheckAtlas`): adventures and pictures that don't exist,
    animated pictures whose frames don't read, a part's picture that isn't there, art of the game's
    other than `game:table`, a zoom out of order or not above 0, a polaroid's `scale` outside 0.25 to
    4, an unknown track, unlocks that lead back to themselves (never unlocked), an `unlockedBy` that
    is no adventure; warnings for an atlas without polaroids (not shown), art on the game's atlas
    (always its table), a farthest zoom more than the box shows, an empty polaroid with no picture
    (drawn as a plain stand-in), a polaroid outside the camera's box and two polaroids on each other.

  Still fixed in the game: a party of three in the hero room and a team of four on the map (the
  screens have that many slots), the `LEGEND` state that marks legends, and the `metagame-` prefix
  of the atlas's own runs.
- **Load order.** Mods load after their `dependencies` (which must be present) and `loadAfter`
  mods (if present), ties by id. A later mod's file wins over an earlier one's, and that is
  reported as a conflict.
- **Switching mods on and off:** the MODS button on the title screen lists every mod in the
  folder, and selecting one switches it. The choice is kept in `mod-settings.json` in the game's
  settings folder, overrides `mod.json`'s `"enabled"`, and applies the next time the game starts.
- **Skipped mods.** A mod is skipped, with the reason in the report, when:
  - it is switched off in the game's Mods menu, or else disabled in `mod.json` (`"enabled": false`);
  - it is missing a dependency, or depends on a skipped mod, or on a version outside the range it
    names (`{"id": "other-mod", "version": ">=1.2"}`, `modding/README.md`);
  - it is in a dependency cycle;
  - it was made for another content API version (`"gameApi"`: another major version, or a newer
    minor one than the game's, `modding/content-api.md`);
  - it has no `mod.json` with an id.

- **Saves.** Each save records the mods it was written with. Choosing a slot last played with mods
  that aren't loaded now warns first, naming them. If a mod is removed or disabled, a run or party
  that uses its content is set aside in the save (not deleted) and comes back when the mod is
  loaded again. If an update renames an id (a unit, hero, item, quest or adventure id), list
  it in `mod.json` so old saves follow: `"saveRenames": [{"from": "OldId", "to": "NewId"}]`.

Check content with mods applied, and see what they loaded, replaced, added and patched:

```bash
tools/check-content.sh --mods default --units MyNewUnit
```

`--mods DIR` uses another folder (the test fixtures are in `ExportedProject/TestFixtures/Mods`).
With `--mods` alone the tool only reports; it always applies every patch, compiles every mod's C#
and reads every loose image and string table first, so their errors show up without playing
anything. The exit code is 1 when a mod was skipped, a patch, a C# file, an image or a string table
failed, or a check has errors.

## Quests, adventures, items and whole mods

```bash
tools/check-content.sh --quests MyQuest --adventures myAdventure --items
tools/check-content.sh --mods default --added
```

- **A quest:**
  - its encounters exist;
  - the quest rules the game also checks at load (`QuestRules`, `modding/quest-json.md`, "Checks"), the same
    words: what stops it working (a dialog, a reward list a reply names, a node a jump names, a reward type, a
    reply subtype, a C# hook or an encounter that isn't there, recruits that aren't `{"draw", "level"}`, a fight
    started while the quest lists none) is an error, the rest warnings (no onReach, two nodes of one id, a
    showRewards naming no reward list, recruits never shown, a dialog opening on a line with no picture);
  - what offers it (an adventure's quest assigner) or starts it (other content or code), or a
    warning that nothing does;
  - played headless from a fresh run's start node to the next node choice under three seeds, so
    different dialog choices and dice rolls are taken. Errors, crashes (with where) and stalls
    are reported.
- **An adventure:**
  - its config entry, achievements and tutorial party;
  - the rules the game also checks at load (below, "Adventures at load"), the same words: what
    stops a run (a quest or quest group that isn't there, no assigner, no map, the start or boss
    node off the map) is an error, the rest warnings;
  - a short headless run (two fights), when nothing is an error.
- **A quest's fight over several rooms, in the kit** (AB16d, its inspector's quick checks,
  `FightRooms`): a room before the last whose `OnEnd` leaves the fight (the fight's resume, the
  map, the defeat or victory screen) never lets the next be fought; rooms with no walkable hexes
  leading from the party's spawns in one to the next one's leave them unable to reach each other;
  and a later room whose `OnStart` doesn't walk the party in is noted (its units come to the party).
- **A quest's and an encounter's C#, in the kit** (AB22c, their inspectors' quick checks,
  `NodeHooks.Problems`): every hook they name (a quest's fields and map events, its steps' hook and
  instant, a result list or a reward's value given by C#, a dialog node's fields; an encounter's
  values, rules and its fight dialogs' values) is checked against the mod's C# as the kit compiles it
  and the game's: one named by no name yet, one neither has (where the game's own hooks of its kind
  are in the project), one taking or giving other things than the game passes there, and the mod's C#
  not compiling. A step of the mod's own C# (`[CinematicStepType]`) is known though the content as
  configured hasn't it yet.
- **As a quest, an encounter or a battlefield is edited in the kit** (AB24d, AB24e, their
  inspectors' quick checks): a reply or a step starting the quest's own fight (`setEncounters
  "quest"`) while the quest lists no `encounters` is an error, as it would start nothing (no
  shipped quest does it); a battlefield of a mod's whose variant has no heroes' places says so in
  its inspector, with **Add hero places**, and an encounter fought on it says it seats no party
  (the full encounter check warns of every variant without hero spawns, below).
- **Before a quest or an adventure is played in the kit** (its Quest and Adventure play sandboxes,
  AB16): the same checks without the headless play (`ContentCheck.CheckQuest` and `CheckAdventure`
  with `play: false`); an error stops it starting, and the findings go to the Results window.
- **Items and loot tables** (`--items`; content API 3.31, the game's own rules, `ItemRules`, the
  same at load and in Mod Studio: `modding/data-json.md`, "Checks"): each item's shape, settings,
  values, icon (still or animated) and hooks, an item used when picked up with nothing to use; each
  loot table's shape, the items, units and tables its entries name, its entry types (the game's and
  the mods' `[LootEntryType]`), a table including itself, a `oneOf` with nothing to draw,
  quantities, slots and chances; two items or tables of one id. What the game can't use is an
  error, the rest warnings. At load a broken item or table is left out and reported, never the game.
- **A mod's own achievements** (with `--mods`; `modding/data-json.md`, "Achievements"): each
  `achievements/<id>.json`'s shape, an id of its own, its `goal`, `hidden` and icon.
- **In the kit**, an item, loot table, map modifier, balance group, achievement or arena entry is
  checked as its prefab is edited, in plain words (the mod kit's `docs/using.md`, "Data").
- **In the kit, what a run needs that a file doesn't say** (the whole workflow, 2026-11-16): an
  adventure whose boss node's quest is the mod's and neither it nor the fight it starts shows the
  victory screen or goes on to the next adventure is noted (`AdventureChecks.Ending`: a fight won
  goes back to the map, where the run would stay); a battlefield variant of the mod's with no hero
  spawns is said left to fill in (`LeftToFill.Battlefield`: the party stands only on those); an
  ability aimed at others with no cast range, or any used in fights with no cooldown or action
  cost, is said left to fill in (`LeftToFill.Ability`: the game can't read it without them); and an
  adventure of the mod's whose brief has no English title or description is too
  (`LeftToFill.Adventure`: the text check above wants both).
- **`--added`:** finds what the loaded mods add or replace from their files (units, abilities,
  encounters, quests, adventures, atlases, items and loot tables, achievements) and checks each, plus `--strings` and
  `--names`. One command for a whole mod.

### Adventures at load

As the game loads, it checks every adventure a mod adds, and each of the game's adventures whose
file or quest assigner a mod changes (then only what the change brought, not what the game's own
files have). Each problem is a warning in the content report, `<mod>: <file>: <problem>`, counted
by the developer overlay with the mod's other warnings; it never stops the game. The rules
(`AdventureRules`, also behind `--adventures` and Mod Studio):

- a setting the game doesn't read in `adventures/<id>.json` or the assigner (with the one meant,
  when it is a letter or two off: `"questgroup"` for `questGroup`); the game ignores it;
- a quest group a node or a default names that isn't in `questGroups`, a node with no group and
  no `defaultQuestGroup`, and a quest that doesn't exist (`defaultQuest`, `globalQuests`, a group's,
  a node's own or forced; a candidate's `|LIMIT` is left off);
- no quest assigner, or no entry for the adventure in it, or a `mapPrefab` that is no map;
- an assigner node that isn't on the map (its quests never appear);
- the start or boss node (`startNode`, `bossNode`) not on the map;
- a node the party can reach with no road forward (by `mapOrientation`: toward larger x when
  `Horizontal`, larger y when `Vertical`, else from each road's `from` to its `to`), and a boss it
  can't reach;
- a quest group with fewer quests than the nodes drawing from it (stops between nodes aside, as
  the game's own maps leave most of those empty, and a group with no quests, which is meant to be
  empty): a quest is used once on a map, so the rest get `defaultQuest`;
- an adventure on no atlas (players can't start it);
- no brief or save-slot picture of its own (`Asst_MapPreview_<id>`, `Asst_SlotAdventure_<id>`), with
  the picture shown instead, or the plain stand-in (`modding/atlas-json.md`, "Text and images").

The map is checked once the game's bundles are loaded (always in the game; a tool calls
`GameDiagnostics.BootstrapAssetBundles` first).

New content can start from a working example: `tools/new-content.sh unit|ability|quest|adventure
<Id> --mod path/to/Mods/my-mod` (`modding/README.md`).

## Name check

```bash
tools/check-content.sh --mods default --names
```

Lists words in content names (ids, keys, tags, labels) that are neither in the game's English text
nor in `tools/name-allowlist.txt`, as warnings with an example and where they are. Most are typos
(`OrcWarior`); a real word the game's text doesn't use (a new character's name) goes in the
allow-list. The base game reports none.

## What the text check does

```bash
tools/check-content.sh --mods default --strings
```

- **Missing English (error).** Every name and description the game shows for the loaded content
  has English text: units, hero lore, skills with an icon, effects with an icon, items, map
  modifiers, adventures, achievements that aren't hidden and arena diversifiers. Without it the
  game shows the raw key. The base game's own 49 gaps (props, spawn markers and the like) are
  listed in `ShippedErrors.MissingText` and only counted.
- **Untranslated text (warning).** A mod's translation that lacks keys its English has; those
  show in English. A mod's English is all its English tables together (its own `strings/en.json` and
  its packages'), and a language's tables are checked together the same way.
- **Font coverage (warning).** Characters in a mod's table that the language's font lacks show as
  boxes. The fonts' characters are listed in `Resources/localization/*-CHARS.txt` (shared Latin,
  Cyrillic and Turkish, plus the Arabic, Japanese, Korean and Chinese sets), which match the
  shipped text exactly.
- **Broken tables (error).** Not valid JSON, a value that isn't text, or a file name that isn't a
  language.

## Unused content report

```bash
tools/content-usage.sh
```

This lists what a player can't reach: quests no adventure offers, encounters and templates no
quest uses, and units, abilities, items and loot tables nothing reachable names. Each comes with
what still refers to it. `--mods DIR|default` includes mods, so a mod can find its own dead
content. It's a list of candidates: ids the game builds from parts at run time are covered only
when the C# extends a literal with `+`. The report goes to `test-output/content-usage.txt`.

## What a unit check does

1. **Definition**: the id exists (otherwise similar ids are suggested); `UnitDefinitionValidator`
   finds duplicate skills, a missing model, zero move speeds, and playable heroes (anything
   inheriting `Hero`) without skill tiers 1–3.
2. **Usage**: says when nothing in the game uses the unit yet (no roster, recruit loot table,
   encounter template or `SpawnUnit` names it) — expected for new content.
3. **Visuals**: the model has a prefab in the `units` AssetBundle and exported animation timelines
   (re-export with `LoKR/Simulation/Export All Animation Timelines` after adding a model).
4. **Skills**: every skill and every skill-tier entry exists; skills the AI can't pick on its own
   (no `AIConfigB` brain) are flagged — a warning for enemies, a note for player heroes; units with
   an `OnThink` skill are recognised as having custom AI; a playable hero whose first level has no
   active skill (none in `skills`, none among its level 1 picks) is warned that it plays with only its
   basic attack (`UnitDefinitionValidator.Warnings`).
5. **Challenges**: a hero's first level (the unit its `UniqueId` names) lists its challenge skills, or is
   warned that it has none and so can't take part in dice challenges (`FightContentCheck.CheckChallengeSkills`;
   `modding/ability-unit-json.md`, "Characters").
6. **Fight**: a headless duel — heroes fight an `OrcWarrior`, other units fight Gerald — must finish
   with the unit using an ability and logging no errors; then the same under the game's AI.

## What an ability check does

`tools/check-content.sh --abilities heavy_strike,my_ability` (and `--added` for every ability a
mod adds): it loads (the parse errors naming it otherwise, and similar ids for an unknown one); its
parents (`InheritsFrom`); its own modifiers and those it shares from its parents; modifiers its
actions apply or remove by a name no ability defines (an error); events the game never sends, its
own and its own modifiers' (`OnAttacked`, `OnUnitMoved`, ...: a warning naming what to use
instead, `modding/ability-unit-json.md`, "Areas, events and hit tags"); `AbilitySpecial` values
nothing in it uses (a warning); its icon; and the units that have it. A hit's tag outside the
game's list stops the ability loading, and that error names the tags it takes.

## What an encounter check does

1. Its battlefield (the one its file names, else the one of its name) exists; its file exists
   (otherwise the default logic runs); every spawned unit id has a definition; every variant has
   hero spawns. A unit it spawns under the AI (the battlefield's enemies, its file's spawns that
   aren't decorative or played by the player, and its enemy groups') whose skills have no AI brain is warned about: the
   AI would only walk or pass with it. Units with no active skill (walls, totems) aren't named. No
   shipped battlefield has one (measured on its 333 templates).
2. What its file sets: the battlefield when it's another, the variant it chooses, the units it
   adds, its enemy groups (each unit with its wake range, its area and woke steps), its own camera
   (the box and the zoom it locks; a zoom wider than the box is a note), what ends the fight (its
   rules, or the game's), its event handlers, and how many party members the battlefield seats
   (`encounter-json.md`).
3. **Roles nothing gives**: roles its steps, events and rules name that no spawn, seat, prop, unit
   tag or step of the battlefield gives: likely typos, warned about. In a file with C# hooks they
   are notes, since a hook may give them. Two shipped files do this (`EncounterToolingTests`
   lists them).
4. It names the first quest that lists it, then plays it headless as an `EncounterSession` (the
   battlefield's default quest context, a level-1 party sized to its hero spawns), every side
   under AI — start cinematic, fight, end cinematic, outcome — and notes the script steps it
   skipped for naming an absent role (an empty seat, a spawn that didn't spawn), with why.
5. **Exploration** (enemy groups, `encounter-json.md`), as the fight is set up: hexes of a group's
   area no one can stand on (off the board or blocked) and a group the party can't walk to from
   where it starts (no hex it reaches is on its area, within its units' wake range or next to one
   of them: it would never wake, and the fight couldn't be won) are warnings; a group a party
   member starts within range of (it wakes as the fight starts) is a note. After the playthrough,
   which groups woke and why (`ExplorationReach`, `EncounterExploration.Problems`).
6. **Camera** (`encounter-json.md`, Camera and music), as the fight is set up: walkable hexes of the
   board outside its own camera bounds, which the player can't see, are a warning
   (`EncounterCamera.Unseen`, `FightContentCheck.Unseen`).
7. If it never finishes, the report says where it stopped: the active unit, a cinematic still
   running, and units stuck mid-activity with their animation.

To test an encounter's behaviour rather than check it, `EncounterTest` (same folder) plays it and
looks at a moment of the fight: `EncounterTest.Of("combat_x").WhenRound(3).Run().At.Alive("orcs")`
(see `encounter-json.md`, Testing).

Errors the shipped game itself produces (listed in `ContentCheck.KnownShippedErrors`) are reported
as warnings.

The unit, ability and encounter checks run on the fight rules alone (`FightContentCheck`, in
`Ironhide.Legends.Checks`; reports are `CheckReport`s): `ContentCheck` readies the game (saves
isolated, bundles loaded) and adds what only the whole game knows through a `FightCheckHost` (what
uses a unit, which quest lists an encounter, the ids props carry). The mod tools project runs the
same checks from the kit's Check content sandbox (`com.lokr.kit.rules`), without those three
findings.

The adventure, atlas, quest and map checks that play nothing live in the game's main assembly
(`AdventureContentCheck`, `Model/Metagame/AdventureContentCheck*.cs`, since 2026-12-31): `ContentCheck`
runs them first and then its headless plays (the adventure's through `AdventureRules`, above), the link's `check` request runs them in the game
(`docs/studio-link.md`), and Mod Studio can call them in-process. A quest's "nothing offers or
starts it" needs the editor's reachability report; without it the in-game check says only that no
quest assigner offers it.

## From code and tests

`ContentCheck.CheckUnit(id)` / `ContentCheck.CheckEncounter(name)`
(`Assets/Scripts/Ironhide.Legends.ModTools/ContentCheck.cs`) return a report with findings; see
`Tests/EditMode/ContentCheckTests.cs`, which checks the sample mod hero `ModTestScout` (in the
`TestFixtures/Mods/units` fixture mod) and proves a broken unit is caught. What `--mods DIR --added`
does is shared with code: `ContentCheck.LoadMods(dir)` loads the mods as the game does (patches, C#,
loose assets, text tables; false when a mod is skipped or anything failed), then
`ContentCheck.CheckModContent()`, `StringCheck.Check()` and `ContentCheck.CheckNames()` (warnings
only); the mod kit's `KitWholeModTests` checks a whole mod made in the kit so.

## Running the test suites

```bash
tools/run-tests.sh editmode              # everything, ~1 min
tools/run-tests.sh editmode HeadlessCombatTests
tools/run-tests.sh playmode EncounterEquivalenceTests twins
```

Results go to `test-output/<name>.xml` and `.log`; failures and inconclusives are printed grouped
by cause.
