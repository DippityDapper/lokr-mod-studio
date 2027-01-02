# Quests in JSON (with C# hooks)

Map quests can be defined as JSON under each region's package, `Resources/packages/<adventure>/quests/*.json`
(generic and global ones in `Resources/balance/quests/`; a mod's in `quests/` or the old `balance/quests/`) (one quest
or an array of quests per file; mods add or patch them through the content file system like any
other content). JSON holds the data; behaviour JSON can't express is a named C# hook.

Every quest is defined this way: 365 files, converted from the game's Lua by
`tools/archive/luaconv/convert_quests.py`, then the Lua was removed (K7, 2026-10-18).
`QuestJsonEquivalenceTests` proved each one equal to its Lua, one test per quest, before the Lua
went. The goldens prove them in play. It was retired with the Lua in K7 (2026-10-18), after its last run passed; it is kept in `backups/k7-retired-equivalence-tests`, and the original Lua in `backups/pre-k7-scripts-and-lua-2026-10-17.tar.zst`.

## Loading

- `QuestJsonLoader` builds every quest file in load order. A later file with an existing quest's
  `id` replaces it (logged); a quest cloning another waits until that one is built.
- A mod's `quests/<file>.patch.json` merges into the game's file of that name (objects by key, a
  dialog's nodes, a result list or a cinematic's steps replaced whole); the patch of a file of
  several quests is an array of entries by id (`[{"id": "BuriedLootMountains", ...}]`).
- Each quest starts from the game's quest defaults (`Helper.QuestDefinition()`), or from a clone
  of `"cloneOf": "<id>"`. Then its fields apply in file order. `"$comment"` is ignored.
- Hooks are public static methods of `[ContentHooks]` static classes in any loaded assembly, named
  `"ClassName.MethodName"`. The base game's hooks live in the `Ironhide.Legends.Content` assembly
  (`Assets/Scripts/Ironhide.Legends.Content/Quests/<Adventure>/<Quest>.cs`). A missing hook, or one
  with the wrong signature, fails the load with its name.
