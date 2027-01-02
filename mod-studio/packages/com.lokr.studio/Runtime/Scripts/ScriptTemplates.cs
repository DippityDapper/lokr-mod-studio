using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio.Scripts
{
	/// <summary>One kind of script New script writes: its id (its words are csharp.new.kind.&lt;id&gt; and .&lt;id&gt;_text), the name it suggests, and its template.</summary>
	public sealed class ScriptKind
	{
		/// <summary>Its id.</summary>
		public string Id;

		/// <summary>The name it suggests for the script, in words.</summary>
		public string Suggested;

		/// <summary>Its text from the mod's namespace, the script's class name, the mod's id and the line of what it does.</summary>
		public Func<string, string, string, string, string> Template;
	}

	/// <summary>The C# Mod Studio writes for a modder (the modder's own files from then on, so comments in them are theirs): a C# action ([AbilityActionType] with typed parameters, a summary, the caster and target read through the game's content API and an example to change), and the scripts New script writes from the game's extension points (docs/modding/mod-csharp.md, hooks.md): startup code, the game's events, a hotkey, a menu button, the mod's settings, a formula function, C# run on an ability's events. Each is a class in the namespace Mods.&lt;Mod&gt;, one file each in the mod's scripts/.</summary>
	public static class ScriptTemplates
	{
		/// <summary>The most letters a name may have.</summary>
		public const int MostLetters = 60;

		/// <summary>A name typed in words as a C# name: each word's first letter in capitals, joined (drain life: DrainLife); letters and digits kept, starting with a letter; null when nothing is left.</summary>
		public static string NameFrom(string typed)
		{
			StringBuilder name = new StringBuilder();
			bool next = true;
			foreach (char c in (typed ?? "").Trim())
			{
				bool keep = c < 128 && char.IsLetterOrDigit(c);
				if (!keep)
				{
					next = true;
					continue;
				}
				if (name.Length == 0 && char.IsDigit(c))
				{
					continue;
				}
				name.Append(next ? char.ToUpperInvariant(c) : c);
				next = false;
			}
			string made = name.ToString();
			return made.Length == 0 ? null : made.Length > MostLetters ? made.Substring(0, MostLetters) : made;
		}

		/// <summary>The namespace of a mod's scripts: Mods.&lt;its id as a C# name&gt; (my-mod: Mods.MyMod).</summary>
		public static string Namespace(string modId)
		{
			string name = NameFrom(modId);
			return "Mods." + (name ?? "Mod");
		}

		/// <summary>The class of an action of a name: the name and Action (DrainLifeAction), unless it ends in Action already.</summary>
		public static string ActionClass(string name)
		{
			return name.EndsWith("Action", StringComparison.Ordinal) ? name : name + "Action";
		}

		/// <summary>A script's file in a mod: scripts/&lt;name&gt;.cs at its root.</summary>
		public static string FileOf(string modRoot, string name)
		{
			return Path.Combine(modRoot, ModFolders.Scripts, name + ".cs");
		}

		/// <summary>Why a C# action can't take a name (typed in words), in words, or null: no letters, one of the game's or a loaded mod's actions (taken), a script of that name already in the mod.</summary>
		public static string ActionProblem(string typed, string modRoot, IEnumerable<string> taken)
		{
			string name = NameFrom(typed);
			if (name == null)
			{
				return StudioText.Get("csharp.add.why.no_name");
			}
			if (taken != null && taken.Contains(name, StringComparer.OrdinalIgnoreCase))
			{
				return StudioText.Get("csharp.add.why.taken", ("name", name));
			}
			if (File.Exists(FileOf(modRoot, name)) || Lokr.Studio.Scripts.ScriptCompile.Declared(modRoot).Any(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)))
			{
				return StudioText.Get("csharp.add.why.script_there", ("name", name));
			}
			return null;
		}

		/// <summary>Why a new script can't take a name (typed in words), or null: no letters, a script of that name already in the mod.</summary>
		public static string ScriptProblem(string typed, string modRoot, string modId)
		{
			string name = NameFrom(typed);
			if (name == null)
			{
				return StudioText.Get("csharp.new.why.no_name");
			}
			if (File.Exists(FileOf(modRoot, ClassOf(modId, name))))
			{
				return StudioText.Get("csharp.new.why.script_there", ("name", ClassOf(modId, name)));
			}
			return null;
		}

		/// <summary>A new script's class: the mod's C# name then the script's (my-mod's Hotkeys: MyModHotkeys), as the game asks of classes naming hooks (shared by the game and every mod).</summary>
		public static string ClassOf(string modId, string name)
		{
			string mod = NameFrom(modId) ?? "Mod";
			return name.StartsWith(mod, StringComparison.Ordinal) ? name : mod + name;
		}

		/// <summary>Words safe in a /// summary (&amp;, &lt; and &gt; written as XML), on one line.</summary>
		public static string Summary(string line)
		{
			string text = (line ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
			return SecurityElement.Escape(text.Length == 0 ? StudioText.Get("csharp.template.no_line") : text);
		}

		/// <summary>The template of a C# action: an [AbilityActionType] class of the mod's namespace with two typed parameters (Target, the unit it acts on, %TARGET unless the ability file says; Amount, a number or a formula, 3 unless it says), the modder's line as its summary, the caster and target read and an example to change (the target loses Amount health and the caster gains it, through the fight API), and its parameters declared as the game's parser reads them.</summary>
		public static string Action(string modId, string name, string line)
		{
			string type = ActionClass(name);
			return Fill(ActionText, Namespace(modId), type, modId, line).Replace("{name}", name);
		}

		private static string Fill(string template, string space, string type, string modId, string line)
		{
			return template.Replace("{namespace}", space).Replace("{class}", type).Replace("{mod}", modId ?? "").Replace("{summary}", Summary(line)).Replace("\r\n", "\n");
		}

		private const string ActionText = @"using System;
using System.Collections.Generic;
using Ironhide.Legends.Model.Common.Parsers;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Fight;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	[AbilityActionType(""{name}"")]
	public class {class} : AbilityAction
	{
		private readonly IDictionary<string, IExpression> parameters;

		/// <summary>The action as an ability file gives it: its parameters, read when it runs.</summary>
		public {class}(IDictionary<string, IExpression> parameters)
		{
			this.parameters = parameters;
		}

		/// <summary>What it does each time the ability runs it.</summary>
		public override void Execute(AbilityContext context)
		{
			// Who: the unit using the ability, and the unit the ability file names in Target (null when it is a hex).
			Unit caster = context.GetObject(""CASTER"") as Unit;
			Unit target = parameters[""Target""].GetObject(context) as Unit;
			// A number from the ability file: a value, or a formula such as stat(%CASTER, #attackDamage).
			float amount = parameters[""Amount""].GetFloat(context);
			// The fight API: health, statuses, turns and units (docs/modding/content-api.md, FightControl).
			FightControl fight = FightControl.Current;
			if (fight == null || caster == null || target == null)
			{
				return;
			}
			// An example to change: the target loses Amount health and the caster gains it.
			float taken = Math.Min(amount, target.stats.GetStatValue(""health""));
			fight.SetHealth(target, target.stats.GetStatValue(""health"") - taken);
			fight.SetHealth(caster, caster.stats.GetStatValue(""health"") + taken);
			ModLog.Info(caster.unitDefinition.id + "" took "" + taken + "" health from "" + target.unitDefinition.id);
		}

		/// <summary>Its parameters as ability files write them, each with its kind, its default and whether it may be left out; Mod Studio shows each one as a field.</summary>
		public static ParseConfig GetParseConfig()
		{
			// Kinds: GENERIC_EXPRESSION (a number, a formula, or a unit or hex by %name), STRING_EXPRESSION (words).
			// Add a parameter here, save, and Mod Studio shows it as a field of the action.
			return new ParseConfig
			{
				type = typeof({class}),
				returnExpression = false,
				parameters = new Dictionary<string, ParseConfig>
				{
					{ ""Target"", new ParseConfig { kind = ""GENERIC_EXPRESSION"", defaultValue = ""%TARGET"", description = ""The unit it acts on"" } },
					{ ""Amount"", new ParseConfig { kind = ""GENERIC_EXPRESSION"", defaultValue = ""3"", description = ""How much health it takes"" } }
				}
			};
		}
	}
}
";

		/// <summary>The kinds of script New script offers, in its order.</summary>
		public static readonly IReadOnlyList<ScriptKind> Kinds = new List<ScriptKind>
		{
			new ScriptKind { Id = "start", Suggested = "Startup", Template = (space, type, mod, line) => Fill(StartText, space, type, mod, line) },
			new ScriptKind { Id = "events", Suggested = "Events", Template = (space, type, mod, line) => Fill(EventsText, space, type, mod, line) },
			new ScriptKind { Id = "hotkey", Suggested = "Hotkeys", Template = (space, type, mod, line) => Fill(HotkeyText, space, type, mod, line) },
			new ScriptKind { Id = "menu", Suggested = "Menu", Template = (space, type, mod, line) => Fill(MenuText, space, type, mod, line) },
			new ScriptKind { Id = "settings", Suggested = "Settings", Template = (space, type, mod, line) => Fill(SettingsText, space, type, mod, line) },
			new ScriptKind { Id = "function", Suggested = "Double", Template = (space, type, mod, line) => Fill(FunctionText, space, type, mod, line).Replace("{function}", FunctionName(type, mod)) },
			new ScriptKind { Id = "handler", Suggested = "Ability handlers", Template = (space, type, mod, line) => Fill(HandlerText, space, type, mod, line) },
			new ScriptKind { Id = "tooltip", Suggested = "Tooltip lines", Template = (space, type, mod, line) => Fill(TooltipText, space, type, mod, line) },
			new ScriptKind { Id = "heropanel", Suggested = "Hero panel", Template = (space, type, mod, line) => Fill(HeroPanelText, space, type, mod, line) },
			new ScriptKind { Id = "widget", Suggested = "HUD widget", Template = (space, type, mod, line) => Fill(WidgetText, space, type, mod, line) },
			new ScriptKind { Id = "encounter", Suggested = "Fight script", Template = (space, type, mod, line) => Fill(EncounterText, space, type, mod, line) },
			new ScriptKind { Id = "thing", Suggested = "Lever", Template = (space, type, mod, line) => Fill(ThingText, space, type, mod, line) }
		};

		/// <summary>The kinds of script a fight names in its "scripts" (an EncounterScript), or a battlefield's thing in its "script" (a ThingScript).</summary>
		public static readonly string[] FightKinds = { "encounter", "thing" };

		/// <summary>A kind by id, or null.</summary>
		public static ScriptKind Kind(string id)
		{
			return Kinds.FirstOrDefault(k => k.Id == id);
		}

		/// <summary>A new script's text: its kind's template for the mod, its class (ClassOf) and the line of what it does.</summary>
		public static string Script(string kind, string modId, string type, string line)
		{
			ScriptKind made = Kind(kind) ?? Kinds[0];
			return made.Template(Namespace(modId), type, modId, line);
		}

		/// <summary>The formula name a function script registers: its class without the mod's name, first letter small (MyModDouble: double).</summary>
		public static string FunctionName(string type, string modId)
		{
			string mod = NameFrom(modId) ?? "";
			string name = type.StartsWith(mod, StringComparison.Ordinal) && type.Length > mod.Length ? type.Substring(mod.Length) : type;
			return char.ToLowerInvariant(name[0]) + name.Substring(1);
		}

		private const string StartText = @"using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	[ContentHooks]
	public static class {class}
	{
		/// <summary>Runs once each time the game loads the mod's C#.</summary>
		[ModInit]
		public static void Init()
		{
			// Register what the mod adds here: events, hotkeys, menu buttons, settings (docs/modding/mod-csharp.md).
			ModLog.Info(""{mod} is loaded"");
		}
	}
}
";

		private const string EventsText = @"using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Units;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	[ContentHooks]
	public static class {class}
	{
		/// <summary>Listens to the game's events each time the game loads the mod's C#.</summary>
		[ModInit]
		public static void Init()
		{
			// Every game event, map event and save (docs/modding/mod-csharp.md, Events).
			GameEvents.On<FightStartedEvent>(e => ModLog.Info(""a fight started""));
			GameEvents.On<UnitDiedEvent>(e => ModLog.Info(e.unit.unitDefinition.id + "" died""));
			GameEvents.On<FightEnded>(e => ModLog.Info(""the fight ended, won by "" + e.group));
			GameEvents.OnMapEvent(""afterProcessingNode"", context => ModLog.Info(""a map node was played""));
			GameEvents.OnSaved(() => ModLog.Info(""the game was saved""));
		}
	}
}
";

		private const string HotkeyText = @"using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	[ContentHooks]
	public static class {class}
	{
		/// <summary>Registers the mod's keys each time the game loads the mod's C#.</summary>
		[ModInit]
		public static void Init()
		{
			// Ctrl, Shift and Alt exactly as written; the key by Unity's KeyCode name. Ids are shared by every mod: start them with the mod's id.
			ModHotkeys.Register(""{mod}.hello"", ""Ctrl+Shift+F9"", () => ModLog.Info(""Ctrl+Shift+F9 pressed""));
		}
	}
}
";

		private const string MenuText = @"using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;
