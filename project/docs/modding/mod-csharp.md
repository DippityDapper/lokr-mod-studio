# Mod C#: scripts compiled at load, and DLLs

A mod can carry C# next to its JSON. The game compiles it when it loads, so there's no build
step and no Unity needed. A mod's JSON names the mod's C# the same way base content names base
C#: `{"hook": "Class.Method"}` (see `quest-json.md`, `encounter-json.md`, `data-json.md`).

```
Mods/my-mod/
  mod.json
  scripts/**/*.cs          compiled at load (C# 8)
  assemblies/*.dll         optional precompiled assemblies, loaded as they are
  balance/...              JSON content naming the mod's hooks
```

`scripts/` and `assemblies/` can also be inside the mod's packages, beside the content they belong
to (`packages/my-knight/scripts/MyKnight.cs`); all of a mod's `scripts/` folders compile into one
assembly.

A mod's assembly loads once per game session, but the game can hold more than one set of content
(a tool's preview beside the game's own; `ContentSet`), and a mod's `[ModInit]` runs in each.
Register through the game's APIs (events, registries, hooks), which keep each set's registrations
apart; your own static fields are shared by every set.

## Hooks

A hook is a public static method of a public static class marked `[ContentHooks]`. JSON names it
as `"ClassName.MethodName"`. The method's signature is the one the JSON field asks for: a config
formula is `() -> object`, an item handler is `(ItemInstance, Hero)`, and so on.

```csharp
using Ironhide.Legends.Model.Content.Quests;

[ContentHooks]
public static class MyMod
{
	public static object Answer() { return 42; }
}
```

```json
{ "myAnswer": {"hook": "MyMod.Answer"} }
```

- **Replacing base behaviour:** hooks are found in the game's assemblies first, then in each mod's
  in load order. A mod hook with the same class and method name as a base hook replaces it. For
  example, a mod class `BalanceConfig` with `RewardsFoodLowR()` replaces that config formula.
  Class names are shared by the game and every mod, so give classes that replace nothing a name of
  your mod's own (the kit's importer names an old mod's converted Lua hooks `<ModId><Script>`, such
  as `NewHeroesLibSecondWind`).
- **Using another mod's types:** list the other mod in `dependencies`. Each mod compiles against
  the game and every mod loaded before it.
- **`using static Ironhide.Legends.Model.Content.Quests.ContentApi`** gives quest hooks the same
  helpers base content uses: `Map`, `Config(path)`, `Quest(id)`, `Challenge(fields)`, and so on.
  Encounter hooks use **`using static Ironhide.Legends.Model.Metagame.CinematicSteps`** for their
  cinematic steps (`Instant`, `Wrap`, `WaitUntil`, since content API 2.1); `ContentApi` still has
  the same three. Every member of these helpers is listed in `content-api.md`.

## Extending the game: new types and events

Hooks fill named slots in content. A mod can also add new kinds of things, or replace built-in
ones by registering their name, from any `[ContentHooks]` class:

```csharp
[ContentHooks]
public static class MyMod
{
	[ModInit]
	public static void Init()
	{
		GameEvents.On<FightEnded>(e => Debug.Log("fight over"));
		GameEvents.OnMapEvent("afterProcessingNode", context => { });
		GameEvents.OnSaved(() => { });
	}

	[ResultType("myReward")]
	public static Result MyReward(IDictionary<string, object> fields) { ... }

	[ChallengeType("myChallenge")]
	public static Challenge MyChallenge(IDictionary<string, object> fields) { ... }

	[DialogNodeType("myNode")]
	public static DialogNode MyNode(DialogNode node, IDialogFields fields, string breadcrumb, DialogHelperLoader.Helper dialogs) { ... }
}

[AbilityActionType("MyAction")]
public class MyAction : AbilityAction
{
	public MyAction(IDictionary<string, IExpression> attributes) { }
	public override void Execute(AbilityContext context) { }
	public static ParseConfig GetParseConfig() { return new ParseConfig { type = typeof(MyAction), returnExpression = false, parameters = new Dictionary<string, ParseConfig>() }; }
}

[ExpressionFunctionType("double")]
public class DoubleExpression : IExpression
{
	private readonly IExpression value;
	public DoubleExpression(IExpression[] parameters) { value = parameters[0]; }
	public float GetFloat(IAbilityContext context) { return 2f * value.GetFloat(context); }
	public int GetInt(IAbilityContext context) { return (int)GetFloat(context); }
	public object GetObject(IAbilityContext context) { return GetFloat(context); }
	public string DebugAsFloat(IAbilityContext context) { return "double(" + value.DebugAsFloat(context) + ")"; }
}

[AIConsiderationType("MyConsideration")]
public class MyConsideration : AIConsiderationDataSource
{
	public MyConsideration(IDictionary<string, IExpression> attributes) { }
	public override float GetData(ref AIActionCandidate candidate, AbilityContext context, ref AIUtilityDebugConsideration debug) { return 1f; }
	public static ParseConfig GetParseConfig() { return new ParseConfig { type = typeof(MyConsideration), returnExpression = false, parameters = new Dictionary<string, ParseConfig>() }; }
}

[FightRuleType("killCount")]
public sealed class KillCountRule : IFightCondition
{
	private readonly int kills;
	public KillCountRule(JSONNode value) { kills = value.AsInt; }
	public string Description => kills + " enemies killed: the party wins";
	public UnitGroup? Winner(Stage stage) { return stage.units.Count(u => u.unitGroup == UnitGroup.BadSide && u.states.IsOn("DEAD")) >= kills ? UnitGroup.GoodSide : (UnitGroup?)null; }
}
```

and, in the `[ContentHooks]` class:

```csharp
[EncounterEventType("poisoned")]
public static bool Poisoned(Stage stage, Unit unit, JSONNode handler) { return unit.HasModifier(handler["modifier"].Value); }

[CinematicStepType("Announce")]
public static CinematicItem Announce(string text) { return new CinematicItemInstant(manager => ModLog.Info(text)); }

[LootEntryType("twice")]
public static ILootItemGenerator Twice(IDictionary<string, object> fields, Func<int> quantity, Func<IDictionary<string, object>, ILootItemGenerator> entry)
{
	ILootItemGenerator inner = entry((IDictionary<string, object>)fields["entry"]);
	return new TwiceLoot(inner);
}
```

- **Rewards:** content uses the new reward as `{"type": "myReward", ...}`. The method returns a
  `Result` (or a list), whose `Execute` applies it and whose `Description` the reward screen
  shows. Reusing an existing display kind, e.g. `"text"`, is simplest.
- **Challenges:** dialogs use `{"type": "myChallenge"}`.
- **Dialog nodes:** `{"type": "Custom", "subtype": "myNode"}`. The builder fills the node and
  builds its children with `dialogs.CreateNode`.
- **Ability actions:** ability files name the action as `"MyAction" { parameters }`. The
  parameters are declared in `GetParseConfig`, as the game's own actions do (e.g. `HookAction`).
  A plain `"Hook"` action calling a hook method is enough when no parameters are needed:
  `{ "Hook": { "Action": "MyMod.Smite" } }` runs `public static void Smite(AbilityCall call)` (the
  caster, the target, the ability's values by `call.Value(name)` and the fight API `call.Fight`, as
  `AbilityHandlers` gives them; its `Event` is null) or, as the game's own hooks are,
  `(AbilityContext context)`. The kit writes these from templates (below, In the kit).
- **Expression functions:** ability expressions call the function by name as they call the game's
  (`"MaxDamage": "double(stat(%CASTER, #attackDamage))"`). Its constructor gets the arguments as
  expressions, read when the value is; registering a game function's name (`stat`,
  `hexDistance`, ...) replaces it. `ability-unit-reference.md` lists the game's functions.
- **AI considerations:** an ability's AI config names it as `"Consideration": "MyConsideration"`
  with its `"Params"` (declared in `GetParseConfig`, as for actions); `GetData` scores the
  candidate (target or position) from 0 to 1, which the consideration's curve turns into its
  weight.