- Hooks use `ContentApi` via `using static`, so they read like the Lua they came from. It
  provides:
  - `Map` (cinematicMapHelper) and `Config(path)`;
  - `Text(kind, id, en)`, `Quest(id)` and `Dialog(key)` (the quest's own dialog);
  - `Challenge(description)`, `Instant(action)`, `PriorityAndSlots` and `Truthy`.

## Quest fields

| Field | Value |
|---|---|
| `id`, `visual`, `kindFlag`, `localizationIdOverride` | string (`visual`: one of the game's markers, or the mod's own, `markers-and-comics.md`) |
| `encounters`, `tags` | array of strings |
| `revealDistance`, `revealDistanceIntermediate`, `maxInstancesInGame`, `maxInstancesInAdventure` | number |
| `canHaveInterrupt`, `manualVisualState`, `startRevealed`, `autoResolve`, `skipOnResolveSleep`, `skipEnterCombatCinematic`, `useNewMapLogic`, `canAbandonCombat`, `consumesDay`, `canReenter` | true/false |
| `isBlocked`, `shouldRun`, `autoRevealWhenClose` | true/false, or `{"hook": name}`: `(MapQuestStatus) -> bool` |
| `interruptByChance`, `interruptFixed` | `{"priority": p, "slots": s}`, or `{"hook": name}`: `() -> PriorityAndSlots` |
| `init`, `added` | `{"hook": name}` |
| `events` | `{name: {"priority": n or {"custom": "eventPriorities...."}, "hook": name}}`: map logic handlers (`quest.AddEvent` in Lua), hook `(AbilityContext context) -> void` |
| `results` | `{name: reward list}` |
| `dialogs` | `{key: {"id": dialogId, "nodes": [node, ...]}}`; `showDialog` steps and `Dialog(key)` refer to them by key |
| `cinematics` | `{name: [step, ...]}` (`onReach`, `onWinCombat`, `onLeaveCombat`, ...) |

## Rewards

A reward list is an array of `{"type": ..., field: value, ...}`, exactly the Lua reward tables;
the game's own reward parser reads them. It can also be `{"hook": name}`:
`(Dictionary params) -> List<Dictionary<string, object>>`. Field values are evaluated in file
order when the game asks for the rewards. A value is:

- a literal: number, string, true/false or array;
- `{"config": "rewards.starXp.mid"}`, with an optional `"scale": 0.5`;
- `{"param": "complex"}`, a reward parameter. Like Lua's `params.complex`, it throws when the
  parameter isn't given;
- `{"choose": [{"when": value, "then": value}, ...], "else": value}`, Lua's `a and b or c`,
  judged by Lua truthiness;
- `{"lazy": value}`, a function evaluated when read (loot `quantity`);
- `{"negate": value}`;
- `{"party": true}`, `{"randomHeroes": n}` or `{"heroByTag": tag}`;
- `{"lootFromTable": [{field: value, ...}, ...]}`;
- `{"hook": name}`: `(Dictionary params) -> object`.

## Cinematic steps

- `{"showRewards": {"title": key, "results": name, "params": params}}`. The params are
  `{name: value}`, where a value is a literal, `{"config": path}` or
  `{"partyStarsAtLeast": value}`. The params can also be `{"hook": name}`.
- `{"showDialog": key}`.
- `{"setNodeVisualState": state}`.
- `{"setEncounters": [ids]}` or `{"setEncounters": "quest"}`.
- `{"helper": method, "args": [arguments]}`, any `CinematicMapHelper` method that returns a step. An argument is a
  number, a string, true/false, `[x, y]` or `[x, y, z]` (a `Vector2` or `Vector3`) or `[r, g, b]` or `[r, g, b, a]`
  (a `Color`, 0 to 1). Where the method takes a function (`Func<string>`, `Func<float>`, `Func<Vector3>`, ...), it
  gets one that gives the argument (content API 3.31; before, those helpers failed): `{"helper": "CameraMoveToNode",
  "args": ["camp", 1.5]}`, `{"helper": "AddFxToPosition", "args": ["sparkle", [-12, 1, 0]]}`.
  A store of data is one (AB20): `{"helper": "ShowStoreOfTable", "args": ["myStoreTable", 10]}`
  opens a store offering what the loot table `myStoreTable` gives, each item at its `baseCost`,
  drawn once and kept for the quest; a new draw costs 10 gold (-1: none). The game's own stores
  are written in C# (`WanderingSalesman.Step1`, ...); the buff stores open with
  `{"helper": "ShowBuffStore", "args": ["damage"]}` (or `"armor"`, `"health"`).
- `{"do": [actions]}`, run as an instant step.
- `{"instant": name}`: `(MapQuestDefinition) -> void`.
- `{"hook": name}`: `(MapQuestDefinition) -> CinematicItem`.

The map steps below act on the map.

A step that throws is logged (`Cinematic <name>: a step failed and was skipped`) and the steps after
it run, so the map and the fight never wait on it (since AB10). The `GoToNextAdventure` helper (a
quest leaving for the next adventure, after a fight or on arrival) ends the map there; the game's
own adventures are won by their boss fight's victory screen instead (`GoToVictoryScreen`).

## Map steps

Content API 3.31. These steps move the map's camera, change its scenery, spawn things on it, and play effects,
sounds and comics. Headless runs (the goldens, replays, Play headless) play them as the map would, in the same time,
but show nothing.

| Step | What it does |
|---|---|
| `{"camera": {"node": "camp", "zoom": 4.5, "time": 1.2}}` | Moves the camera to a node over `time` seconds (default 1). `zoom` is how much of the map shows, as a view height in map units, or `"in"` / `"out"` (a step closer or farther, as the game's own zoom steps). The map's zoom range keeps it in (`map.json` `"zoom"`). Without `node` the camera stays where it is; without `zoom` it keeps its zoom. |
| `{"scenery": "ghost", "do": "show"}` | Shows, hides or replays a piece of the map's scenery (`map.json` `"scenery"`, by its `id`) or a piece a spawn step made (by its id). `"do"` is `show`, `hide`, `play` (from its start) or `state`, with `"state": "angry"` (one of the piece's `states`). |
| `{"spawn": "MyCart", "node": "camp", "offset": [0.5, 0], "id": "cart1"}` | Puts a piece on a node: a `piece.json` folder (`map-json.md`), else a picture (still or animated, `mod-assets.md`). `node` is the current quest's node when left out; `id` names it for later scenery steps (default: its name; spawning again with the same id moves it). |
| `{"effect": "sparkle", "node": "camp", "offset": [0, 0.5]}` | Plays an effect at a node: the mod's (an `fx.json` folder, `particles/<name>.json` or a variant), else the game's. `node` is the current quest's node when left out. |
| `{"sound": "bell"}` | Plays a sound: the mod's (`assets/sounds/`), else the game's sound of that name. |
| `{"shake": 0.5}` | Shakes the camera for this many seconds. |
| `{"wait": 1}` | Waits this many seconds. |
| `{"comic": "MyIntro"}` | Shows a comic (`markers-and-comics.md`: the mod's `comic.json` folder, or one of the game's comics) and waits until it is read. The `ShowComic` helper shows the same comics. |

What the scenery and spawn steps change stays with the run: it is kept in the guild's context
(`scenery.<map>.<id>`), saved with the run, and shown again when the map loads, in later visits and after a save.
Effects, sounds, shakes, camera moves and comics are only shown, not kept.

A step's JSON is checked as the quest loads: an unknown key, a `zoom` that isn't a view height, `"in"` or `"out"`,
a scenery step without its `"do"`, an `offset` that isn't `[x, y]`, ... fails the quest's load, naming the step. The
names a step gives (a node, a piece, a picture, an effect, a comic) are looked for when it plays; one that isn't
there is a warning in the content report, and the quest goes on. Mod Studio checks a step with
`JsonContext.StepProblem(step)` and plays one on the running game with `JsonContext.PlayOnMap(step, done)`.

## Actions

Actions are state changes, run in order. They are used by `{"do": [...]}` steps and by dialog
`onEnter`/`onChoose`/`onAfter`.

- `{"guildInt"|"questInt": key, "add": n}`, `"set": n` or `"copyFrom": key`. These change the
  guild's context or the current quest's context.
- `{"guildObject"|"questObject": key, "set": literal}`.
- `{"rememberChallengeHero": "success"|"failure"}`, which sets `data.hero` from the dice
  challenge.
- `{"copyNodeData": key}`, which copies the key from the node's data to the dialog's data.
- `{"setEncounters": "quest"}` or `{"setEncounters": [ids]}`, which sets the fights the current
  quest starts once its cinematic ends, as the step of that name does: a reply that chooses to
  fight (`"onChoose": {"do": [{"setEncounters": "quest"}]}`), where the shipped quests use a C#
  hook. Added 2026-11-08 (the kit's Example quest, then called its minimal quest).

## Fights over several rooms

A quest's fight is the encounters its `setEncounters` names, in order (`"quest"`: its own
`encounters`). With one, it is one battlefield. With several, they are rooms, fought one after the
other on one board (2026-11-16; the game has done this all along, but no
shipped quest uses it: the shipped quests listing several encounters pick one of them in C#):

- Each room's battlefield is laid beside the one before, its art and its hexes to the right of
  them. The first room's fight starts as any fight does, the party on its hero spawns.
- Once a room is won, its `OnEnd` plays, then the next room starts: its spawns, its script (the
  encounter's own file, else the default one) and its `OnStart`. The party keeps its health, and
  dead heroes come back as after any won fight.
- A room's end must not leave the fight. `ShowFightResume`, `ShowDefeated`, `ExitToMap`,
  `ExitToNextQuest` and `GoToVictoryScreen` in a room's `OnEnd` end the whole fight there, as
  every shipped encounter's end does (it shows the fight's resume): the fight leaves right after that
  end, and the game logs a warning naming the room. End the rooms before the last
  with `ShowMoveForwardButton`, as the game's default script does: the player presses it to move
  on. The last room's end is the fight's.
- The party stays where the room before left it. A later room's `OnStart` walks it in first:
  `{"MoveTeamToTarget": [{"GetHeroTeam": []}, {"GetHeroTeamSpawnPositions": []}, true]}` (to
  the room's hero spawns, running). Without it, the room's units come to the party.
- Rooms join only where their walkable hexes meet: the right side of one room's board and the
  left side of the next. A room whose walkable hexes are closed in (the kit's Example battlefield)
  leaves the party and the next room's units unable to reach each other.
- A room is won when its rules say so, or by a step (`WinFight`) or the kit's fight panel. Its
  enemies still standing then die with it, before the next room starts, so none of them fights on
  there (2026-11-16).
- Once the last room is won, the quest's `onWinCombat` plays, as for any fight. A room lost is
  the fight lost.

In the kit, a quest's inspector lists its fights with their rooms and checks them, and the Example
quest over two rooms is a working one (`archive/mod-kit/docs/using.md` in the workspace).

## Dialog nodes

Dialog nodes have the same fields as Lua nodes. They are built by the game's own dialog builder
(`IDialogFields`), so structure, types and defaults match. These fields take values instead of
lambdas:

- **text, mapText, narrator, who, icon, anim:**
  - a string;
  - `{"loc": "D"|"R"|"N", "id": n, "en": text}` (localized, like `__D(n, text)`);
  - or `{"hook": name}`.
- **Translating:** English players see `en`. Other languages look the line up by the key
  `<quest>.<n>` (the quest's `localizationIdOverride` or id, lower case, then the number), in the
  game's `QUEST_<language>` tables and a mod's `strings/<language>.json`, and show `en` when no
  table has it. A mod quest that replaces a game quest of its id shares the game's keys: give a line
  whose English differs from the game's line of that number a number the game doesn't use, or
  another language shows the game's line. The kit's importer does this for old mods' Lua.
- **condition, enabled:** true/false, `{"challenge": result}` or `{"hook": name}`. The dialog
  goes on to the first next line whose condition passes; when none does, it ends there (logged as
  a warning), where it used to throw.
- **onEnter, onChoose, onAfter:** an action, `{"do": [actions]}` or `{"hook": name}`:
  `(Dialog, DialogNode) -> void`.
- **rewards:** `{"results": name}`.
- **rewardsParams:** `{name: value}`. A value can be anything a `showRewards` param can be, plus
  `{"data": key}` (the dialog's data, as Lua's `d.data.key`) and `{"nodeTag": tag}`.
- **requirements** (in `challenge`): a tag, `{"any": [tags]}`, `{"all": [tags]}` or true. A dice
  challenge is greyed while no hero of the party has what it asks (a hero's tags and challenge skills:
  `ability-unit-json.md`, "Characters"), as in the game, so give it another way on beside it.
- **No line leaves the player stuck** (since 2026-12-28, fix22; `Dialog.WayOn`): when every reply of a
  line is greyed (a dice challenge no hero qualifies for, an item or gold the party lacks, an `enabled`
  hook), a dice challenge among them is rolled by the whole party instead, one plain die each (three
  faces of six succeed, no glorious or doom dice), its `success` and `failure` lines playing on; with no
  dice challenge the line gets the game's Leave reply (`BUTTON_LEAVE`), which ends the dialog. Either
  way developer mode's list (F8) shows an error under `[dialogs]` naming the quest, its dialog and line,
  the replies and the tags the challenge asks for.
- **item:** a string. **amount:** a number.
- **children:** nodes.
- **recruits:** `{"draw": n, "level": l}`, the hero roster's recruits listed after the node's own
  (below, "Recruits from the hero roster").
- **id, jumpTo, inheritFrom:** a node's `id` names it; `jumpTo` (go on to that node instead of
  children of its own) and `inheritFrom` (take that node's children) name an id of the same
  dialog, as each dialog finds only its own nodes (an id only another dialog has fails the dialog
  with "cant find node"). Give each node of a dialog its own id: when two share one, jumps to it
  go to the first (logged as a warning), and the second's own nodes can still be jumped to
  (AB10g; they used to be left out, failing the dialog). The kit's quest checks name both.

## Recruits from the hero roster

A hero whose roster entry (`roster/<id>.json`, `../content-checks.md`) has a `"recruit"` block is
met where the game draws a companion to recruit, beside the game's own heroes
(2026-11-16):

- the taverns `TavernNew`, `SilveroakTavern` and `WastelandTavern` ("Ask for recruits.": three
  drawn to talk to);
- on the road: `SecondWind` and its clones `SecondWind2` and `SecondWind3` (the wounded hero),
  `LonesomeCamperEmergent` and the horns `HornItemEphemeral` and `GreaterHornItemEphemeral` (one
  drawn);
- any quest whose dialog lists the roster's recruits (below), a mod's own tavern too.

The block, every field optional:

| Field | Value |
|---|---|
| `gold`, `gems` | what the party pays when the hero joins (unset 0); its reply is greyed while the party has less. Gold shows beside the reply as the game's costs do; gems are written after it. |
| `weight` | how likely it is drawn beside the others, each of the game's heroes 1 (unset 1; 0: never) |
| `requiresTag` | a tag a hero of the party must have (unset: none) |
| `unlockAchievement` | an achievement the player must have won (unset: none) |
| `quests` | the quest ids it is met in (unset or empty: every quest that draws recruits) |
| `unit` | the unit that joins at level 1 (unset: the unit of the hero's id, else the first rank of its unique id); a quest whose recruits join at level 2 takes its next rank (`nextLevelArchetype`) |

```json
{
	"id": "BogRanger",
	"recruit": {
		"gold": 20,
		"requiresTag": "Knight"
	}
}
```

It isn't met while its hero is in the party. Its lines are text keys of the mod's
`strings/<language>.json`: `RECRUIT_<id>_TALK` (the reply talking to it in a tavern, the game's
"Talk to the knight."), `RECRUIT_<id>_TEXT` (what it says, or how the party finds it on the road) and
`RECRUIT_<id>_JOIN` (the reply recruiting it, "Recruit her."). Without them the game shows plain
ones with its name (`RECRUIT_TALK`, `RECRUIT_TEXT`, `RECRUIT_JOIN` in its own tables; and
`RECRUIT_OTHERS` "Look for other recruits.", `RECRUIT_LEAVE` "Keep going.", `RECRUIT_COST_GEMS`).
Once it is recruited the dialog closes, the team screen opens with it, and when it joins the cost is
paid and the quest's `recruited` is set to 1, as the game's taverns do (it hides their "Ask for
recruits.").

A block on a game hero's entry (`roster/<id>.patch.json`, `{"recruit": {...}}`) replaces the game's
quests' own branch of that hero with the block's: its cost, weight, gates and lines (with
`"weight": 0` the game's quests no longer offer it at all). The game's heroes have no block, so with
no mod the game draws exactly as it always has.

**A dialog listing the recruits.** A dialog node's `"recruits": {"draw": n, "level": l}` (unset 1
each) makes the game add a branch for each hero with a recruit offer, shown while that offer is
drawn for the dialog:

- under a line (`"type": "Dialog"`), a reply talking to the hero, before the line's last reply
  (its way out, as the game's taverns end theirs with "Not right now."). The reply leads to the
  hero's words, then a reply recruiting it and one going back to the line (by its `id`; without one
  that reply ends the dialog);
- under a reply, a line with the hero's words after the reply's own lines, with a reply recruiting
  it and one going on.

The node draws `n` of the offers met in the quest when it is reached, unless the quest's own hooks
drew them already. The game's recruit quests draw their own heroes and the offers together in their
hooks: `Map.DrawRecruits(d, own, 3)` and `Map.DrawRecruit(d, own)` in place of `RandomItemN` and
`RandomItem`, and `Map.HasRecruitOffer(id)` leaves out a game hero whose block replaces it. The hero
recruited joins at level `l` once the dialog closes. A node that also jumps elsewhere (`jumpTo`)
shows none of them.

## Checks

The game checks a quest's JSON by one set of rules (`QuestRules`, `Model/Metagame/QuestRules.cs`), on plain
input, so three places say the same words: the content report at load (a warning for each problem of a quest a
mod brings or changes, named `<mod>: quests/<file>: <where>: <what>`; a game quest a mod patches is reported
only for what the patch brings), check-content's quest check (`../content-checks.md`: an error for what stops
the quest working, else a warning) and Mod Studio's quest screen. Where is a dialog's node path
(`dialog theDialog: line 1 > reply 2`), a cinematic's step (`cinematic onReach, step 2`) or a reward list's
reward (`results success, reward 1`).

| Rule | Stops it working |
|---|---|
| no `onReach` cinematic (right for a global or helper quest only) | no |
| a `showDialog` naming no dialog of the quest | yes (the load fails) |
| a reply's `rewards` naming no reward list | yes |
| a `showRewards` naming no reward list (the step fails and is skipped; the game's own quests do it 120 times, after leaving a fight) | no |
| a `jumpTo` or `inheritFrom` naming no node of its own dialog | yes (the load fails) |
| two nodes of a dialog with one `id` (a jump goes to the first) | no |
| a reward type the game's reward parser doesn't read (a mod's `[ResultType]` is known) | yes |
| a custom reply subtype no builder makes (a mod's `[DialogNodeType]` is known) | yes (the load fails) |
| `recruits` that aren't `{"draw": n, "level": l}` | yes (the load fails) |
| `recruits` on a node that jumps (never shown) | no |
| a C# hook the game and the mods don't have | yes (the load fails) |
| an encounter with no battlefield (in `encounters` or a `setEncounters`; check-content and Mod Studio only) | yes |
| a fight started (`setEncounters "quest"`) while the quest lists no `encounters` | yes |
| a dialog opening on a line with no `icon` (the quest book's left page is blank) | no |

A quest cloning another (`cloneOf`) is checked for what it states itself. `QuestJsonLoader.Check(quest)` builds
one quest with the game's own builder, as the load does but keeping nothing (the quests it clones from built
first from the content's files): `null` when it builds, else the load's own words. Every shipped quest passes
both (`QuestRulesTests`).

## Made in Mod Studio

Mod Studio's **Adventures** page (on a mod's page) makes quests and changes the game's on its quest screen (tutorial
63 in Mod Studio's docs): the quest's JSON is kept as this document describes, every field it doesn't show kept as it
is; a quest of the mod's own is `quests/<id>.json`, a change to one of the game's is `quests/<file>.patch.json` holding
only what differs. Its checks are `QuestRules` and `QuestJsonLoader.Check` above, and its Play it headless is the game's
run code, as check-content's quest check plays a quest.

## Example

`balance/quests/forest/FollowedByOrcs.json` (abridged):

```json
{
	"id": "FollowedByOrcs",
	"encounters": ["combat_orcFollowedAmbush"],
	"tags": ["LINKED"],
	"results": {
		"success": [
			{"type": "giveXP", "amount": {"config": "rewards.starXp.mid"}},
			{"type": "checkInjuries"}
		]
	},
	"interruptFixed": {"hook": "FollowedByOrcs.InterruptFixed1"},
	"cinematics": {
		"onReach": [{"setEncounters": ["combat_orcFollowedAmbush"]}],
		"onWinCombat": [{"showRewards": {"title": "MAP_RESULT_TITLE_VICTORY", "results": "success"}}]
	}
}
```

Its C# hook:

```csharp
[ContentHooks]
public static class FollowedByOrcs
{
	/// <summary>The quest's interruptFixed.</summary>
	public static EmergentEventManager.PriorityAndSlots InterruptFixed1()
	{
		return PriorityAndSlots(((Map.Guild().context.GetInt("linked.attackedOrcFarm") == 1) ? 3 : 0), 5);
	}
}
```

## Converter (`tools/archive/luaconv/`)

```
tools/archive/luaconv/convert_quests.py <lua files or folders> --json DIR --cs DIR --namespace NS [--dry-run]
```

The converter:
- writes one JSON file per quest file, plus one C# hook class when the quest needs hooks;
- refuses whole files it can't convert, naming why;
- prints notes for anything that needs a look.

Lua semantics are kept on purpose, so converted content behaves exactly like the original. That
includes the following:
- `/` is float division;
- a missing `params.x` or `d.data.x` throws;
- `dice` and the map helper's random draws stay where Lua made them;
- MoonSharp's case-insensitive member lookup (`cinematicMapHelper.challenge`) maps to the real
  method;
- an undefined Lua global is `null`.

Base-game quirks this kept as they are:
- **GhostTown:** its `onReach` passes the undefined global `theDialog` (nil) to
  `ShowDialogInstance` when `linked.zombieTownQuest` is 1.
