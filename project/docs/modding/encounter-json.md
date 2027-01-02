# Encounters in JSON

An encounter is one JSON file under its region's package, `Resources/packages/<adventure>/encounters/<encounter>.json`
(arena, dev and test ones in `Resources/balance/encounters/`; a mod's in `encounters/` or the old `balance/encounters/`),
named after the encounter (`combat_swampInvaders.json`); mods add or patch these files through the
content file system like any other content. The file says which battlefield the fight plays on
(and which variant, and any extra units), what ends it (rules), and its script (cutscenes, event
handlers and `init`). The battlefield itself, with its board, props and starting units, is a
template prefab, or a mod's `board.json` (`board-json.md`).

Cutscenes are JSON step lists, not C#. Every encounter is
defined this way: 259 files, converted from the Lua by `tools/archive/luaconv/convert_encounters.py`.
`EncounterJsonEquivalenceTests` proved them equal to the Lua before it was removed (K7,
2026-10-18), and the goldens prove them in play (see Proof below).

## Loading

- `EncounterHelper.LoadEncounterLogic` uses the JSON file with the encounter's name, otherwise the
  fallback (`MissingEncounter`, or `ArenaDefaultEncounter` in the arena).
- It creates a fresh `CinematicHelper` and `AbilitiesHelper` for each encounter, as the Lua
  loader did. `__C` text is localized for the encounter's name.
- `EncounterJsonLoader` reads the file and `CinematicJson` binds it.

```json
{
	"id": "combat_swampInvaders",
	"battlefield": "combat_swampInvaders",
	"spawns": [],
	"init": {"InstantiateDynamicSoundGroup": "DynamicSoundGroupHUDMusicForestFightInside"},
	"rules": ["sideWipedOut"],
	"cinematics": {
		"OnStart": [ step, ... ],
		"OnEnd": [ ... ],
		"OnLose": [ ... ]
	}
}
```

Every field is optional. `music` (content API 3.32) is described under Camera and music. `scripts` is described under C# scripts below. `battlefield`, `variant` and `spawns` are described under Battlefield
below, `enemyGroups` and `wakeRange` under Exploration, `camera` and the fight's music under Camera
and music, `dialogs` under Dialogs in the fight. `init` is one call or an array of calls, run when
the encounter starts, before its fight starts its music; a call there that is a step played on its
own (`PlayMusic`, `StopPlayListMusic`) plays at once, and one needing a cinematic (a move, a
comment) is logged and left out. `rules` (optional, see
Rules below) says what ends the fight, and `events` (optional, see Events below) adds steps for
things that happen in it. `cinematics` maps each
name to its steps; the game plays `OnStart`, `OnEnd`, `OnLose`, `OnEndTurn<n>` and any names that
abilities or other cinematics trigger.

Without `OnStart` or `OnEnd` the default script's play. A room before the last is then left with the arrow
(`ShowMoveForwardButton`); the last room, without an `OnEnd` of its own, ends as the game's fights do, with
the victory banner and its arrow (`ShowFightResume`). An `OnEnd` of your own plays as written: end a fight's
last room with `ShowFightResume` (or `GoToVictoryScreen` for an adventure's boss).

## Battlefield

- `battlefield` is the template the fight plays on, by name. Without it, it's the template named
  like the encounter, as every shipped encounter has it. Any number of encounters can share a
  battlefield, each with its own script, rules and spawns. A room goes by the encounter's name
  when it plays another battlefield, so its script and dialogs load under the encounter's name
  (`EncounterFile`). A quest can fight several encounters as rooms, one after the other: then a
  room's `OnEnd` must not leave the fight, and a later room's `OnStart` walks the party in
  (`quest-json.md`, Fights over several rooms).
- `variant` chooses which of the battlefield's variants plays, instead of the game's random pick.
  It is a name (`"variant": "night"`) or weights (`"variant": {"weights": {"day": 3, "night": 1}}`,
  one more draw from the fight's random). Shipped battlefields have one variant each; their variety
  comes from chance spawns. A mod's `board.json` can have several.
- `spawns` adds units to the battlefield's own when the room's fight starts, before its start
  cinematic: `{"unit": id, "position": name or [x, y], "side": "BadSide", "role": id, "control":
  "AI"}`. `position` is a named position of the battlefield (its `CinematicData`) or a point of
  the room (as `board.json` places spawns); the unit takes the free hex nearest it. `side` is
  `BadSide` (default), `GoodSide` or `OwnSide`. `role` names it for steps, rules and events (see
  Roles). `control` is `AI` (default), `Player` or `Passive` (it skips its turns). `loadout`
  changes its kit (below). `flipped` (`true` or `false`) says which way it faces; without it, the
  bad sides face left. How a spawn takes part in the fight (decorative, waves, held, groups) is
  below, under Spawns in the fight.
- A **loadout** changes a unit's kit: `{"defaultAttack": id, "abilities": [ids], "traits": [ids],
  "slots": {"1": id}, "addTraits": [ids], "removeTraits": [ids]}`, every field optional.
  `abilities` and `traits` replace the lists; `slots` replaces single keys (slot 1 is key 2 in the
  skill bar, after the default attack at key 1; `null` clears a key and the ones after move up).
  Usable abilities go on keys, passive ones in the traits; a trait brings its passive modifiers.

## Spawns in the fight

A spawn arrives when the fight starts unless it says otherwise, and fights on its side. These
fields change that (`EncounterSpawn`, `EncounterArrivals`):

- `"decorative": true` makes a unit that stands out of the fight, as a battlefield's cinematic
  units do: a villager, a prisoner, a statue that breathes. It stands on the cinematic side, can't
  be targeted, stays out of the turn order, and never counts for winning or losing. It takes no
  `side` or `control`. Steps still find it by its role, and `{"FromCinematicToUnit": [role,
  "BadSide"]}` brings it into the fight.
- `"round": n` makes it a **wave**: it arrives when round `n` starts (`1`, the default, is the
  start). When the enemies are all gone before a wave of enemies arrives, that wave comes at once
  instead, so a fight with enemies still to come isn't won early. Waves of allies wait for their
  round.
- `"held": true` makes it wait for a step: it arrives only when `{"SpawnUnits": role}` names its
  role, so a held spawn needs a `role`. It can't have a `round` too.
- A spawn still to come (a wave, or held) has its role **absent** until it arrives, so steps
  naming it are skipped, as for any absent role (Roles below). `SpawnUnits` is the exception: it
  brings them. It also brings a wave before its round.
- **Spawn groups**: an item of `spawns` holding spawns of its own is a group, `{"group": name,
  "weight": w, "spawns": [spawns]}`. Each fight takes one of the encounter's groups, picked by
  weight (one more draw from the fight's random; `weight` is 1 by default, and 0 never), and the
  other groups' spawns stay out, their roles absent. Spawns outside groups always come. A group
  without a `group` name is called `group n` by its place. A group holds spawns, not groups.

```json
"spawns": [
	{"unit": "MinionRanger", "position": "villagePos", "role": "villager", "decorative": true},
	{"group": "orcs", "weight": 3, "spawns": [{"unit": "OrcWarrior", "position": "enemy01"}, {"unit": "OrcWarrior", "position": "enemy02"}]},
	{"group": "goblins", "spawns": [{"unit": "Goblin", "position": "enemy01"}]},
	{"unit": "OrcShaman", "position": "cameraPos02", "role": "wave2", "round": 3},
	{"unit": "OrcChampion", "position": "exitPos", "role": "boss", "held": true}
],
"events": [{"on": "healthBelow", "role": "wave2", "fraction": 0.5, "once": true, "steps": [{"SpawnUnits": "boss"}]}]
```

Three fights in four meet orcs and one in four a goblin; a villager watches; a shaman joins in
round 3 (or as soon as the first enemies are all gone), and the boss comes once the shaman is
hurt.

```json
{
	"id": "combat_ambushAtTheSwamp",
	"battlefield": "combat_swampInvaders",
	"spawns": [{"unit": "OrcChampion", "position": "cameraPos02", "role": "boss"}],
	"rules": ["sideWipedOut", {"defeat": "boss"}],
	"events": [{"on": "healthBelow", "role": "boss", "fraction": 0.5, "once": true, "steps": [{"RefillUnits": "boss"}]}]
}
```

## Exploration

An encounter's **enemy groups** stand asleep while the party explores: their units are on the
board from the start, out of the turn order, so only the party (and anything else awake) takes
turns and moves freely. A group wakes, all its units at once, when:

- a party member comes within one of its units' **wake range** (hexes: the spawn's `wakeRange`,
  else the encounter's, 4 unless it says; `0` never wakes it by nearness), looked at on every hex
  a walking unit enters and whenever the fight settles (a teleport, a spawn, the start);
- a party member steps on a hex of its **area**, as it walks;
- one of its units is **hit** (it takes damage, from anyone);
- a step names it: `{"WakeGroup": "camp"}` (a name the encounter hasn't is logged).

Waking, its units join the turn order where their initiative puts them (their portraits join the
initiative bar) and its `woke` steps play, between actions, as an event handler's do (listed as
`woke camp` in `Stage.Encounter.ScriptEvents.Fired`). While a group sleeps its units still count
for `sideWipedOut`, so the fight is won only once every group is cleared, asleep or woken; it is
lost as usual. Other rules (`surviveRounds`, `defeat`, `reach`) decide as they always do, so a fight
won by reaching the exit can be won past a sleeping camp. Sleeping units show their health bars and
can be targeted.

```json
"wakeRange": 3,
"enemyGroups": [
	{
		"group": "camp",
		"spawns": [
			{"unit": "OrcWarrior", "position": "enemy01", "role": "chief"},
			{"unit": "Goblin", "position": "enemy02", "wakeRange": 1}
		],
		"area": [[9, 4], [9, 5], [10, 4]],
		"woke": [{"ShowComment": ["chief", {"loc": "C", "id": 1, "en": "Intruders!"}, 1.8]}, {"PlayMusic": "my_battle"}]
	},
	{"group": "pen", "spawns": [{"unit": "Goblin", "position": "cameraPos02", "wakeRange": 0}]}
]
```

- `group`: its name, which `WakeGroup` and reports use (`group n` by its place when it has none;
  two groups can't share one).
- `spawns`: its units, one or more, written as `spawns` are (unit, position, side, role, control,
  loadout, flipped) plus `wakeRange`. They are there from the start, asleep, so not `decorative`,
  `held` or in a `round`, and they are enemies (`BadSide`, the default, or `OwnSide`). A group holds
  spawns, not spawn groups.
- `area`: hexes of the room's board, `[q, r]` as `board.json` lists them (the kit paints them).
- `woke`: steps played when it wakes (comments, music, moves, `SpawnUnits` for a wave it calls).

`check-content` (`../content-checks.md`) lists the groups, plays the fight under the AI (the party
walks to sleeping units, which it can target) and says which groups woke and why, and names what
keeps a group asleep: hexes of its area no one can stand on (off the board or blocked), a group the
party can't walk to from where it starts (it would never wake, and the fight couldn't be won), and a
group that wakes as the fight starts (a party member already within range). C# reads the groups
through `Stage.Encounter.Exploration` (`EncounterExploration`: `Groups`, `IsAsleep`, `UnitsOf`,
`Wake`, `Woken`, `Problems`), and the reach check alone is `ExplorationReach.Problems`.

In the kit, a group is an enemy group child of the encounter holding its spawns and its woke event
(steps as any event's), its wake ranges drawn as rings around its units and its area painted on the
board (`../../../archive/mod-kit/docs/using.md`). Assets > Create > LoKR > Encounter > Example exploration is
a sample.

## Camera and music

**The camera.** A fight's camera keeps inside its battlefield's art (its background's limits),
zooming by itself: wider in cinematics, nearer on an action. `camera` gives an encounter its own:

```json
"camera": {"bounds": [-6, -3.5, 6, 3.5], "zoom": 2.5}
```

- `bounds`: `[minX, minY, maxX, maxY]`, the box the camera keeps inside in this room, in the
  room's units (as a spawn's point or `RoomPosition` gives one; each side 1 or more). The camera
  never shows beyond it: its widest view fits the box, and it moves only inside it.
- `zoom` (optional): locks the camera's zoom there, so it neither nears on actions nor widens for
  cinematics. It is half the height of the room one 16:9 screen shows (the game's own camera nears
  to 2.2 on an action and widens to 3.1 in cinematics); another screen shows the same width, as the
  game sizes its own zooms, and the zoom is never wider than fits the box. Steps setting a zoom
  (`OverrideCinematicOrthoSize`, `OverrideIngameOrthoSize`) leave a locked zoom as it is. Without a
  zoom, the camera zooms as the game's does, inside the box.
- `zooms` (optional, content API 3.32): `[nearest, widest]`, in the same units as `zoom`. The game's
  own zooms (nearing on an action, widening for cinematics, the steps setting a zoom) stay between
  them; the widest is never wider than fits the box. A locked `zoom` still wins. `zooms` may stand
  alone, without `bounds`: then the camera keeps to the battlefield's art, only its zooms kept
  between the two (`"camera": {"zooms": [2.4, 3.0]}`).

A fight over several rooms takes each room's own encounter's camera (a room without one keeps its
battlefield's and the game's zooms). The camera is only shown: a fight plays the same with it, and
headless runs don't have one. `check-content` says what it does and names walkable hexes of the
board outside the box (the player can't see a unit standing there) and a zoom wider than it.

**Music.** `"music"` (content API 3.32) is the track the fight starts with, by name as `PlayMusic`
names one, or `"none"`: the fight starts in silence, until a `PlayMusic` step starts the music.
A later room whose own file has `music` plays it as that room begins (`"none"` fades it out).
Without `music`, a fight plays the playlist of the music prefab its init loads
(`{"InstantiateDynamicSoundGroup": "DynamicSoundGroupHUDMusicForestFightInside"}`, as most shipped
encounters' inits do), else the forest's outside song. `{"PlayMusic": name}` plays a track by name,
looping, from then on: one of the game's songs (`krl_music_combat_mountain_bossfight`: any of them,
whatever prefab the fight loaded, `mod-assets.md`, Music) or a mod's own track
(`assets/music/<name>.ogg`). In the init it is the music the fight starts with; in any event's steps
(a round starting, a unit hurt, an enemy group waking) or a cinematic it changes the music then.
`{"StopPlayListMusic": []}` fades it out. The fight's music ends with the fight: once its scene goes,
the playlists are as they were before it, so the map plays its own again.

```json
"music": "my_battle",
"events": [{"on": "roundStart", "round": 3, "once": true, "steps": [{"PlayMusic": "krl_music_combat_forest_bossfight"}]}]
```

In the kit, camera bounds are a child of the encounter drawn in its scene, their corners dragged
(or the Scene view's current view taken), and a `PlayMusic` step's track is its Music field: one of
the game's songs, previewed, or a file of the mod's own, exported as the encounter's track
(`../../../archive/mod-kit/docs/using.md`). Assets > Create > LoKR > Encounter > Example music and camera is
a sample.

## Steps and values

Every step, and every computed value, is a call: `{"Method": args}`.

- **Method** is a `CinematicHelper` method, the same ones Lua's `cinematicHelper.Method` calls
  (`MoveCinematicUnit`, `ShowComment`, `Sleep`, `Sequence`, `Parallel`, `FindCinematicUnit`, ...).
  Or it is `abilities.Method` for an `AbilitiesHelper` method (`abilities.ApplyModifier`).
- **args** takes one of these forms:
  - `[]` when there are none;
  - the value itself for a single argument (`{"Sleep": 0.8}`);
  - the list itself when the method takes one list (`{"Sequence": [steps]}`);
  - otherwise an array (`{"MoveCinematicUnit": ["hero01", "heroPos01", true]}`).
  - Missing trailing arguments are null, as in Lua.
- **When an argument is read** depends on the helper's parameter type, so JSON never marks it:
  - for a `Func<...>` parameter it is read each time the helper needs it (Lua's `|| value`);
  - any other argument is read once, when the step is built.
- **Values** are:
  - literals: strings, numbers, true/false and null;
  - arrays (lists);
  - enum names (`"GoodSide"` for `UnitGroup.GoodSide`);
  - nested calls (`{"FindCinematicPos": "cameraPos01"}`; `{"RoomPosition": [x, y]}` is a point of
    the room, as spawns give one, where a step moves a unit or plays an effect);
  - localized text, `{"loc": "C", "id": 3, "en": "and dangerous!"}` (Lua's `__C(3, ...)`);
  - `{"hook": "Class.Method"}`, a C# method `(CinematicHelper cinematicHelper, AbilitiesHelper
    abilitiesHelper) -> object`.
- **Special steps:**
  - `{"Instant": call or [calls]}` runs the calls when the step plays;
  - `{"Wrap": step}` builds the step each time it plays;
  - `{"WaitUntil": value}` waits until the value is true.

A short example, a speech beat from `combat_swampInvaders`:

```json
{"Sequence": [
	{"Instant": {"PlayInstantAnimation": [{"FindCinematicUnit": "hero02"}, "Speak"]}},
	{"ShowComment": ["hero02", {"loc": "C", "id": 1, "en": "What a foul place..."}, 1.8]},
	{"Sleep": 1.8}
]}
```

### Scenery steps

Content API 3.32. Two steps act on the battlefield's scenery (its `board.json` `"scenery"`, `board-json.md`)
in the fight's view only. Headless (check-content, Mod Studio's headless fights, replays) they do nothing and take
no frames, so a fight plays the same with them.

- `{"Scenery": [id, action]}` or `{"Scenery": [id, "state", look]}`: every piece of that id is shown (`show`),
  hidden (`hide`), played again from the start of its look (`play`) or switched to one of its looks (`state`, a
  name of its `"states"`, or `default` for its own picture). The id is a piece of the battlefield's scenery, or one
  a `SpawnPiece` step gave.
- `{"SpawnPiece": [name, where]}` or `{"SpawnPiece": [name, where, id]}`: spawns a piece among the units. `name` is
  a piece (the mod's `assets/scenario/<name>/piece.json`, or a game scenario prefab) or a picture (a mod's, still
  or animated, or the game's). It is shown at once, even if its template is hidden. `where` is read as the step
  plays. It is a named position of the room (its `CinematicData`), a unit's role, `[x, y]` a point of the room (as
  spawns give one), or a position call (`{"RoomPosition": [x, y]}`). `id` (the name when left out) is what
  `Scenery` steps call it. A `where` that names nothing fails the step, headless too.

```json
{"on": "healthBelow", "role": "boss", "fraction": 0.5, "once": true, "steps": [
	{"Scenery": ["idol", "state", "awake"]},
	{"SpawnPiece": ["Crack", "boss"]},
	{"PlayMusic": "my_phase2"}]}
```

A piece a step names that the fight hasn't, or a look it hasn't, is a warning in the content report. Fight
scenery takes no clicks: a fight's clicks pick hexes. To change the scenery as the fight begins, put the steps in a
`roundStart` handler for round 1: a `fightStart` handler is the encounter's opening cinematic, so it replaces the
default one, which raises the curtain (`SetCurtain`) and starts the fight.

## Roles

Steps name units by role. A role is a cinematic id: one a spawn of the battlefield gives its unit
(`boss`, `enemy01`), a unit's own tag (`Legend`, `Ranger`), or a party seat, the id a hero spawn
gives the party member placed on it (`legend`, `hero01` to `hero04`; some battlefields write
`hero1`). These names also work (`FightRoles`, Model/Game/Fight):

| Role | Units |
|---|---|
| `party` | every party member (`HeroUnit`) |
| `party.legend` | the legend (`Legend`) |
| `party.1`, `party.2`, ... | the member in seat 1, 2, ... (`hero01` or `hero1`, whichever the battlefield uses) |

C# reads the fight by role through `Stage.Roles` (`Units(role)`, `Find(role)`, also `enemies`,
`allies` and `any`).

A role the battlefield names but nobody holds is **absent**. That is a seat the party is too small
to fill, a party tag no member has (a tutorial naming `Ranger` with no ranger in the party), or a
spawn that didn't spawn in this variant. A step naming an absent role (directly, or in a nested
call such as `{"FindCinematicUnit": "hero03"}`) is skipped instead of failing on the missing unit.
In a list it is left out. `UnitExists`, `UnitStat` and `FindCinematicUnitOptional` still answer.
The first skip of each role logs one warning naming the role and why; `Stage.Roles.Skipped`
lists every skipped step. So any battlefield plays with any party size: every shipped battlefield
plays with the legend alone (`EncounterRolesTests`).

## Rules

`rules` is a list of conditions (or one), checked in order whenever the fight checks for its end;
the first that holds ends it. Without `rules` the fight uses the game's rule, `sideWipedOut`.
Listing conditions replaces it, so add `"sideWipedOut"` to keep it.

| Condition | Ends the fight when |
|---|---|
| `"sideWipedOut"` | a side has no units left: the party wins or loses (the game's rule) |
| `{"surviveRounds": 5}` | round 6 starts: the party wins |
| `{"roundLimit": 8}` | round 9 starts: the party loses |
| `{"defeat": "boss"}` | every unit with the role is dead: the party wins |
| `{"protect": "party.legend"}` | any unit with the role dies: the party loses |
| `{"reach": {"role": "party", "position": "exitPos"}}` | a living unit with the role stands on the hex of a named position (the battlefield's `CinematicData`): the party wins |
| `{"hook": "Class.Method"}` | a `[ContentHooks]` method `(Stage stage) -> UnitGroup?` returns a side (`GoodSide`: the party wins) |

Steps end the fight on the spot: `{"WinFight": []}` and `{"LoseFight": []}` (through the fight
API, once the action in progress settles). C# changes the rules mid-fight through
`Stage.Control.Rules` (`FightRules`), and an `EncounterSession` can start with its own.

## Events

`events` is a list of handlers: `{"on": event, filters, "once": true, "steps": [steps]}`. When
its event happens, a handler's steps play while the fight waits, between actions, one handler
after another (as cinematics abilities fire do). Without `role`, any unit matches; `once` fires a
handler at most once per fight.

| `on` | Filters | When |
|---|---|---|
| `fightStart` | | the fight starts (this is the script's `OnStart`) |
| `won`, `lost` | | the fight is won or lost (`OnEnd`, `OnLose`) |
| `roundStart` | `round` (or every round) | a round starts (round 1 with the first turn) |
| `roundEnd` | `round` (or every round) | a round ends; with a round this is `OnEndTurn<n>` |
| `turnStart`, `turnEnd` | `role` | a unit's turn starts or ends |
| `unitDied` | `role` | a unit dies |
| `unitSpawned` | `role` | a unit joins the fight while it runs (a summon, a reinforcement) |
| `healthBelow` | `role`, `fraction` (0 to 1) | a unit's health drops below the fraction of its maximum (again each time it drops back below) |
| `reached` | `role`, `position` | a unit arrives on the hex of a named position (again each time it arrives) |

```json
"events": [
	{"on": "roundStart", "round": 3, "steps": [{"ReviveUnits": "orcs"}]},
	{"on": "healthBelow", "role": "boss", "fraction": 0.5, "once": true, "steps": [{"ShowComment": ["boss", {"loc": "C", "id": 9, "en": "Enough!"}, 2]}]},
	{"on": "unitDied", "role": "boss", "steps": [{"WinFight": []}]}
]
```

A handler and a cinematic can't both be the same script cinematic (a `fightStart` handler and
`cinematics.OnStart`). Shipped scripts keep their `cinematics`; both forms play the same way.

**Fight steps** drive the fight through the fight API: `{"SkipTurn": []}`, `{"EndRound": []}`,
`{"GiveTurn": role}`, `{"KillUnits": role}`, `{"ReviveUnits": role}`, `{"RefillUnits": role}`
(full health, armour and actions, no cooldowns), `{"KeepFighting": true}`, `{"WinFight": []}`,
`{"LoseFight": []}`. Units come and go by role: `{"SpawnUnits": role}` brings the file's spawns
with the role that are still to come (held ones, or a wave early; Spawns in the fight above), and
`{"RemoveUnits": role}` takes units out of the fight without killing them (`KillUnits` kills
them). `{"WakeGroup": name}` wakes a sleeping enemy group (Exploration above). Units' kits and modifiers change by role: `{"GiveAbilityTo": [role, id]}`
(a usable one on its next key, a passive one as a trait), `{"TakeAbilityFrom": [role, id]}`,
`{"SetSlotOf": [role, slot, id]}`, `{"ApplyModifierTo": [role, modifierId, turns]}` (`-1`: until
removed; any ability's modifier) and `{"RemoveModifierFrom": [role, modifierId]}`.

**Effects** are the helper's own steps: `{"AddFxToUnit": [effect, {"FindCinematicUnit": role}]}`
plays an effect (the game's or a mod's, by name: `mod-assets.md`) on a unit, and
`{"AddFxToPosition": [effect, {"FindCinematicPos": position}]}` at a named position;
`{"PlayUnitSound": [role, sound]}` and `{"PlaySound": sound}` play sounds (in the kit, a
`PlaySound`'s or `PlayLoopableSound`'s sound is its Sound field: one of the game's sounds, previewed,
or files of the mod's own, exported as the encounter's sound).

To try a script on a battlefield without a mod, play it in an `EncounterSession`
(`Start(..., scripts: {battlefield: json})`). The handlers that played are listed in
`Stage.Encounter.ScriptEvents.Fired`.

## C# scripts

`scripts` names C# classes that play the fight: a class name or a list of
them, each a public class deriving `Ironhide.Legends.Scripting.EncounterScript` with a constructor
taking nothing, in the game or a loaded mod's `scripts/` (a mod's first, by its full or its own
name). An unknown name stops the file loading, saying so.

```json
{ "id": "combat_vault", "battlefield": "combat_vault", "scripts": ["VaultHeist"] }
```

```csharp
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Scripting;

public class VaultHeist : EncounterScript
{
	private bool open;

	public override void OnFightStart()
	{
		foreach (Hex door in Board.Tagged("door"))
		{
			Board.SetWalkable(door, false);
		}
	}

	public override void OnUnitEnteredHex(Unit unit, Hex hex)
	{
		if (!open && Board.HasTag(hex, "plate"))
		{
			open = true;
			foreach (Hex door in Board.Tagged("door"))
			{
				Board.SetWalkable(door, true);
			}
		}
	}

	public override void OnRoundStart(int round)
	{
		if (round == 3)
		{
			Units.Spawn("OrcWarrior", Board.Position("vaultGuards"));
		}
	}
}
```

- **Made for each fight:** one of each class, when the encounter's first room's fight starts, kept
  for its rooms. Its fields are that fight's state.
- **Hooks:** `OnFightStart` (units on the board, before the start cinematic), `OnRoundStart(round)`
  (round 1 with the first turn) and `OnRoundEnd(round)`, `OnTurnStart(unit)` and `OnTurnEnd(unit)`,
  `OnUnitEnteredHex(unit, hex)` and `OnUnitLeftHex(unit, hex)` (each step of a walk, a push or a
  teleport; a sequence's `Fight.Walk` enters the hex it ends on), `OnUnitDamaged(unit, source, healthLost, armorBroken)`, `OnUnitDied(unit)`,
  `OnUnitSpawned(unit)` (joining while the fight runs) and `OnFightEnd(won)`.
- **The fight:** `Fight` (`Win()`, `Lose()`, `KeepFighting`, `Round`, `Random(min, max)`,
  `Chance(p)`), `Board` (hexes as board.json gives them, `[q, r]`: `IsWalkable`, `SetWalkable`,
  `UnitAt`, `HexOf(unit)`, `Position(name)`, `Tagged(tag)`, `HasTag`, `Tag`, `Untag`, `Hexes`,
  `PointOf`; `Path(from, to)` the shortest walk around blocked hexes and units, `InReach(hex, steps)`
  the hexes a walk reaches, `InRange(hex, range)` the hexes near one), `Turns` (`Current`, `Order`,
  `Skip()`, `GiveTo(unit)`, `EndRound()`, `SetInitiative`, `MoveAfterCurrent`,
  `GiveExtraTurns(unit, turns)` (the unit plays again as each of its turns ends), `Insert(unit)` (the
  unit plays the next turn, then the order goes on as it was, its own turn kept)) and `Units` (`Party`, `Enemies`, `WithRole(role)`,
  `OfId(id)`, `At(hex)`, `Spawn(id, hex)`, `Remove`, `Kill`, `Revive`, `MoveTo`, `Heal`,
  `Damage`, `SetHealth`, `ApplyModifier`, `RemoveModifier`, `GiveAbility`, `TakeAbility`,
  `SetState`, `SetControl`, `Refill`). `Fight.Stage` and `Fight.Control` reach the rest of the
  game's fight API. `content-api.md` lists every member.
- **Replays:** a script runs in the fight's rules, so headless fights, checks and replays play it
  the same; draw from `Fight.Random` and `Fight.Chance` only, never Unity's or .NET's random.
- **Mistakes:** a hook that throws is logged with its exception (the game log names the mod) once
  a script and hook, and the fight goes on.
- **Testing:** `TestFixtures/ModsScripting/scripted-vault` is a worked example, played by
  `EncounterScriptsTests`.

### Things

A battlefield's **things** (board.json's `"things"`, `board-json.md`) are named pieces with a state:
doors, plates, levers, traps, boats. Scripts reach them as `Things["door"]`:

- `State` and `SetState("open")` (the view shows the thing's look for its state), `Blocks`,
  `Block()` and `Unblock()` (its hexes walkable or not), `Visible`, `Show()` and `Hide()`, `Hexes`,
  `Has(hex)`, `UnitsOn`, `DistanceTo(hex)`, its values (`Value("opens")`, `IntValue`, `FloatValue`),
  `Signal("opened")` (every script hears it), `Use(action, unit)` and
  `MoveBy(q, r, seconds, carry)`: it moves along the board with the units on it, which end on hexes
  (a moving platform; the view slides it and them there).
- **A thing's own script** is a class deriving `ThingScript` that its `"script"` names: it has every
  hook of an encounter script, plus `OnUnitEntered(unit)` and `OnUnitLeft(unit)` for its own hexes,
  `OnUsed(action, unit)` and `AIUses(action, unit)` (below). Thing scripts are made to be shared: a plate, door or lever script
  reads what it does from its thing's values, and another mod can name it once it depends on the
  mod with the script.
- **Hooks for every script:** `OnSignal(thing, signal)`, `OnThingStateChanged(thing, was)` and
  `OnThingUsed(thing, action, unit)`.

```csharp
public class PressurePlate : ThingScript
{
	public override void OnUnitEntered(Unit unit)
	{
		Thing.SetState("pressed");
		Thing.Signal("pressed");
	}
}

public class PlateDoor : ThingScript
{
	public override void OnSignal(Thing thing, string signal)
	{
		if (thing.Name == Thing.Value("openedBy") && signal == "pressed")
		{
			Thing.Unblock();
			Thing.SetState("open");
		}
	}
}
```

**Actions** (AC4): a thing's `"actions"` can be used by units. While a unit the player plays has its
turn near enough (the action's `range` in hexes from the thing, 1 by default), each action is a
skill on its skill bar, named as the action, drawn with its `icon`, costing its `cost` in actions
(1 by default). Using it calls every script's `OnThingUsed`, then the thing's `OnUsed`. Scripts use
one through `Use(action, unit)`. An action switched off (`Enabled = false`) isn't offered.

Units the game's AI plays use an action only when the thing's script says so: as such a unit
decides each action, standing near enough and able to pay, the game asks
`AIUses(action, unit)` (false unless overridden), and on true the unit uses it as that action. It
uses each action once a turn at most. The AI never picks a thing's skill on its own, not even for
a headless fight's party.

```csharp
public class Lever : ThingScript
{
	public override bool AIUses(string action, Unit unit) => Thing.State != "pulled" && unit.unitGroup == UnitGroup.BadSide;
}
```

A player's use is recorded in the run's choice log as the skill it is, and the replay gives the
same skills at the same moments, so a reported run replays it.

### Sequences

`Fight.Play(steps)` plays a sequence as a cinematic while the fight waits, between actions (AC5).
It takes the steps a C# iterator method yields, each played as the one before it ends, and the
method's code between them runs then:

```csharp
public override void OnFightStart()
{
	Units.MoveTo(Units.Party[0], Things["boat"].Hexes[0]);
	Fight.Play(Dock());
}

private IEnumerable<CinematicItem> Dock()
{
	yield return Fight.MoveThing(Things["boat"], -2, 0, 1.5f);
	yield return Fight.Say(Units.Party[0], "Ashore!", 1f);
	yield return Fight.Walk(Units.Party[0], new Hex(3, 1));
}
```

Steps: `Wait(seconds)`, `Do(action)`, `Say(unit, text, seconds)`, `LookAt(hex, seconds)` (the
camera), `Walk(unit, hex, running)`, `MoveThing(thing, q, r, seconds, carry)`, and any of the game's
cinematic steps through `Fight.Steps` (`Fight.Steps.ShakeCamera(1f)`, ...). Headless fights play
them on the fight's clock. A thing's `MoveThing` slides its look and the units it carries together
over its seconds, on the fight's clock from the moment the rules moved it, and the step ends as they
arrive. A unit a `Walk` brings to another hex has entered it as a step does, once
it gets there (as `Units.MoveTo` does): a plate or trap on the hex it ends on fires, hexes it passes
on the way don't.

### Stages

An encounter's `"stages"` names the encounters that follow it as its next rooms when it is played,
on their own battlefields (AC6): `"stages": ["combat_vault_inside"]`. A quest starting the
encounter plays them in order, each after the one before is won. Each stage's own file names its
scripts, made as its room starts (the earlier rooms' scripts go on). Scripts read `Fight.Rooms` and
`Fight.RoomIndex`, hear `OnRoomStart(room)`, move on with `Fight.NextRoom()` (the current room won),
or pick the next with `Fight.GoToRoom(index)`.

## Dialogs in the fight

`dialogs` holds dialogs shown during the fight, by name: `{"parley": {"nodes": [line, ...]}}`. A step
shows one, `{"ShowDialog": "parley"}`, and the fight waits until it closes. Its nodes are a
quest's (`quest-json.md`, Dialog nodes): lines (`"type": "Dialog"`), each line's replies its
`children` (`"type": "Response"`), a reply's next line its child, `id` and `jumpTo`, and `exit` to
close the dialog. The fight's fields are read as the encounter's steps read theirs:

- **who:** the cinematic id of the unit saying the line, as `ShowComment` takes (`"legend"`,
  `"hero01"`, `"boss"`). The line shows in a balloon over that unit. With no one, it is written
  above the replies.
- **text, narrator:** `{"loc": "D", "id": n, "en": text}` for a line (`"R"` for a reply, `"N"` for a
  narrator), the encounter's own text: the key is the encounter's id in lower case, a dot and `n`,
  shared with its comments' ids (give each text its own), and a mod translates it in its
  `strings/<language>.json`. A plain string, a call or a hook also works, untranslated.
- **condition, enabled:** `true`, `false` or a value call: `{"UnitExists": "boss"}` shows a reply
  only while a boss stands.
- **onEnter, onChoose, onAfter:** `{"steps": [steps]}`, the encounter's own steps. They play once
  the dialog has closed, in the order its lines and replies ran them.

```json
"events": [{"on": "roundStart", "round": 1, "once": true, "steps": [{"ShowDialog": "parley"}]}],
"dialogs": {"parley": {"nodes": [
	{"type": "Dialog", "who": "legend", "text": {"loc": "D", "id": 1, "en": "Stand aside!"}, "children": [
		{"type": "Response", "text": {"loc": "R", "id": 2, "en": "Never!"}, "exit": true},
		{"type": "Response", "text": {"loc": "R", "id": 3, "en": "As you wish."}, "onChoose": {"steps": [{"WinFight": []}]}, "exit": true}
	]}
]}}
```

In the fight scene, the replies are the map dialog's buttons at the bottom of the screen, and a
line with no replies has its continue button. A headless fight (`check-content`, the kit's check
sandbox) plays a dialog to its end, taking the first reply it can at each line
(`HeadlessCinematicPresenter.ChooseReply` takes another in a test). A dialog name the encounter
hasn't is logged, and the fight goes on.

In the kit, an encounter's dialogs are its children (a dialog holding its lines, each line's
replies its children), added on the encounter's inspector by name. Assets > Create > LoKR >
Encounter > Example fight in waves is a sample of what this file can do: a boss, a wave in round
2, a goblin held until a reply calls it, a decorative ranger, and a parley when the fight starts.

## Checks

Content API 3.32. One set of rules checks an encounter's file, at `check-content`, in Mod Studio and in the fight
content check, without a fight:

- `EncounterJsonLoader.Check(file)`: what the loader would refuse (a field it doesn't know; spawns, enemy groups,
  wake range, camera, music, rules, events, scripts, stages or dialogs not of their shape) and every step of its
  init, cinematics, events and woke steps. Each problem says where it is (`cinematics OnStart, step 3: ...`). It
  is empty when the file loads.
- `EncounterSteps.Problem(step)`: one step's JSON, by `CinematicJson`'s own binding. It checks the method is
  there and its arguments are as many as it takes, each of its kind. The calls in them must give what they stand
  for, and `Scenery` and `SpawnPiece` keep their own rules (a `SpawnPiece`'s name must be something to spawn).
  `EncounterSteps.All()` lists every step with its parameters' kinds (`role`, `position`, `number`, `text`,
  `flag`, `choice`, `steps`, `value`); `Calls()` adds the calls giving values (`RoomPosition`,
  `FindCinematicUnit`, ...).
- `FightContentCheck.CheckEncounter` adds the battlefield: a `Scenery` id that neither its scenery nor a
  `SpawnPiece` step gives is a warning. `FightContentCheck.CheckDraft` checks an unsaved encounter and its unsaved
  `board.json` together, as if saved; an unsaved `<id>.patch.json` is checked as the game's encounter it patches.

## Testing

`tools/check-content.sh --encounters combat_x` checks a file (see `../content-checks.md`). To test
how the encounter plays, write an NUnit test with `EncounterTest`
(`Assets/Scripts/Ironhide.Legends.Checks`, Editor only; in the game project or the mod tools
project). It plays the encounter headless in an
`EncounterSession`, every side under the game's AI, and returns the fight as it was at a moment:

```csharp
EncounterTest.Result run = EncounterTest.Of("combat_ambushAtTheSwamp").WhenRound(2).Run();
Assert.IsNotNull(run.At, run.Stall);
Assert.AreEqual(1, run.At.Alive("boss"));
Assert.IsEmpty(run.Errors);

EncounterTest.Result hurt = EncounterTest.Of("combat_ambushAtTheSwamp")
	.Each(stage => { var boss = stage.Roles.Find("boss"); if (boss != null && stage.Encounter.ScriptEvents.Fired.Count == 0) stage.Control.SetHealth(boss, 1f); })
	.WhenPlayed("healthBelow boss below 0.5 once").Run();
CollectionAssert.Contains(hurt.At.Played, "healthBelow boss below 0.5 once");
```

The second test drives the fight itself: the AI party may lose before it hurts the boss that much.
Both run as `EncounterToolingTests.TheDocumentedExamplesPlay`.

- **Builder:** `WithParty(ids)`, `WithSeed(n)`, `WithFile(json)` (a draft, or a new encounter),
  `WhenRound(n)`, `WhenPlayed(handler)`, `When(stage => ...)`, `Each(stage => ...)` (drive the
  fight every frame through `stage.Control`), `ToTheEnd()` (play on after the moment instead of
  ending the fight there), `WithinSeconds(n)`.
- **Result:** `Outcome`, `Errors`, `CombatLog`, `Stall`, and `At` (null if the moment never came).
- **`At`:** `Round`, `Played` (handlers), `Skipped` (steps), `Absent` (roles, with why), and by
  role `Count`, `Alive`, `Dead`, `Health` (fraction of the first unit) and `Units` (definition
  ids).

## Hooks

Hooks hold what isn't a helper call: comparisons, member access, and local variables used more
than once. In forest these are Krum's stat checks and his random spawns (`Wrap` blocks), and
ogreArgue's quest-context check. Hooks are public static methods of `[ContentHooks]` classes
(`Assets/Scripts/Ironhide.Legends.Content/Encounters/<Adventure>/<Encounter>.cs`). Helpers that
took a Lua table (`SpawnUnitI`, `FireProjectileI`, `PlayUnitAnimationComplexI`) take a
`Dictionary<string, object>` of the same fields.

## Proof

- **`EncounterJsonEquivalenceTests`** (retired with the Lua, kept in
  `backups/k7-retired-equivalence-tests`; it passed at its last run) ran the original Lua against
  a recording `cinematicHelper`. That gives every call with its arguments, with lambdas run to see
  what they read. It compared the result with what `CinematicJson.Describe` (removed later with `CallTree`; both
  are in `backups/pre-cleanup-rename-lua-2026-10-18.tar.zst`) bound from the JSON:
  the same methods and overloads, the same arguments, and lazy exactly where Lua used a lambda.
  - Hooks match anything there; the goldens cover what they do.
  - Changing one `Sleep` or dropping one argument fails the test with the path to the difference.
- **`HeadlessEncounterTests`** plays every quest encounter, with JSON logic in a real fight, and
  compares each with its Lua-era golden. `UnreferencedEncounterPlaysHeadless` covers the
  encounters no quest uses; their goldens were recorded from the Lua before the JSON took over.

## Lua semantics kept

- MoonSharp matches method names regardless of case when nothing matches exactly: Lua's
  `getUnitPositionFromView` reaches `GetUnitPositionFromView`. The converter writes the real name;
  the binder also accepts a case-insensitive match.
- Missing trailing arguments are null: Krum calls `ConditionalIfElse(cond, step)` with no else.
- `Unit.GetUnit()` returns the unit itself, so `FindCinematicUnit(x).GetUnit()` converts to
  `{"FindCinematicUnit": x}`.
