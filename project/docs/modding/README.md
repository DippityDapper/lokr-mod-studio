# Modding Legends of Kingdom Rush (the reconstruction)

Start here. This page is the map: what a mod is, how to start one, how to check it, and where
each kind of content is documented. Everything a mod adds is JSON, images, WAV sounds and, for
new behaviour, C#. No Unity is needed except for heavy art (new map art, unit models); particle effects are JSON
files (`particles.md`), and changed copies of the game's effects, projectiles and units are too (`variants.md`).

To get the moddable game and Mod Studio, run the LoKR Moddable installer: it makes a moddable copy of your Steam game
with Mod Studio in it, and its mods folder is `LoKR Moddable/game/Mods` ([../release/install.md](../release/install.md);
Mod Studio's tutorial 1, [01-install.md](../../../mod-studio/docs/tutorials/01-install.md)). The quick start's tools
below run Unity: they are for the moddable game's Unity project (`../release/install.md`, "The Unity build").

## Quick start

```bash
tools/new-content.sh unit MyOrcBrute --mod ExportedProject/Mods/my-mod
tools/new-content.sh quest MyFirstQuest --mod ExportedProject/Mods/my-mod
tools/check-content.sh --mods default --added
```

1. `new-content.sh` starts content from a working example: `unit`, `ability`, `quest` (offered in
   forest) or `adventure` (on the forest map). It makes the mod folder and its `mod.json` when
   missing, and writes the English text the content needs.
2. Edit the files it wrote.
3. `check-content.sh --mods default --added` checks everything the mods add, in seconds and
   without opening the game. It plays fights, quests and a short adventure run headless.
4. Play it: in the copy the installer makes the folder is `LoKR Moddable/game/Mods`; in a built
   player it is `Mods/` next to the game's data folder (`builds/linux/Mods`); in the project it is
   `ExportedProject/Mods`; unless another was picked in the title screen's MODS menu (Change) or the
   game was started with `-mods <folder>`. The MODS menu switches mods on and off, sets their load order, tells their
   clashes, shows the folder (Change, Open folder, Use default) and downloads mods from mod servers, with search, tags
   and filters (`mod-servers.md`). Mod Studio edits mods there itself.

The tools run Unity in batch mode, so the Unity Editor must not have the project open.

Mod Studio (`mod-studio/` beside this project; its tutorials in `mod-studio/docs/tutorials/`) is the
modding program: built from the game's own code, it makes characters, abilities and their effects from
your art, writes the files below, and tests them in the running game through developer mode's link
(`../studio-link.md`). The Unity mod kit, which made every kind of content as prefabs in a Unity
project, was archived on 2026-12-27 (Mod Studio replaces it); the notes below that say "in the kit"
describe what it did.

## What a mod is

A folder with a `mod.json`:

```json
{ "id": "my-mod", "name": "My mod", "version": "1.0.0", "gameApi": "3.2",
  "dependencies": [], "loadAfter": [], "enabled": true, "saveRenames": [] }
```

- `id` is required and unique; `dependencies` must be present and load first; `loadAfter` mods
  load first when present. Among mods free to go either way, the order the player set in the Mods menu (Up and Down on
  INSTALLED, kept in `mod-settings.json`) decides, else their ids.
- `filter` (content API 3.26): how the mod's pictures are drawn when a picture's own file doesn't say:
  `"point"` keeps every pixel a sharp square (for pixel art), `"smooth"` (the default) blends them
  (`mod-assets.md`, "Sharp pixels"). Any other word is an error in the report, and the pictures are drawn smooth.
- `description` (optional): a sentence or two about the mod, which the Mods menu and a mod server's catalog show; a
  `picture.png` (or `.jpg`) beside `mod.json` is the picture they show (`mod-servers.md`).
- `tags` (optional): tags you choose from the game's list, `"cosmetic"`, `"story"`, `"hard"`, `"easy"`, `"humor"`,
  `"overhaul"`, `"balance"` and `"quality-of-life"` (others are ignored). What the mod holds (characters, abilities,
  effects, adventures, atlases, maps, quests, encounters, items, sounds and music, translations, interface hooks, C#) is
  worked out from its files by the game, a mod server's catalog tool and Mod Studio's Share alike, so it is never
  written by hand. The Mods menu shows both and filters by them.
- `mature` (optional): `true` when the mod holds gore, nudity or strong language; the Mods menu then blurs its picture
  and hides its description until the player shows mature content. Mod Studio's Share asks. Older games ignore these
  fields, so a mod with them still loads there.
- A dependency is a mod's id (any version), or an id with the versions that work:
  `{"id": "other-mod", "version": ">=1.2 <2"}`. A range is one or more comparisons (`>=`, `>`,
  `<=`, `<`, `=`, or a bare version for that version alone), all of which must hold; versions
  compare number by number (`1.10` is newer than `1.2`, missing numbers count as 0, what follows a
  `-` is left out). A mod whose dependency's version is outside its range is skipped, with the
  reason, as one whose dependency is missing. Since content API 3.2.
- `gameApi` is the content API version the mod was made for (`content-api.md` states the game's).
  A mod made for another major version, or a newer minor one, is skipped with the reason; a mod
  without it loads, with a warning in the report. `new-content.sh` writes the current version.
  - 2.0 (2026-10-28): `CinematicHelper.AddFxToPositionI` and `AddFxToUnitI` return an `IEffect`
    (`Stop()`), and `GetClickInteractive` an `IClickInteractive`, instead of the scene's
    components, so encounter code no longer depends on the game's view. A 1.x mod naming the
    old return types needs updating. The fight rules also moved to their own assembly
    (`Ironhide.Legends.Rules`), so a mod's asset bundle built before that holds rig or
    battlefield components needs rebuilding (`mod-bundles.md`).
  - 2.1 (2026-10-29): `CinematicSteps` (`Instant`, `Wrap`, `WaitUntil` for encounter hooks), the
    same three `ContentApi` has. Nothing removed, so 2.0 mods still load.
  - 3.0 (2026-10-30): the fight's views (unit views, effects, battlefield props, the fight HUD,
    cameras, sprite sheet loading) moved to their own assembly, `Ironhide.Legends.FightView`, for
    the mod tools project. Nothing in the C# API changed (mod C# compiles against every game
    assembly), but a mod's asset bundle built before holds components by their old assembly and
    needs rebuilding (`mod-bundles.md`). Mods made for 2.x: set `"gameApi": "3.0"` once their
    bundles are rebuilt.
  - 3.1 (2026-11-01): `ModLog` for mod C# (`mod-csharp.md`): lines in the game's log under the
    mod's name. Nothing removed, so 3.0 mods still load.
  - 3.2 (2026-11-03): dependencies with versions in `mod.json` (`{"id": ..., "version": ...}`).
    Nothing removed, so 3.1 mods still load.
  - 3.3 (2026-11-03): a mod's `kit/` folder (`kit/<package>/`: Unity packages of editor tools for
    the modders building on it, which the mod tools project loads) is never read as content.
    Nothing removed, so 3.2 mods still load.
  - 3.4 (2026-11-03): `[ExpressionFunctionType]` and `[AIConsiderationType]`, expression
    functions and AI considerations from mod C# (`mod-csharp.md`). Nothing removed, so 3.3 mods
    still load.
  - 3.5 (2026-11-03): `[FightRuleType]` and `[EncounterEventType]`, fight rules and encounter
    events from mod C#. Nothing removed, so 3.4 mods still load.
  - 3.6 (2026-11-03): `[LootEntryType]`, loot entry types from mod C#. Nothing removed, so 3.5
    mods still load.
  - 3.7 (2026-11-03): `[CinematicStepType]`, cinematic steps from mod C#. Nothing removed, so 3.6
    mods still load.
  - 3.8 (2026-11-03): the types mods implement for the registries are documented (`AbilityAction`,
    `ParseConfig`, `IExpression`, `AIConsiderationDataSource`, `CinematicItem`,
    `CinematicItemInstant`, `ILootItemGenerator`, the loot result, `JSONNode`), as are the typed game
    events (`GameEvent`, the fight, turn, unit death and map events) and a custom dialog node's
    types (`DialogNode`, `IDialogFields`), and mod C#'s uses outside the API are noted. Nothing removed, so 3.7 mods still load.
  - 3.9 (2026-11-16): an encounter's spawns can be decorative, arrive in a later round (waves) or
    when a step calls them (`held`), face either way, and come in spawn groups of which a fight
    takes one by weight; the `SpawnUnits` and `RemoveUnits` steps, the `RoomPosition` value (a
    point of the room), and the fight API's `SpawnDecorative` (`encounter-json.md`). Nothing removed, so 3.8 mods still load.
  - 3.15 (2026-12-24): the extension hooks (`hooks.md`): menu buttons (`MenuButtons`), mod settings in
    the options window's Mods tab (`ModOptions`, read by ability expressions as `option(#key)`), HUD widgets
    (`HudWidgets`), hero panels (`HeroPanels`), tooltip lines (`TooltipLines`), toasts, popups and windows
    (`ModUI`, `ModWindow`, `ModUIKit`), settings, buttons and indicators declared in `ui/*.json`, and
    `"author"` and `"credits"` in mod.json (listed in the game's credits). Nothing removed, so 3.14 mods
    still load.
  - 3.16 (2026-12-24): particle effects from files (`particles/<name>.json`, `particles.md`), variants of
    game assets (`variants/<name>.json`, `variants.md`) and `"particles"` in `fx.json`. Nothing removed, so
    3.15 mods still load.
  - 3.17 (2026-12-27): tooltip lines and hero panels declared in `ui/*.json` (`"tooltips"`, `"heroPanels"`,
    `hooks.md`), `TooltipLines.AddAbility`/`AddUnit` and `ModOptions.Make` (a setting checked without registering
    it). Nothing removed, so 3.16 mods still load.
  - 3.18 (2026-12-28): panels, commands and keys (`hooks.md`): drop-down panels of commands (`Panels`, `"panels"`),
    named commands with parameters, where they apply, the "changes your save" tag and a cheat flag (`DevCommands`,
    `"commands"`, chaining the hooks' actions and the game's built-in commands), keys that open a panel or run a
    command, rebindable in the Mods tab (`HookKeys`, `"keys"`; the key under Escape by its place), picker sources
    (`PickerSources`), and "Grave" or "`" for that key in any key setting. Nothing removed, so 3.17 mods still load.
  - 3.19 (2026-12-28): the game's developer menu (`game.dev` on the key under Escape, `hooks.md`, `DevMenu`): about 70
    built-in commands (`BuiltInCommands`: the fight's, the map's, the run's, the profile's and the game's), picker
    sources `recruits`, `mapRegions`, `shops`, `achievements`, `cinematics`, `animations`, `arenaFights`, `arenaTwists`,
    a panel's first favourites and footer line (`HookPanel.Favourites`, `Footer`), `DevCommands.RunAt`, `CheatRunning`,
    `CheatedNow`, and commands run in a run recorded as its choices (`cheat`), replayed by its replay. A mod's panel on
    the key under Escape alone no longer opens (the game's menu has it): give it another. Nothing removed, so 3.18 mods
    still load.
  - 3.20 (2026-12-28): a panel row of two pickers (`RowControl.TwoPickers`, `"twoPickers"`, with `SecondParameter`,
    `SecondChoices`, `SecondSource`), the developer menu's `game.putQuest` (a quest on a node) and `game.useAbility` (a
    unit using one of its abilities on a target), the four tools moved from the base game's retired debug tools
    (`game.showHexes`, `game.showFps`, `game.combatLog`, `game.outlineTextBoxes`, E4), the picker source `unitAbilities`, and Mod Studio's link to them
    (protocol 4: `commands`, `runCommand`, `pressKey`, `show panel`, `docs/studio-link.md`). Nothing removed, so 3.19 mods
    still load.
  - 3.21 (2026-12-28): sprite effects in stages (`fx.json` `"stages"`: parts of their own frames folder or particle
    effects, point, sound, start and stop events and `delay`, `mod-assets.md`), a camera shake (`"shake"`) on an effect,
    a stage, a particle file or a projectile, and the fight waiting for an effect while it plays (`"holdsTurn"`, the
    game's turn ticker). A looping sprite effect now ends on its `removeEvent`. Nothing removed, so 3.20 mods still load.
  - 3.22 (2026-12-29): projectile kinds (`projectile.json`, `mod-assets.md`): particle effects of the mod's flown with
    its frames or alone (`"particles"`, a folder with no images), a ray of its picture on the game's ray line
    (`"ray"`: `width`, `scroll`, `repeats`; a ray template alone is one too), a lightning of its own colours (`"lightning"`:
    `color`, `glowColor`, `width`, `jitter`), a ray's or lightning's particle effects at its ends (`"start"`, `"end"`),
    and the template's copies of its picture hidden (now the default) or drawn (`"copies"`). Nothing removed, so 3.21
    mods still load.
  - 3.23 (2026-12-29): a particle file's or trail's `texture` can name one of our bundle's pictures (`fx-soft-light`,
    `fx-star`, `fx-spark`, `fx-ring`: Kenney's CC0 particle art, `particles.md`), an image of that name next to the file
    still coming first; a system's own `scale` (in a file of layers), the whole effect's `scale` and a shape's scale may
    mirror (a negative axis); a curve's keys may give
    their slopes in and out (`[time, value, in, out]`, a smooth curve) and a curve takes 16 keys; `sizeOverLifetime`,
    `sizeBySpeed` and `limitVelocityOverLifetime` take `x`, `y` and `z` apart, and `main` a start size apart
    (`startSizeX`, `startSizeY`, `startSizeZ`); `maxParticles` may be 0. Nothing removed,
    so 3.22 mods still load.
  - 3.24 (2026-12-29): the `warp` shader preset for sprite effects and projectiles (`shader-presets.md`: what is behind
    the sprite bent round its centre, its picture the mask: `pinch`, `swirl`, `ripple`, `wavelength`, `speed`; a unit
    naming it is refused); a particle file's `multiply` and `premultiplied` blends draw with our bundle's shaders in every
    copy of the game (`multiply` drew a flat colour in the game before, `particles.md`), and our bundle has the
    `particles-multiply` and `particles-premultiplied` materials; `renderer.maxParticleSize` goes up to 10 (from 1).
    Nothing removed, so 3.23 mods still load.
  - 3.25 (2026-12-30): a mod effect's draw order (`sortingOrder` of a sprite effect, a stage or a particle system,
    `mod-assets.md` "Draw order") is in front of (0 and up) or behind (below 0) the unit or place the effect is on,
    drawn among the board's units by depth as the game's own effects are (before, it was one place for the whole
    board: an effect on a hero covered the units standing in front of him); 1000 and up and -1000 and down keep the
    old meaning, over or under every unit; the order among an effect's own parts is kept. A mod effect of one part
    (`fx.json` without stages) no longer draws a stray copy of its frames at the effect's own origin. Nothing removed,
    so 3.24 mods still load (their back parts lying on the ground may want -1000 and down).
  - 3.26 (2026-12-30): sharp pixels (`mod-assets.md`, "Sharp pixels"): `"filter": "point"` (each pixel a sharp
    square, for pixel art) or `"smooth"` (blended, the default) in a sprite effect's `fx.json` and its stages, a
    `projectile.json`, a particle system or a file of layers (`particles.md`), an image's settings file, and as the
    whole mod's default in `mod.json` (a flipbook without a `filter` of its own follows it too; a rig's atlas is drawn
    as its mod says). Nothing removed, so 3.25 mods still load.
  - 3.27 (2026-12-31): shaders from a mod's own bundles (`shader-presets.md`, "Shaders from your own bundle"):
    `"shader": { "bundle": "my-glow", "_Color": "#FFD23F" }` on a unit, a sprite effect and its stages, a projectile
    and a particle layer's `renderer`, naming a material or shader the mod's bundles hold (built with Unity for Linux
    and Windows; a bundle of only shaders and materials is named `shaders.<mod id>`), its other settings the shader's
    properties; one that isn't there is a warning in the content report and the look is drawn without it. Nothing
    removed, so 3.26 mods still load.
  - 3.28 (2026-12-31): our building-block shader (`shader-presets.md`, "Building blocks"):
    `"shader": { "blocks": [ { "block": "dissolve", "amount": 0.4 }, { "block": "rim" } ] }` on a unit, a sprite
    effect and its stages, a projectile and a particle layer's `renderer`: picture layers, noise dissolve, colour ramps,
    rim glow, brightness, masks, blending between frames, blend modes and a warp, stacked in order and tuned, with no
    Unity; what is wrong in them is a warning in the content report and drawn without it. Nothing removed, so 3.27
    mods still load.
  - 3.29 (2026-12-31): adventures checked at load (`../content-checks.md`, "Adventures at load"): each adventure a
    mod adds, and a game adventure whose file or quest assigner a mod changes, is checked as the game loads, its
    problems warnings in the content report (settings the game doesn't read, quest groups and quests that aren't
    there, assigner nodes not on the map, the start and boss nodes, a node with no road forward, a quest group with
    fewer quests than its nodes, on no atlas, no brief or save-slot picture). A mod map's own song, `"music"` in
    `map.json` (`map-json.md`). An adventure without its own brief or save-slot picture shows its polaroid's art,
    else its polaroid's look's (`atlas-json.md`). The developer menu's adventure commands (`hooks.md`:
    `game.goToNode`, `game.showNodes`, `game.rewardTier`, `game.unlockAdventure`, `game.lockAdventure`,
    `game.winAdventure`, `game.replayUnlocks`, `game.newMap`), and `game.fightBoss` follows the adventure's `bossNode`.
    Nothing removed, so 3.28 mods still load.
  - 3.30 (2027-01-01): atlases (`atlas-json.md`): an atlas's art may be `"game:table"` (a copy of the game's
    table) or none (a plain surface of our own); `"zoom": [nearest, farthest]`, how near and far its camera zooms
    (the mouse wheel zooms every atlas now, toward the pointer); `"parts"`, its own marker, hovered marker,
    padlock and Continue sign (pictures, still or animated; `"padlock": false` for none) and `"sparks": false`, a
    locked polaroid without a look's scene showing the padlock over its picture; a polaroid's `"scale"` (0.25
    to 4); a polaroid's pictures fitted into the polaroid whatever their size. Animated pictures
    (`mod-assets.md`, "Animated pictures"): a folder of frames `0.png` ... in `art/` or `assets/images/`, played
    in a loop, anywhere an atlas names a picture. **A polaroid that names no `look` is now empty** (its pictures,
    else a plain stand-in; the marker, padlock, sign, glow and sparks stay): before, it was drawn like the forest's,
    so a file that relied on that names `"look": "forest"` to keep it. An adventure without its own brief or
    save-slot picture no longer shows a game picture unless its polaroid names a look. Nothing removed, so 3.29 mods
    still load.
  - 3.31 (2027-01-01): maps (`map-json.md`): a map's own `scenery` (pictures still or animated, effects and
    sounds, placed, moving along paths, played again every few seconds, shown by chance or one of a `groups`,
    hidden until a quest shows them, with looks a quest switches to, and what a click does: a sound, a bounce, a
    picture played once, a counter in the guild's context with what happens at its count, an achievement, a
    `SceneryClickedEvent` for mod C#); spawnable pieces (`assets/scenario/<Name>/piece.json`); `roads` drawn by the
    game (`"plain"` ink or a picture tiled along each road, `"road": false` on a connection); `"plain": true`, a
    plain surface of our own with none of the base's art or scenery; `"zoom": [nearest, farthest]` as an atlas's
    (the mouse wheel zooms every map now, toward the pointer). A quest's own node markers and the mod's own comics,
    pictures only (`markers-and-comics.md`): `assets/scenario/<Name>/marker.json` (states, each a picture, still or
    animated, an `into` picture played first and a sound; the quest names it in `"visual"`) and
    `assets/scenario/<Name>/comic.json` (pages and the panels drawn over them one tap at a time). Map steps in quest
    JSON (`quest-json.md`, "Map steps"): `camera`, `scenery`, `spawn`, `effect`, `sound`, `shake`, `wait` and
    `comic`, what scenery and spawn steps change kept with the run. The `helper` step gives helpers that take
    functions, vectors or colours what they need (`CameraMoveToNode`, `AddFxToPosition`, `ShowComment`, ...).
    Effects play on the map (they used to need the fight's effect manager). A mod's quests are checked at load by
    the quest rules (`quest-json.md`, "Checks"): each problem is a warning in the content report, and check-content
    says the same as errors and warnings. Items and loot tables (`data-json.md`, "Checks"): one set of rules at load,
    in check-content and in Mod Studio; a broken item or table (a second table of an id, a hook that isn't there, a
    value of the wrong kind) is left out and reported instead of stopping the game; an item's icon and a dialog line's
    picture may be animated. A mod's own achievements (`data-json.md`, "Achievements"): `achievements/<id>.json`
    (`icon`, still or animated, `goal`, `hidden`), listed after the game's on its Achievements screen, earned by a
    scenery click, a quest step or C#, in the game only. Nothing removed, so 3.30 mods still load.
  - 3.32 (2027-01-01): battlefields (`board-json.md`): a battlefield's own `scenery` (the map's pieces, `map-json.md`,
    on a `layer`: `"ground"` under the units, `"units"` among them by height, `"front"` over everything; no
    `click`), `groups`, and `parallax` (its own pieces along the top and bottom edges, drifting as the camera moves,
    or `"none"`); every picture a board.json names (its background, a prop's or a thing's image, its pieces) found
    in its folder, then among the mod's pictures, and animated when it is a folder of frames (floor images stay
    still); props and pieces drawn among the units fade when a unit stands behind them, as the game's props do;
    each piece's random is its own, never the fight's. A content set's unsaved board.json builds (Mod Studio's
    drafts). Encounters (`encounter-json.md`): `"music"`, the track a fight starts with or `"none"` for silence; a
    camera's `"zooms": [nearest, widest]`, with or without its `bounds`; the `Scenery` and `SpawnPiece` steps (a
    battlefield's pieces shown, hidden, played or switched to a look, and pieces or pictures spawned at a named
    position, a unit or a point), in the fight's view only (headless they do nothing); an encounter's file and steps
    checked without a fight by one set of rules (`EncounterJsonLoader.Check`, `EncounterSteps`), an unsaved encounter
    with its unsaved battlefield too.
    Mods downloaded from a mod server (`mod-servers.md`): switched on only after the game shows what their C#
    can do; their precompiled `assemblies/*.dll` stay off unless the player allows DLLs from servers, so share C# as
    source in `scripts/`. Servers can sign their catalogs and revoke harmful versions; the game switches a revoked
    version off and offers the last good one. Nothing removed, so 3.31 mods still load.
  - 3.33 (2027-01-02): an atlas can replace the game's (`"replaces": "main"`, `atlas-json.md`); a run standing
    on a node a mod's replacement map lacks is set aside; a replaced map is checked with the adventures using
    it. Nothing removed, so 3.32 mods still load.