using Ironhide.Legends.View.Hooks;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	[ContentHooks]
	public static class {class}
	{
		/// <summary>Adds the mod's buttons each time the game loads the mod's C#.</summary>
		[ModInit]
		public static void Init()
		{
			// Places: ButtonPlace.MainMenu, Pause, AtlasBar, MapBar (docs/modding/hooks.md). Words are a text key of the mod's strings or the words themselves.
			MenuButtons.Add(ButtonPlace.MainMenu, ""{mod}.hello"", ""Hello"", () => ModUI.Toast(""Hello from {mod}""));
		}
	}
}
";

		private const string SettingsText = @"using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	[ContentHooks]
	public static class {class}
	{
		/// <summary>A setting in the options window's Mods tab, saved for the player.</summary>
		public static ModOption Power;

		/// <summary>Adds the mod's settings each time the game loads the mod's C#.</summary>
		[ModInit]
		public static void Init()
		{
			// Toggle, Slider, Choice and Key (docs/modding/hooks.md). Abilities read a setting as option(#power) in a formula.
			Power = ModOptions.Slider(""power"", ""Power"", 1f, 0f, 3f, 0.5f);
			Power.Changed += option => ModLog.Info(""power is now "" + option.Number);
		}
	}
}
";

		private const string FunctionText = @"using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units.Abilities;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	[ExpressionFunctionType(""{function}"")]
	public class {class} : IExpression
	{
		private readonly IExpression value;

		/// <summary>The function as a formula calls it, {function}(x): its arguments, read when the formula is.</summary>
		public {class}(IExpression[] parameters)
		{
			value = parameters[0];
		}

		/// <summary>What it comes to: here twice its argument.</summary>
		public float GetFloat(IAbilityContext context)
		{
			return 2f * value.GetFloat(context);
		}

		/// <summary>What it comes to as a whole number.</summary>
		public int GetInt(IAbilityContext context)
		{
			return (int)GetFloat(context);
		}

		/// <summary>What it comes to as an object.</summary>
		public object GetObject(IAbilityContext context)
		{
			return GetFloat(context);
		}

		/// <summary>How the game's debug lines write it.</summary>
		public string DebugAsFloat(IAbilityContext context)
		{
			return ""{function}("" + value.DebugAsFloat(context) + "")"";
		}
	}
}
";

		private const string TooltipText = @"using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;