- **Fight rules:** an encounter's `"rules"` name the rule as `{"killCount": 3}` (or `"killCount"`,
  whose value is null). The class gets the value and says which side wins once its condition
  holds (null while it doesn't); a game rule's name (`defeat`, ...) replaces it.
- **Encounter events:** an encounter's `"events"` wait for it as `{"on": "poisoned", "role":
  "boss", "modifier": "burning", "steps": [...]}`: the method says whether a unit holds the event
  now, read as each action settles, and the handler fires once per unit each time it starts to
  (as `healthBelow` does), filtered by `role`; the handler's other fields are the mod's to read.
  The game's event names can't be taken.
- **Cinematic steps:** encounter scripts call the step as they call the helpers' methods,
  `{"Announce": "the boss wakes"}`; its arguments are read as theirs are (values, roles, a `Func`
  parameter read each time), and it returns the step (`CinematicItem`, e.g. a
  `CinematicItemInstant`), a value for another call's argument, or nothing (it runs when the step
  is built). It reaches the fight through the fight API (`FightControl.Current`); a helper
  method's name (`Sleep`, ...) replaces it. Before this, `{"hook": ...}` values were the way.
- **Loot entries:** a loot table names the type as `{"type": "twice", "entry": {...}}`. The method
  makes an `ILootItemGenerator` (whose `Process` adds items to the loot) from the entry's fields
  and quantity; `entry` parses an entry it holds, as `oneOf` does; a game type's name (`item`,
  `oneOf`, ...) replaces it.
- **Ability and modifier behaviour (`AbilityHandlers`):** keep an ability's shape in JSON
  (targeting, cost, animation, cooldown) and write what it does in C#. A handler runs on one event
  of one ability or modifier, right after its JSON actions:

  ```csharp
  [ModInit]
  public static void Init()
  {
  	AbilityHandlers.OnAbility("my_smite", "OnAbilityAction", call =>
  	{
  		if (call.Target != null && call.Target.stats.GetStatValue("health") < call.Value("threshold"))
  		{
  			call.Fight.Kill(call.Target);
  		}
  	});
  	AbilityHandlers.OnModifier("my_curse", "OnTurnStarted", call => call.Fight.ApplyModifier(call.Target, "my_curse_stun", 1));
  }
  ```

  `AbilityCall` gives the caster (the modifier's source), the target, the point, the event's
  context (`Value(name)` reads an `AbilitySpecial` value) and `Fight`, the fight API
  (`FightControl`: kits, modifiers by id, turns, units, outcome). An unknown event is refused when
  registering; a handler that throws is logged once and the others still run.
- **Events (`GameEvents`):**
  - every typed game event: fights starting and ending, turns, units dying, the map being ready;
    what abilities do (`AbilityUsedEvent`, `ModifierAddedEvent`, `ModifierRemovedEvent`,
    `DamageTakenEvent`, `KitChangedEvent`); a unit's state going on or off (`UnitStateChangedEvent`:
    `state`, `on`; once per change, so `INVISIBLE` goes on with the first stealth modifier and off
    with the last), which a look follows (`FightControl.SetAlpha(unit, 0.5f)` draws a unit
    see-through, view only);
  - every map logic event by name, after the quests' own handlers: nodes processed and left, fights
    won, runs finished or won, dice challenges, level-ups, loot;
  - saves written and loaded.

  Subscribe from `[ModInit]`, which runs once after the mod's C# loads. Handlers last until the
  mods change, unlike the game's own fight-scoped `Events.instance`.
- **Hotkeys (`ModHotkeys`):** `ModHotkeys.Register("my-mod.panel", "Ctrl+Shift+F9", () => ...)`
  from `[ModInit]` runs the handler on the frame its keys go down (Ctrl, Shift and Alt exactly as
  written; `KeyChord.Parse` reads them, KeyCode names for the key). Every hotkey of those keys runs,
  each once a frame; an id registered again is replaced, `Unregister(id)` takes one away, and they
  are cleared when the mods change. Give ids your mod's name first: they are shared by every mod.
- **The game's interface (`hooks.md`):** buttons on the title screen's menu, the pause menu and the atlas's
  and map's bars (`MenuButtons`), settings in the options window's Mods tab saved per mod (`ModOptions`),
  HUD indicators and widgets (`HudWidgets`), hero detail tabs (`HeroPanels`), extra tooltip lines
  (`TooltipLines`), toasts, popups and windows in the game's look (`ModUI`, `ModWindow`, `ModUIKit`), all
  registered from `[ModInit]` like the rest here and forgotten when the mods change. Simple ones need no C#:
  a mod's `ui/*.json`.
- **A mod's data beside the game's objects (`AttachedData<TKey, TValue>`):** a side table for what a
  unit, a hero or an item has no field for (`notes.GetOrAdd(unit, u => new MyData())`, `TryGet`,
  `Set`, `Remove`), each entry gone with its object. It isn't saved.
- **Mistakes are reported** with the mod: a registration with the wrong shape (left out), a
  `[ModInit]` that throws, an event handler that throws (once; the other handlers still run).
- **Every member** of these types is in `content-api.md`. `tools/content-api.sh --mods <a mods
  folder>` writes `content-api.md` and `ability-unit-reference.md` into `test-output/` with those
  mods: the API reference ends with what each mod registered, and the ability reference lists the
  mods' actions, functions and considerations among the game's.

## In the kit

The kit attaches C# to content the way Godot attaches a script: a field of
the content that names a hook (an item's `mapUseHandler`, an ability's C# action, ...) has **New
script**, which writes the hook's method from a template (Empty, or Example: a small working one)
into the content's own script, `scripts/<Mod><Content>.cs` (`MyModKitSword` for my-mod's kitSword,
a `[ContentHooks]` class in the namespace `Mods.<Mod>`), names it in the field and opens it in the
code editor Unity is set to; **Open** goes to a hook the mod has; ▾ lists the hooks that fit there,
the mod's then the game's. Beneath it, the field says what is wrong in plain words, checked as the
game compiles the mod (in the editor, again each time a script changes): the mod's C# not compiling
(the file and line), no such method, or one taking or giving other things than the game passes
there. Unity never compiles a mod's scripts itself, so a mistake in one never stops the editor.
Quests and encounters take C# the same way (AB22c): under a node's fields, **C#** lists the hooks it
names and **Add C#** writes one in place of a value (a quest's `shouldRun`, `isBlocked`, `init`, its
interrupts, ...; a dialog node's `condition`, `onChoose`, `who`, ...; a reward's value; a result list
given by C#; an encounter step's argument; a rule of C#), each from Empty or Example; a quest's
cinematic has **Add a C# step** (`hook` or `instant`), and an encounter's step lists have **Add a C#
step**, a `[CinematicStepType]` method of the encounter's script and a step calling it. The quest's
and the encounter's checks name a hook nobody has, or of another shape, by where it is.
Scripts no content names (what `[ModInit]` sets up) come from **Assets > Create > LoKR > C#
script**: Empty, or an Example (a state's look: a unit drawn half see-through while it is
invisible; a hotkey), written into the selected mod's `scripts/` and opened.

## Logging

`ModLog.Info("text")` (and `Debug`, `Warning`, `Error`) writes a line to the game's log
(`README.md`, Checking a mod) and Unity's console under the mod's own name, found by itself:

```
20:34:25.018 info [mod:my-mod] hello from my mod
```

Debug lines (`ModLog.Debug`) are written only when asked for: start the player with
`-log-debug mods` for every mod's, or `-log-debug mod:my-mod` for one (several, comma-separated:
`-log-debug mods,fight`). The game's own lines have categories too (`content`, `fight`, `ai`,
`saves`, ...), so a log can be searched by `[category]`.

## Errors and checks

- A mod that fails to compile is left out; every other mod still loads. Its errors go into the
  content report with the file, line and code. For example:
  `mod my-mod: scripts/Foo.cs(8,11): error CS0103: The name 'x' does not exist in the current context`.
- `tools/check-content.sh --mods DIR` compiles every mod's C#, prints those errors, and exits 1
  when there are any.
- Using a deprecated member (marked `[Obsolete]`, and **Deprecated** in `content-api.md`) still
  compiles; the content report warns with the file, line and member, also when the mod loads
  from the cache. Deprecated members stay until the next major content API version
  (`"gameApi"` in `mod.json`, `README.md`). JSON content calling a deprecated helper is warned
  about too, once per helper.
- Using the game outside the content API (a member of a type `content-api.md` doesn't document,
  or a game type no documented signature names) still compiles and works, but may change without
  a new content API version: the content report notes each such member once per mod, with the
  file and line it is first used at (`OUTSIDE-API mod my-mod: scripts/Foo.cs(12): uses
  Ironhide.Legends.Model.Game.Stage.board, ...`), also when the mod loads from the cache. These
  notes never fail a check; they show where the API should grow (say so when you need one).
- An exception from a mod's C# while the game runs is named by the mod: the game finds the mod
  from the exception's stack (its first frame in a mod's code), writes it to the game's log under
  `[mod:<id>]`, and counts it among the mod's errors. The Mods menu shows a loaded mod's errors
  (`(3 errors, see the game log)`): its files', its C#'s and those raised while the game ran.

## Caching

Compiled assemblies are cached in `<temporaryCachePath>/ModScripts/<mod>-<hash>.dll`. The hash
covers the mod's sources, the game assemblies' module ids, and the mods compiled before it. An
unchanged mod loads from the cache without compiling (about 4 ms here). A changed mod, or a changed
game build, compiles again; that took 60–170 ms per small fixture mod once the compiler was
loaded. Failed compiles are remembered for the session, so an unchanged broken mod isn't
recompiled.

## Trust

Mod C# is ordinary, unsandboxed code. It can do anything the game can. That's the accepted
trade-off of moving from Lua to C#, assumed fine for a local, single-user game. Only install mods you
trust.

The game reads a mod's C# by meaning with `ModCodeScan` (files, the network, other programs, code
loaded while running, native calls, the registry and environment, hiding patterns, the game's own
parts that reach files or the network, each with its file and line), which a mod server's review
runs before it publishes a mod (`mod-servers.md`, "Reviewing uploads"). It finds what code can do,
not what it will do: a finding is a question for a person.

For a mod downloaded from a mod server, the game runs the same scan on the player's computer before
the mod can be switched on, and shows its kinds in plain words ("uses the internet or the network",
...) with **Turn it on anyway** or **Keep it off**. Precompiled `assemblies/*.dll` can't be read, so
a downloaded mod with one stays off unless the player allows DLLs from servers in the Mods screen
(`mod-servers.md`, "Before a downloaded mod runs"). Mods you put in the mods folder yourself load as
before. To share C#, ship it as source in `scripts/`: servers that check mods by hand refuse DLLs.

## How it's built

- `Model/Content/ModScripts` compiles with Roslyn 3.3. That's the Mono-compatible set that ships
  with the Unity Editor's ScriptUpdater, copied to `Assets/Plugins/Roslyn/` (about 9 MB, ten
  DLLs). It's referenced by the `Ironhide.Legends` asmdef.
- `ContentHooks` scans the game assemblies plus the active mod assemblies. Assemblies from
  earlier mod configurations stay in memory but are ignored.
- `ContentFileSystem.Configure` resets both.
- **Tests:** `ModScriptsTests`, with fixture mods in `TestFixtures/ModsCSharp`:
  - compiled hooks used by the mod's own JSON;
  - a mod compiled against another mod;
  - a mod replacing a base config hook;
  - a broken mod reported and left out;
  - the cache;
  - a precompiled DLL.
- **The scanner's tests:** `ModCodeScanTests`, with fixture mods in `TestFixtures/CodeScan`: each kind of risk found at
  its line, aliases, `using static`, `var`, a base class and names built from text hiding none, a clean mod with no
  findings, a mod compiled against the mod it depends on, and code that doesn't compile said so.