- `saveRenames` (`[{"from": "OldId", "to": "NewId"}]`) keeps old saves working after an update
  renames an id.
- Files go in **package** folders, one per kind (`units/`, `abilities/`, `quests/`,
  `encounters/`, `items/`, `loottables/`, `mapmodifiers/`, `assigners/`, `achievements/`, ...).
  A mod is a package itself (`MyMod/units/MyUnits.json`), or holds several (`MyMod/packages/trolls/units/...`,
  `MyMod/packages/trolls/abilities/...`), so one thing's content stays together. The game's own
  content is grouped the same way, in `Resources/packages/<region or family>/` (see the table
  below). The older layout, mirroring the game's `Resources` paths (`balance/abilitiesscript/...`),
  still loads.
- A new file adds content. A file with the same name in that kind (anywhere: the old layout,
  a package, any subfolder) replaces the game's; for a single file such as a quest assigner, the
  same path or the same name in `assigners/`. `name.patch.json` changes part of a
  file: objects merge by key, lists of objects merge by `id` or `name`, `"$remove"` drops
  entries, and `"$append"` adds to a list. A patch can change another mod's file the same way
  (named like that file); the mod must then depend on that mod, so the patch loads after it (a
  patch loading before the file it patches is dropped and reported as a conflict, with the
  dependency that fixes it).