using Ironhide.Legends.Model.Game.Fight;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	[ContentHooks]
	public static class {class}
	{
		/// <summary>Adds the mod's tooltip lines each time the game loads the mod's C#.</summary>
		[ModInit]
		public static void Init()
		{
			// A line at the end of an ability's description (null: no line), and one in the fight's unit details (docs/modding/hooks.md).
			TooltipLines.Ability(""{mod}.tip"", ability => ""A tip from {mod}"");
			TooltipLines.Unit(""{mod}.round"", unit => FightControl.Current == null ? null : ""Seen in round "" + FightControl.Current.Round);
		}
	}
}
";

		private const string HeroPanelText = @"using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;
using Ironhide.Legends.View.Hooks;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	[ContentHooks]
	public static class {class}
	{
		/// <summary>Adds the mod's hero panel each time the game loads the mod's C#.</summary>
		[ModInit]
		public static void Init()
		{
			// A tab on the hero details (the atlas's hero room, the map's hero details) opening a window filled for the hero shown (docs/modding/hooks.md).
			HeroPanels.Add(""{mod}.notes"", ""Notes"", (window, hero) =>
			{
				window.Label(""Notes about "" + hero);
				window.Button(""Say hello"", () => ModUI.Toast(""Hello from "" + hero));
			});
		}
	}
}
";

		private const string WidgetText = @"using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;