- Later mods win over earlier ones, and every conflict is reported. The Mods menu's INSTALLED marks switched-on mods that
  change the same thing and says which wins and why ("X and Y both change the unit Gerald; Y wins because it loads after
  X"); a mod patching one it needs or loads after gets a softer line, as that is on purpose. The list comes from
  `ModClashes.Find` (plain inputs: the mods in load order and their files), which Mod Studio can show too.
- Saves record the mods they used. Removing a mod sets its run aside (not deleted) until the
  mod is back.

Full rules: `../content-checks.md` ("Mods folder").

## Copying and replacing the game's content

A mod takes the place of the game's own content by giving it the game's name:

| Content | To replace the game's |
|---|---|
| Atlas | an atlas of your own with `"replaces": "main"` (`atlas-json.md`) |
| Adventure | `adventures/<id>.json` with the game's id (`forest`, ...), or `<id>.patch.json` to change part of it |
| Map | `assets/scenario/<shipped map's name>/map.json` (`map-json.md`) |
| Quests, encounters, units (heroes and enemies), abilities | the same file name, or a `.patch.json` |
| Battlefields | `assets/templates/<the game's name>/board.json` |
| Items, loot tables and stores | a `.patch.json` of the game's file (`items/basicItems.patch.json`, `loottables/LootTables.patch.json`) with only what changes; another file of your own can't take a game id (the game's is kept) |
| Comics and node markers | `assets/scenario/<the game's name>/comic.json` or `marker.json` |
| Effects and projectiles | `variants/<the game's name>.json` (`variants.md`), or a folder of that name under `assets/` |
| Unit looks, sounds, pictures | a file or folder of the game's name under `assets/` (`mod-assets.md`) |

Mod Studio makes these: **Replaces the game's …** in the New windows, **Change the game's own** for heroes,
enemies and abilities, **Change a game item…** and **Change a game table…** on a mod's Adventures page, and
**Replace a game one…** for comics, markers and sounds.

Progress (wins, unlocks, achievements) belongs to the adventure's id, so replacing keeps it. Two mods replacing
one thing are told to the player in the Mods menu; the later one wins.

## Older mods

Mods made for the old DLL mod (`legends_Data/Mods/<pack>/` with `RLHeroes/`, `NewAbilities/`,
`Localization/`, `Portraits/`, `Sounds/`, ...) or for the prototype's BepInEx loader don't load as
they are: the game reads only folders with a `mod.json`, in today's formats, so an old folder left
in the mods folder is skipped and nothing loads twice. The archived mod kit imported them (LoKR Kit >
Import..., its `docs/using.md`, "Importing older mods"; Mod Studio has no import yet): a whole `Mods/` folder or a
single file; heroes, enemies, abilities, roster entries, text, icons, all six portraits, sounds and
reskins become a mod of today's files (and the kit's prefabs, a hero's roster entry and portraits on
its prefab), and the prototype Lab's projects its characters, abilities, encounters (their painted
floors, levels and weighted variants too) and adventures. Converting only KeyValues files:
`tools/kv-to-json.sh` (`ability-unit-json.md`).