using Ironhide.Legends.Model.Game.Fight;
using Ironhide.Legends.View.Hooks;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	[ContentHooks]
	public static class {class}
	{
		/// <summary>Adds the mod's HUD line each time the game loads the mod's C#.</summary>
		[ModInit]
		public static void Init()
		{
			// A line on the fight's HUD, read again every half second (null: hidden); HudWidgets.Add draws a widget of your own (docs/modding/hooks.md).
			HudWidgets.Indicator(HudPlace.Fight, ""{mod}.round"", () =>
			{
				FightControl fight = FightControl.Current;
				return fight == null ? null : ""Round "" + fight.Round;
			});
		}
	}
}
";

		private const string HandlerText = @"using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;
using Ironhide.Legends.Model.Game.Units.Abilities;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	[ContentHooks]
	public static class {class}
	{
		/// <summary>Gives abilities and statuses C# behaviour each time the game loads the mod's C#.</summary>
		[ModInit]
		public static void Init()
		{
			// Runs right after the ability's own actions on that event; the ability keeps its shape in its file (docs/modding/mod-csharp.md).
			AbilityHandlers.OnAbility(""my_ability"", ""OnAbilityAction"", call =>
			{
				if (call.Target != null && call.Target.stats.GetStatValue(""health"") < call.Value(""threshold"", 5f))
				{
					call.Fight.Kill(call.Target);
				}
			});
		}
	}
}
";
			private const string EncounterText = @"using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Scripting;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	public class {class} : EncounterScript
	{
		/// <summary>Runs as the fight starts: the units are on the board, the opening not played yet.</summary>
		public override void OnFightStart()
		{
		}

		/// <summary>Runs as each round starts (round 1 with the first turn).</summary>
		public override void OnRoundStart(int round)
		{
			// In round 3 an orc joins the enemies where the battlefield names ""enemy01"". Draw from Fight.Random and Fight.Chance only, so replays play the same.
			if (round == 3 && Board.HasPosition(""enemy01""))
			{
				Units.Spawn(""OrcWarrior"", Board.Position(""enemy01""));
			}
		}

		/// <summary>Runs when a unit dies.</summary>
		public override void OnUnitDied(Unit unit)
		{
		}
	}
}
";

		private const string ThingText = @"using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Scripting;

namespace {namespace}
{
	/// <summary>{summary}</summary>
	public class {class} : ThingScript
	{
		/// <summary>Runs when a unit steps on one of the thing's hexes.</summary>
		public override void OnUnitEntered(Unit unit)
		{
			// The thing shows its ""pressed"" look and every script hears it (OnSignal); its values come from the battlefield's board.json.
			Thing.SetState(""pressed"");
			Thing.Signal(""pressed"");
		}

		/// <summary>Runs when a unit uses one of the thing's actions (a lever's ""Pull the lever"").</summary>
		public override void OnUsed(string action, Unit unit)
		{
			Thing.SetState(""pulled"");
		}
	}
}
";
	}
}