## Content and where it is documented

Where the game keeps a thing's content (read it with `tools/content-parts.sh unit:OrcShaman`, or
the kit's "What Makes Up..." window): each region's quests, encounters and quest assigner in
`Resources/packages/<region>/`; each enemy family placed in one region, with the abilities only it
uses, in `packages/<region>/<family>/` (`mountain/trolls`, `wasteland/demons`, ...); families
several regions place in `packages/shared/<family>/` (orcs, fauna, treefolk, NPCs, props); the
arena's elites and props in `packages/arena/`; each hero with its own abilities in
`packages/heroes/<hero>/`. Abilities several of these use stay in `balance/abilitiesscript/` (common
attacks, traits, AI, achievements), and so do generic and global quests. Each package's own text
(its quests' lines, its abilities' names and descriptions) is in its `strings/` folder, every
language; shared text stays in `Resources/localization/`.

| Content | Folder in a mod (package kind, or old layout) | Docs | Check |
|---|---|---|---|
| Units (heroes, companions, enemies) | `units/` or `balance/unitdefinitions/` (heroes and companions: one file each) | `ability-unit-json.md`, `ability-unit-reference.md` | `--units Id` |
| Abilities, effects, traits, AI | `abilities/` or `balance/abilitiesscript/` | `ability-unit-json.md`, `ability-unit-reference.md` | `--added` |
| Unit stats formulas | `balance/unitstats/UnitStats.patch.json` | `ability-unit-json.md` | `--units` |
| Quests, dialogs, rewards | `quests/` or `balance/quests/` | `quest-json.md` | `--quests Id` |
| Fight scripts (cinematics, win and lose rules) | `encounters/` or `balance/encounters/` | `encounter-json.md` | `--encounters Id` |
| Battlefields (spawns, props, walkable hexes) | `assets/templates/<encounter>/board.json` | `board-json.md` | `--encounters Id` |
| Adventures | `adventures/<id>.json` (each adventure its own file; `adventures/<id>.patch.json` changes one of the game's), `assigners/` or `balance/questsassigners/` | `../content-checks.md` ("Adventures and the roster") | `--adventures Id` |
| Adventure maps (nodes, roads, art) | `assets/scenario/<Map>/map.json` | `map-json.md` | `--adventures Id` |
| Node markers and comics (pictures, still or animated) | `assets/scenario/<Name>/marker.json`, `assets/scenario/<Name>/comic.json` | `markers-and-comics.md` | `--mods` |
| Atlases (the adventure-picking screen: polaroids, unlocks, art, music) | `atlases/<id>.json`; `atlases/main.patch.json` adds polaroids to the game's; `"replaces": "main"` replaces it | `atlas-json.md` | `--mods` |
| Items, loot tables, map buffs, the balance config | `items/`, `loottables/`, `mapmodifiers/` or `balance/content/`; `balance/balanceconfig/` (items, loot tables and map buffs made as prefabs in the kit, AB20: `../../../archive/mod-kit/docs/using.md`) | `data-json.md` | `--items` |
| Hero roster, tavern recruits | `roster/<id>.json` (each hero its own file; `roster/<id>.patch.json` changes one of the game's; its `recruit` block makes it met in taverns and on the road, `quest-json.md`), the order in `balance/heroroster/HeroRoster.json` | `../content-checks.md` ("Adventures and the roster") | `--mods` |
| A mod's own achievements | `achievements/<id>.json` (one each) | `data-json.md` ("Achievements") | `--mods` |
| Upgrades, the game's achievements, arena | single files under `balance/` (patch them; the arena's fights: `ArenaDefinitions.patch.json` at the mod's root); achievements, the arena's modifiers and fights and the upgrades made as prefabs in the kit (AB20) | none yet: the shipped files are the reference | `--mods` |
| Text and translations | `strings/<language>.json` (or `packages/<package>/strings/`) | `../content-checks.md` ("Text") | `--strings` |
| New languages | `languages/<id>.json` | `../content-checks.md` ("New languages") | `--strings` |
| Portraits, icons, any sprite; sounds; rigs; sprite effects; projectiles | `assets/` | `mod-assets.md` | `--mods` |
| Particle effects from a file (simple settings up to every Unity particle module) | `particles/<name>.json` | `particles.md` | `--mods` |
| Variants: a game effect, projectile or unit view copied with a tint, scale, speed, images, sounds, particle multipliers | `variants/<name>.json` | `variants.md` | `--mods` |
| Particle effects, unit models, any prefab (Unity asset bundles) | `bundles/<platform>/` | `mod-bundles.md` | `--mods` |
| Shader effects on units and effects (glow, outline, dissolve, tint, flash) | `"shader"` in a unit definition, `fx.json` or `projectile.json` | `shader-presets.md` | `--mods` |
| New behaviour in C# (hooks, new reward or action types, game events) | `scripts/`, `assemblies/` | `mod-csharp.md`, `content-api.md` | `--mods` |
| Menu buttons, mod settings, HUD indicators, tooltip lines, hero panels, toasts and popups | `scripts/` (C#) or `ui/*.json` (no C#) | `hooks.md` | `--mods` |

A thing's files can be one folder: a package (`packages/<thing>/`) holds its data folders and also
its `strings/`, `assets/`, `scripts/`, `assemblies/` and `bundles/`, read as the mod's own are.
Art can go in folders named for what they hold instead of the game's bundle names: `art/`, `rig/`,
`sounds/`, `effects/`, `projectiles/`, `maps/` and `battlefields/` (`mod-assets.md`). A new
character can be:

```
Mods/my-mod/packages/my-knight/
  units/MyKnight.json
  strings/en.json
  art/Asst_MiniPortraitMyKnight.png
  rig/ExoSkeletonMyKnight_MetaDataAsset/rig.json
  sounds/DynamicSoundGroupMyKnightSounds.wav
  scripts/MyKnight.cs
```

No package may be named like one of those folders.

`content-api.md` and `ability-unit-reference.md` are generated from the game's code, so they
list exactly what exists.

## Checking a mod

`tools/check-content.sh` (details in `../content-checks.md`):

- `--mods DIR|default`: load the mods under DIR. Alone, it reports what they loaded, replaced,
  patched and added, and every file that failed.
- `--added`: check everything the mods add or replace, plus text and names.
- `--units`, `--encounters`, `--quests`, `--adventures`, `--items`: check specific content.
- `--strings`: missing English text, untranslated text, letters a font lacks.
- `--names`: likely typos in ids (`tools/name-allowlist.txt` lists accepted words).
- `tools/content-usage.sh --mods default`: the mod's content that nothing reaches.
- `tools/content-parts.sh unit:OrcShaman` (any `kind:id`): what makes up a piece of content, the
  game's or a mod's (`--mods default`): its file, its own abilities, the content it uses, its text
  keys, the assets it names and what uses it. A good start before copying something.

The exit code is 1 when anything has errors, so the check can run before every release.

When something goes wrong in the game itself, the game's own log has it: each session writes
`logs/game-<date>-<time>.log` in the game's folder (on Linux
`~/.config/unity3d/IronhideGameStudio/Legends Linux/logs/`; the last 10 kept). It starts with the
game's and content API's versions and the mods that loaded, with their versions, and marks each run
and fight. Players can make the whole report from the game: the options window's BUG REPORT button
(it is the pause menu too) opens Report a bug, which writes one zip, `reports/bug-report-<date>-<time>.zip`
in the same folder, with what happened in their words, the logs, the fight in progress and, as they tick
them, the mods and their errors, a screenshot, the save and the mods' own files. That is the file to ask
for; its Send button also puts it on the LoKR modding report server, and
nothing is sent until it is pressed.

To try a mod in the real game, start it in developer mode (`-dev` on the command line; on Linux
`tools/play-linux.sh -dev`): a line along the top counts your mods' problems, F8 lists them (each
named by its mod), F7 opens the debug console (Escape closes either), and F5 reloads the mods after you change their files,
without a restart. A mod's C# loads again too, but its old copy stays in memory until the game
restarts.

Sent from Mod Studio (or, before it was archived, by the kit's **Send to game on save**), a change shows
in the running game by itself (live reload, any mode): the game reloads it within a second and says so
along the bottom of the screen. At the title screen the mods
are read as a new start reads them; on the map the run goes on, its heroes with their new stats
(their health as the run left it); in a fight the fight starts again with the change (text alone shows as
it is next drawn), and in the arena its party takes the change too. Quests, maps, adventures, atlases and quest assigners a run already holds change from the next run (started
from the atlas or from Mod Studio). With no run going on, at the atlas, they are read again at once, your progress
kept, and the atlas is drawn again where it is, on the same page, once no reveal or window shows over it. F5
does the same for files you edit by hand.

## Limits today

- **New maps and battlefields** in JSON build on a shipped one's art pieces: a map's art can be one
  new image, and a battlefield keeps its base's art and props. A new background or animated scenery
  is a prefab in an asset bundle (`mod-bundles.md`), built with Unity until the mod tools project
  (R) makes that easy.
- **Unit models and other prefabs** need Unity asset bundles (`mod-bundles.md`). Particle effects don't
  (`particles.md`), nor do changed copies of the game's effects, projectiles and unit views (`variants.md`).
- **The game's screens** (menus, settings, map, fight HUD) can be changed from C# by hand. An API
  for adding buttons, options and panels is planned (Q).
- **Deeper rule changes** (party sizes, core combat rules) need method patching; supported Harmony
  patching is planned (D4).
- **Fixed by the screens:** a party of three in the hero room and a team of four on the map.
- Mod C# runs with the game's full access (no sandbox), as in most single-player modding.
