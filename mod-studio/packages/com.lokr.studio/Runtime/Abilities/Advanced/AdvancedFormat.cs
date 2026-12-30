using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ironhide.Legends.Model.Common.Parsers;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>What a field or an action's parameter holds: an expression (a number, %name, a formula), text (or an expression), a choice of the game's flag or enum values, a target helper object, a list of actions, events by name each a list of actions, parameters passed by name ({type, value}), a C# hook or action type by name, a plain number, a switch (0 or 1), a table of stats to expressions, a table of states to 0 or 1, a comma list, or JSON the program keeps as it is.</summary>
	public enum ParamKind
	{
		Expression,
		Text,
		Flags,
		Object,
		Actions,
		Events,
		Params,
		Hook,
		CSharpType,
		Number,
		Switch,
		StatTable,
		StateTable,
		CommaList,
		Json
	}

	/// <summary>What a text names, for its picker: a target (a unit or hex by %name), an animation, an effect, an icon, a modifier, a projectile, a unit, an ability, a stat, a state, a sound, one of the ability's named brains (BrainId), a hit's tags (a list: stringList(#A, #B)) or one tag, an achievement, an adventure summary's count, an encounter's cinematic, a game C# action type (CallFunction), a C# hook, a point on a body, or nothing in particular.</summary>
	public enum NameKind
	{
		None,
		Target,
		Animation,
		Effect,
		Icon,
		Modifier,
		Projectile,
		Unit,
		Ability,
		Stat,
		State,
		Sound,
		Brain,
		HitTags,
		HitTag,
		Achievement,
		Summary,
		Cinematic,
		Function,
		Hook,
		Point
	}

	/// <summary>One field of an ability or a modifier, or one parameter of an action or object, as the game's parser reads it: its name, kind, the enum it chooses from (Flags), the object it is (Object), its default (as the game writes it, or null), whether it may be left out, and what it names.</summary>
	public sealed class ParamSpec
	{
		/// <summary>The game's name for it.</summary>
		public string Name;

		/// <summary>What it holds.</summary>
		public ParamKind Kind;

		/// <summary>For Flags, the enum's values in order; else empty.</summary>
		public IReadOnlyList<string> Values = Array.Empty<string>();

		/// <summary>For Flags, the enum's name (AbilityBehavior, TeamFilter, ...).</summary>
		public string EnumName;

		/// <summary>For Flags, whether several values combine with | (the enum is a set of flags) rather than one picked.</summary>
		public bool Combines;

		/// <summary>For Object, the object's name among the parser's (UnitTargetHelper).</summary>
		public string ObjectName;

		/// <summary>The value the game uses when it is left out, as it would be written, or null.</summary>
		public string Default;

		/// <summary>Whether the game reads it when it is left out without a default (else leaving it out stops the ability loading).</summary>
		public bool Optional;

		/// <summary>What it names, for its picker.</summary>
		public NameKind Names;

		/// <summary>For a value passed in an action's Params, the type it is passed as (FIELD_FLOAT, FIELD_EXPRESSION, ...); else null.</summary>
		public string PassedAs;

		/// <summary>What it is, as a mod's C# action declares it (its ParseConfig's description), or null (the game's own are worded by the program).</summary>
		public string Description;

		/// <summary>Whether leaving it out stops the ability loading (not optional, no default).</summary>
		public bool Required => !Optional && Default == null;

		/// <summary>Whether it holds actions the tree shows as its children (a list, or events of lists).</summary>
		public bool HoldsActions => Kind == ParamKind.Actions || Kind == ParamKind.Events;
	}

	/// <summary>A group of actions in the list to add from.</summary>
	public enum ActionGroup
	{
		Damage,
		Statuses,
		Movement,
		Spawning,
		Targets,
		Flow,
		Look,
		AI,
		Progress,
		Debug,
		Mods
	}

	/// <summary>One action the game's parser knows (the game's 71 and any a loaded mod's C# registers): its name, its parameters in the parser's order, its group, and whether a mod adds it.</summary>
	public sealed class ActionSpec
	{
		/// <summary>The game's name for it.</summary>
		public string Name;

		/// <summary>Its parameters, in the parser's order.</summary>
		public IReadOnlyList<ParamSpec> Params = Array.Empty<ParamSpec>();

		/// <summary>Its group.</summary>
		public ActionGroup Group;

		/// <summary>Whether a mod's C# adds it (not one of the game's).</summary>
		public bool FromMod;

		/// <summary>Whether it is read from its mod's script (its GetParseConfig as written) rather than from the C# the content loaded: the script doesn't compile, or isn't loaded yet.</summary>
		public bool Declared;

		/// <summary>A parameter by name, or null.</summary>
		public ParamSpec Param(string name)
		{
			return Params.FirstOrDefault(p => p.Name == name);
		}
	}

	/// <summary>The section of an ability's settings a field is shown in.</summary>
	public enum FieldSection
	{
		Use,
		Reach,
		Area,
		Timing,
		Look,
		Text
	}

	/// <summary>The ability format as the game's own parser reads it (Ironhide.Legends.Rules' AbilityParser, made once for each set of C# actions and functions mods register): every action and other object with its parameters (from the parser's tables, so a mod's registered actions are there too), the ability's and modifiers' fields with their kinds and sections, the events each may have (and those the game never sends), the values of each flag and enum, and the expression functions. Docs: reconstructed-project/docs/modding/ability-unit-reference.md.</summary>
	public sealed class AdvancedFormat
	{
		private static AdvancedFormat current;

		private static object seenActions;

		private static object seenFunctions;

		private static readonly Dictionary<string, AdvancedFormat> Made = new Dictionary<string, AdvancedFormat>(StringComparer.Ordinal);

		private static readonly Dictionary<string, ActionGroup> Groups = new Dictionary<string, ActionGroup>
		{
			["Damage"] = ActionGroup.Damage,
			["AddDamage"] = ActionGroup.Damage,
			["Hit"] = ActionGroup.Damage,
			["QueueHit"] = ActionGroup.Damage,
			["Heal"] = ActionGroup.Damage,
			["GiveArmor"] = ActionGroup.Damage,
			["RemoveHealth"] = ActionGroup.Damage,
			["KillUnit"] = ActionGroup.Damage,
			["CancelHit"] = ActionGroup.Damage,
			["MarkHitLegendary"] = ActionGroup.Damage,
			["HitLegendaryTriggered"] = ActionGroup.Damage,
			["AddHitTag"] = ActionGroup.Damage,
			["ApplyModifier"] = ActionGroup.Statuses,
			["RemoveModifier"] = ActionGroup.Statuses,
			["SetStat"] = ActionGroup.Statuses,
			["SetState"] = ActionGroup.Statuses,
			["OffsetCooldown"] = ActionGroup.Statuses,
			["ResetCooldown"] = ActionGroup.Statuses,
			["InterruptUnit"] = ActionGroup.Statuses,
			["MoveUnit"] = ActionGroup.Movement,
			["Knockback"] = ActionGroup.Movement,
			["LookAt"] = ActionGroup.Movement,
			["ModifyHexPassable"] = ActionGroup.Movement,
			["ReturnStep"] = ActionGroup.Movement,
			["SpawnUnit"] = ActionGroup.Spawning,
			["TrackingProjectile"] = ActionGroup.Spawning,
			["KeepProjectileGoing"] = ActionGroup.Spawning,
			["DestroyGO"] = ActionGroup.Spawning,
			["ActOnTargets"] = ActionGroup.Targets,
			["ActOnHexas"] = ActionGroup.Targets,
			["AddAsAffected"] = ActionGroup.Targets,
			["EachInList"] = ActionGroup.Targets,
			["Times"] = ActionGroup.Targets,
			["CreateObjectList"] = ActionGroup.Targets,
			["AddObjectToList"] = ActionGroup.Targets,
			["AreaControl"] = ActionGroup.Targets,
			["Conditional"] = ActionGroup.Flow,
			["Delay"] = ActionGroup.Flow,
			["TriggerSkill"] = ActionGroup.Flow,
			["QueueAttackUnit"] = ActionGroup.Flow,
			["SetToContext"] = ActionGroup.Flow,
			["InvokeCallback"] = ActionGroup.Flow,
			["StartLogicTick"] = ActionGroup.Flow,
			["CallFunction"] = ActionGroup.Flow,
			["Hook"] = ActionGroup.Flow,
			["AttachEffect"] = ActionGroup.Look,
			["PlayAnimation"] = ActionGroup.Look,
			["PlayActivityAnimation"] = ActionGroup.Look,
			["OverrideAnimation"] = ActionGroup.Look,
			["RemoveOverrideAnimation"] = ActionGroup.Look,
			["PlaySound"] = ActionGroup.Look,
			["StopSound"] = ActionGroup.Look,
			["UnitRaiseMessage"] = ActionGroup.Look,
			["CameraControl"] = ActionGroup.Look,
			["ForceFXMegaWithTagToFinish"] = ActionGroup.Look,
			["QueueCinematic"] = ActionGroup.Look,
			["HideInitiativeBar"] = ActionGroup.Look,
			["GetCloseToUnitAI"] = ActionGroup.AI,
			["GetInRangeAI"] = ActionGroup.AI,
			["KeepDistanceAI"] = ActionGroup.AI,
			["KeepDistanceAI2"] = ActionGroup.AI,
			["RetreatIfWeakAI"] = ActionGroup.AI,
			["RunThisSkillAI"] = ActionGroup.AI,
			["AchievementClearProgress"] = ActionGroup.Progress,
			["AchievementIncrement"] = ActionGroup.Progress,
			["AdventureSummaryIncrement"] = ActionGroup.Progress,
			["UseThing"] = ActionGroup.Progress,
			["Debug"] = ActionGroup.Debug,
			["DebugGolemize"] = ActionGroup.Debug,
			["DebugRange"] = ActionGroup.Debug,
			["PauseUnity"] = ActionGroup.Debug
		};

		/// <summary>The ability events the game never sends, each with the event to use instead (null: none of the ability's own).</summary>
		public static readonly IReadOnlyDictionary<string, string> AbilityNeverSent = new Dictionary<string, string>
		{
			["OnAttackStart"] = "OnAbilityStart",
			["OnAttackAction"] = "OnAbilityAction",
			["OnAttacked"] = null
		};

		/// <summary>The modifier events the game never sends, each with the event to use instead (null: none).</summary>
		public static readonly IReadOnlyDictionary<string, string> ModifierNeverSent = new Dictionary<string, string>
		{
			["OnAbilityEnd"] = null,
			["OnAttackStart"] = "OnAbilityStart",
			["OnAttackAction"] = "OnAbilityAction",
			["OnAttackEnd"] = null,
			["OnAttacked"] = "OnPostHit",
			["OnPreAttack"] = "OnPreHit",
			["OnPostAttack"] = "OnPostHit",
			["OnAttack"] = "OnHitStart",
			["OnUnitMoved"] = "OnUnitEnteredNode",
			["OnHitPreResultGlobal"] = "OnHitPreResult"
		};

		/// <summary>The prefix of a switched-off action's or event's name (kept in the file, not run).</summary>
		public const string Off = "#";

		/// <summary>The prefix of a named AI brain field.</summary>
		public const string BrainPrefix = "AIBrain";

		/// <summary>The ability's own field the AI is in.</summary>
		public const string AiField = "AIConfigB";

		/// <summary>The ability's values' field.</summary>
		public const string ValuesField = "AbilitySpecial";

		/// <summary>The ability's modifiers' field.</summary>
		public const string ModifiersField = "Modifiers";

		/// <summary>The field naming the ability it inherits.</summary>
		public const string ParentField = "InheritsFrom";

		/// <summary>The AbilitySpecial value types.</summary>
		public static readonly IReadOnlyList<string> ValueTypes = new[] { "FIELD_FLOAT", "FIELD_INTEGER", "FIELD_EXPRESSION", "FIELD_STRING" };

		/// <summary>Fields the game's own abilities hold that the parser doesn't read (kept, flagged).</summary>
		public static readonly IReadOnlyList<string> Unread = new[] { "AbilityPreWarm" };

		private AdvancedFormat()
		{
		}

		/// <summary>The format of the content set in use (ContentSet.Current): made from a new game parser with the actions and expression functions that set's mods' C# registers (ContentRegistry), kept per set of those names, so a mod's C# action is known wherever its content is in use however early a format was first asked for.</summary>
		public static AdvancedFormat Current
		{
			get
			{
				IReadOnlyDictionary<string, Func<ParseConfig>> actions;
				IReadOnlyDictionary<string, Type> functions;
				try
				{
					actions = ContentRegistry.AbilityActionTypes;
					functions = ContentRegistry.ExpressionFunctionTypes;
				}
				catch (Exception)
				{
					return current ?? (current = Make(new AbilityParser()));
				}
				if (current != null && ReferenceEquals(actions, seenActions) && ReferenceEquals(functions, seenFunctions))
				{
					return current;
				}
				string key = string.Join("|", actions.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => a.Key + "@" + AssemblyOf(a.Value))) + "#" + string.Join("|", functions.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key + "@" + f.Value?.Assembly.FullName));
				if (!Made.TryGetValue(key, out AdvancedFormat format))
				{
					format = Make(new AbilityParser());
					Made[key] = format;
				}
				current = format;
				seenActions = actions;
				seenFunctions = functions;
				return current;
			}
		}

		/// <summary>The assembly a registered action's class is in (each compile of a mod's C# is a new one, so a format is made again when its parameters may have changed), or "" when its config can't be read.</summary>
		private static string AssemblyOf(Func<ParseConfig> config)
		{
			try
			{
				return config?.Invoke()?.type?.Assembly.FullName ?? "";
			}
			catch (Exception)
			{
				return "";
			}
		}

		/// <summary>Makes the formats again on the next ask.</summary>
		public static void Forget()
		{
			current = null;
			seenActions = null;
			seenFunctions = null;
			Made.Clear();
		}

		/// <summary>Every action, by name, in name order.</summary>
		public IReadOnlyDictionary<string, ActionSpec> Actions { get; private set; }

		/// <summary>The parser's other objects (UnitTargetHelper, ...), by name.</summary>
		public IReadOnlyDictionary<string, ActionSpec> Objects { get; private set; }

		/// <summary>An ability's fields (not its events, values, modifiers or AI), in the order the settings show them.</summary>
		public IReadOnlyList<(ParamSpec field, FieldSection section)> AbilityFields { get; private set; }

		/// <summary>A modifier's fields (not its events), in the order its part shows them.</summary>
		public IReadOnlyList<ParamSpec> ModifierFields { get; private set; }

		/// <summary>The events an ability may have, in the game's order.</summary>
		public IReadOnlyList<string> AbilityEvents { get; private set; }

		/// <summary>The events a modifier may have, in the game's order.</summary>
		public IReadOnlyList<string> ModifierEvents { get; private set; }

		/// <summary>The values of each flag or enum the format names, by its name (AbilityBehavior, TeamFilter, ...).</summary>
		public IReadOnlyDictionary<string, IReadOnlyList<string>> Enums { get; private set; }

		/// <summary>The enums expressions name with @Name(VALUE), by name.</summary>
		public IReadOnlyCollection<string> ExpressionEnums { get; private set; }

		/// <summary>The functions expressions may call, in name order.</summary>
		public IReadOnlyList<string> Functions { get; private set; }

		/// <summary>The game's parser the format was made from (kept to read expressions and abilities as the game does).</summary>
		public AbilityParser Parser { get; private set; }

		/// <summary>An action by name (a switched-off one's too), or null.</summary>
		public ActionSpec Action(string name)
		{
			if (name == null)
			{
				return null;
			}
			string plain = name.StartsWith(Off, StringComparison.Ordinal) ? name.Substring(Off.Length) : name;
			return Actions.TryGetValue(plain, out ActionSpec spec) ? spec : null;
		}

		/// <summary>An ability field by name, or null.</summary>
		public ParamSpec AbilityField(string name)
		{
			return AbilityFields.Where(f => f.field.Name == name).Select(f => f.field).FirstOrDefault();
		}

		/// <summary>A modifier field by name, or null.</summary>
		public ParamSpec ModifierField(string name)
		{
			return ModifierFields.FirstOrDefault(f => f.Name == name);
		}

		/// <summary>Whether a key of an ability or a modifier is an event's (it starts with On, as the parser reads events).</summary>
		public static bool IsEventName(string key)
		{
			string plain = key != null && key.StartsWith(Off, StringComparison.Ordinal) ? key.Substring(Off.Length) : key;
			return plain != null && plain.Length >= 3 && plain.StartsWith("On", StringComparison.Ordinal);
		}

		/// <summary>The parameters of a C# action type CallFunction names (its GetParseConfig's, as the parser reads them), or null when no loaded type of that name has one.</summary>
		public IReadOnlyList<ParamSpec> FunctionParams(string typeName)
		{
			if (string.IsNullOrWhiteSpace(typeName))
			{
				return null;
			}
			try
			{
				Type type = Type.GetType(typeName) ?? AppDomain.CurrentDomain.GetAssemblies().Select(a => SafeType(a, typeName)).FirstOrDefault(t => t != null);
				MethodInfo method = type?.GetMethod("GetParseConfig", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy);
				ParseConfig config = method?.Invoke(null, new object[0]) as ParseConfig;
				return config == null ? null : ParamsOf(config);
			}
			catch (Exception)
			{
				return null;
			}
		}

		private static Type SafeType(Assembly assembly, string name)
		{
			try
			{
				return assembly.GetType(name);
			}
			catch (Exception)
			{
				return null;
			}
		}

		private Lokr.Studio.Scripts.ScriptResult declaredFrom;

		private AdvancedFormat declaredMade;

		/// <summary>This format with the actions a mod's C# declares that it doesn't know (its script doesn't compile, or the content hasn't loaded it): each with the parameters its GetParseConfig writes out (ScriptAction.Config), its description, in the mods' group, Declared; itself when the result adds none (kept for the same result, so it is cheap to ask again).</summary>
		public AdvancedFormat WithDeclared(Lokr.Studio.Scripts.ScriptResult result)
		{
			List<Lokr.Studio.Scripts.ScriptAction> missing = result?.Actions.Where(a => a.Config != null && !string.IsNullOrEmpty(a.Name) && !Actions.ContainsKey(a.Name) && !Objects.ContainsKey(a.Name)).ToList();
			if (missing == null || missing.Count == 0)
			{
				return this;
			}
			if (ReferenceEquals(result, declaredFrom) && declaredMade != null)
			{
				return declaredMade;
			}
			Dictionary<string, ActionSpec> actions = new Dictionary<string, ActionSpec>(Actions.ToDictionary(a => a.Key, a => a.Value), StringComparer.Ordinal);
			foreach (Lokr.Studio.Scripts.ScriptAction action in missing)
			{
				actions[action.Name] = DeclaredSpec(action.Name, action.Config);
			}
			declaredMade = new AdvancedFormat
			{
				Parser = Parser,
				Actions = actions.OrderBy(a => a.Key, StringComparer.Ordinal).ToDictionary(a => a.Key, a => a.Value, StringComparer.Ordinal),
				Objects = Objects,
				AbilityFields = AbilityFields,
				ModifierFields = ModifierFields,
				AbilityEvents = AbilityEvents,
				ModifierEvents = ModifierEvents,
				Enums = Enums,
				ExpressionEnums = ExpressionEnums,
				Functions = Functions
			};
			declaredFrom = result;
			return declaredMade;
		}

		/// <summary>An action a mod's script declares, as its parameters are written there (a parser config read from the source): its parameters with their descriptions, in the mods' group, Declared.</summary>
		public static ActionSpec DeclaredSpec(string name, ParseConfig config)
		{
			ActionSpec spec = new ActionSpec { Name = name, Params = ParamsOf(config), Group = ActionGroup.Mods, FromMod = true, Declared = true };
			foreach (ParamSpec param in spec.Params)
			{
				param.Description = config.parameters != null && config.parameters.TryGetValue(param.Name, out ParseConfig declared) && !string.IsNullOrWhiteSpace(declared.description) ? declared.description : null;
			}
			return spec;
		}

		/// <summary>The format read from a game parser's tables.</summary>
		public static AdvancedFormat Make(AbilityParser parser)
		{
			AdvancedFormat format = new AdvancedFormat { Parser = parser };
			Dictionary<string, ActionSpec> actions = new Dictionary<string, ActionSpec>(StringComparer.Ordinal);
			Dictionary<string, ActionSpec> objects = new Dictionary<string, ActionSpec>(StringComparer.Ordinal);
			foreach (KeyValuePair<string, ParseConfig> config in parser.genericClassConfigs.OrderBy(c => c.Key, StringComparer.Ordinal))
			{
				bool action = config.Value.type != null && typeof(AbilityAction).IsAssignableFrom(config.Value.type);
				ActionSpec spec = new ActionSpec
				{
					Name = config.Key,
					Params = ParamsOf(config.Value),
					Group = Groups.TryGetValue(config.Key, out ActionGroup group) ? group : ActionGroup.Mods,
					FromMod = action && !Groups.ContainsKey(config.Key)
				};
				if (spec.FromMod)
				{
					foreach (ParamSpec param in spec.Params)
					{
						param.Description = config.Value.parameters != null && config.Value.parameters.TryGetValue(param.Name, out ParseConfig declared) && !string.IsNullOrWhiteSpace(declared.description) ? declared.description : null;
					}
				}
				(action ? actions : objects)[config.Key] = spec;
			}
			foreach (KeyValuePair<string, NameKind> named in ParamNames)
			{
				string[] parts = named.Key.Split('.');
				if (actions.TryGetValue(parts[0], out ActionSpec owner) && owner.Param(parts[1]) is ParamSpec param)
				{
					param.Names = named.Value;
				}
			}
			format.Actions = actions;
			format.Objects = objects;
			format.Enums = EnumsOf(parser);
			format.ExpressionEnums = parser.enumTypes.Keys.ToList();
			format.Functions = parser.expressionFunctions.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
			format.AbilityEvents = Ironhide.Legends.Model.Game.Units.Abilities.AbilityEvents.allEvents.ToList();
			format.ModifierEvents = Ironhide.Legends.Model.Game.Units.Abilities.ModifierEvents.allEvents.ToList();
			format.AbilityFields = new List<(ParamSpec, FieldSection)>
			{
				(Flags("AbilityBehavior", typeof(AbilityBehavior), null, false), FieldSection.Use),
				(Flags("AbilityTeamFilter", typeof(TeamFilter), null, false), FieldSection.Use),
				(Flags("AbilityTargetFilterFlags", typeof(UnitFilter.UnitFilterFlag), "NONE", true), FieldSection.Use),
				(Field("AbilityCustomTargetFilter", ParamKind.Expression, null, true), FieldSection.Use),
				(Field("AbilityCanExecute", ParamKind.Expression, null, true), FieldSection.Use),
				(Field("HitChanceModifier", ParamKind.Number, "0", true), FieldSection.Use),
				(Field("AbilityShowDetailFilter", ParamKind.Expression, "1", true), FieldSection.Use),
				(Field("AbilityCastRange", ParamKind.Expression, null, false), FieldSection.Reach),
				(Field("AbilityCastMinRange", ParamKind.Expression, "0", true), FieldSection.Reach),
				(Flags("AbilityAOEKind", typeof(AOEKind), null, false), FieldSection.Area),
				(Field("AbilityAOERange", ParamKind.Expression, null, false), FieldSection.Area),
				(Field("AbilityAOEMinRange", ParamKind.Expression, "0", true), FieldSection.Area),
				(Field("AbilityAOEWidth", ParamKind.Expression, null, false), FieldSection.Area),
				(Flags("AbilityAOETeamFilter", typeof(TeamFilter), null, true), FieldSection.Area),
				(Field("AbilityAOECenterOnCaster", ParamKind.Switch, "0", true), FieldSection.Area),
				(Field("AbilityAOEAffectsCaster", ParamKind.Switch, "0", true), FieldSection.Area),
				(Field("AbilityAOECustomTargetFilter", ParamKind.Expression, null, true), FieldSection.Area),
				(Field("AbilityCooldown", ParamKind.Expression, null, false), FieldSection.Timing),
				(Field("AbilityPrewarmCooldown", ParamKind.Expression, "0", true), FieldSection.Timing),
				(Field("AbilityAPCost", ParamKind.Expression, null, false), FieldSection.Timing),
				(Field("AnimationID", ParamKind.Text, null, false, NameKind.Animation), FieldSection.Look),
				(Field("CastFXId", ParamKind.Text, null, true, NameKind.Effect), FieldSection.Look),
				(Field("Icon", ParamKind.Text, null, true, NameKind.Icon), FieldSection.Look),
				(Field("LocalizationId", ParamKind.Text, null, true), FieldSection.Text),
				(Field(ParentField, ParamKind.Text, null, true, NameKind.Ability), FieldSection.Text)
			};
			format.ModifierFields = new List<ParamSpec>
			{
				Field("Passive", ParamKind.Switch, "0", true),
				Field("Icon", ParamKind.Text, null, true, NameKind.Icon),
				Field("IconPriority", ParamKind.Number, null, true),
				Field("LocalizationId", ParamKind.Text, null, true),
				Field("EffectName", ParamKind.Text, null, true, NameKind.Effect),
				Field("PropertiesAdd", ParamKind.StatTable, null, true, NameKind.Stat),
				Field("PropertiesMult", ParamKind.StatTable, null, true, NameKind.Stat),
				Field("States", ParamKind.StateTable, null, true, NameKind.State),
				Field("Tags", ParamKind.CommaList, null, true),
				Field("AutoRemoveTags", ParamKind.CommaList, null, true),
				Field("AutoRemoveModifierIds", ParamKind.CommaList, null, true, NameKind.Modifier),
				Field("IncompatibleStates", ParamKind.CommaList, null, true, NameKind.State),
				Field("IncompatibleIcon", ParamKind.Text, null, true, NameKind.Icon),
				Field("AnimationOverride", ParamKind.Text, null, true, NameKind.Animation),
				Field("AnimationOverridePriority", ParamKind.Number, "1", true),
				Field("StayOnDeath", ParamKind.Switch, "0", true),
				Field("MapMapping", ParamKind.Text, null, true)
			};
			return format;
		}

		private static ParamSpec Field(string name, ParamKind kind, string defaultValue, bool optional, NameKind names = NameKind.None)
		{
			return new ParamSpec { Name = name, Kind = kind, Default = defaultValue, Optional = optional, Names = names };
		}

		private static ParamSpec Flags(string name, Type type, string defaultValue, bool optional)
		{
			return new ParamSpec { Name = name, Kind = ParamKind.Flags, EnumName = type.Name, Values = Enum.GetNames(type), Combines = type.IsDefined(typeof(FlagsAttribute), false), Default = defaultValue, Optional = optional };
		}

		/// <summary>A parser config's parameters as specs, in its order.</summary>
		private static List<ParamSpec> ParamsOf(ParseConfig config)
		{
			List<ParamSpec> specs = new List<ParamSpec>();
			foreach (KeyValuePair<string, ParseConfig> parameter in config.parameters ?? new Dictionary<string, ParseConfig>())
			{
				ParseConfig value = parameter.Value;
				ParamSpec spec = new ParamSpec { Name = parameter.Key, Default = value.defaultValue, Optional = value.optional, Names = NamesOf(parameter.Key) };
				switch (value.kind)
				{
					case "GENERIC_EXPRESSION":
						spec.Kind = ParamKind.Expression;
						break;
					case "STRING_EXPRESSION":
						spec.Kind = ParamKind.Text;
						break;
					case "ENUM_EXPRESSION":
						spec.Kind = ParamKind.Flags;
						if (value.extraParams != null && value.extraParams.Count > 0 && value.extraParams[0] is Type type && type.IsEnum)
						{
							spec.EnumName = type.Name;
							spec.Values = Enum.GetNames(type);
							spec.Combines = type.IsDefined(typeof(FlagsAttribute), false);
						}
						break;
					case "GENERIC_OBJECT_EXPRESSION":
						spec.Kind = ParamKind.Object;
						spec.ObjectName = value.extraParams != null && value.extraParams.Count > 0 ? value.extraParams[0] as string : null;
						break;
					case "ACTION_LIST":
					case "ACTION_LIST_EXPRESSION":
						spec.Kind = ParamKind.Actions;
						break;
					case "EVENT_HANDLERS_EXPRESSION":
						spec.Kind = ParamKind.Events;
						break;
					case "CUSTOM_PARAMS_EXPRESSION":
						spec.Kind = ParamKind.Params;
						break;
					case "HOOK_NAME":
						spec.Kind = ParamKind.Hook;
						spec.Names = NameKind.Hook;
						break;
					case "REFLECTION_ACTION_EXPRESSION":
						spec.Kind = ParamKind.CSharpType;
						spec.Names = NameKind.Function;
						break;
					default:
						spec.Kind = ParamKind.Json;
						break;
				}
				if (spec.Kind == ParamKind.Expression && spec.Names == NameKind.None && Targets.Contains(parameter.Key))
				{
					spec.Names = NameKind.Target;
				}
				specs.Add(spec);
			}
			return specs;
		}

		/// <summary>Parameters of one action naming something by a name other actions' parameters of that name don't ("Action.Param").</summary>
		private static readonly Dictionary<string, NameKind> ParamNames = new Dictionary<string, NameKind>(StringComparer.Ordinal)
		{
			["Hit.Tags"] = NameKind.HitTags,
			["QueueHit.Tags"] = NameKind.HitTags,
			["AddHitTag.Tag"] = NameKind.HitTag,
			["AchievementIncrement.Achievement"] = NameKind.Achievement,
			["AchievementClearProgress.Achievement"] = NameKind.Achievement,
			["AdventureSummaryIncrement.Id"] = NameKind.Summary,
			["QueueCinematic.Cinematic"] = NameKind.Cinematic,
			["TrackingProjectile.TargetAttach"] = NameKind.Point
		};

		/// <summary>Parameter names that hold a unit or a hex by %name.</summary>
		private static readonly HashSet<string> Targets = new HashSet<string> { "Target", "Source", "Unit", "AttackTarget", "Center", "Origin", "End", "Position", "SourcePos", "TargetPos", "LookAt", "Hexa", "Hex", "From", "To", "Object" };

		/// <summary>What a parameter of this name names, as the game's abilities use it.</summary>
		private static NameKind NamesOf(string name)
		{
			switch (name)
			{
				case "Animation":
				case "BaseAnimationId":
				case "NewAnimation":
					return NameKind.Animation;
				case "EffectName":
					return NameKind.Effect;
				case "Icon":
					return NameKind.Icon;
				case "ModifierName":
					return NameKind.Modifier;
				case "Model":
					return NameKind.Projectile;
				case "UnitName":
					return NameKind.Unit;
				case "Skill":
					return NameKind.Ability;
				case "Stat":
					return NameKind.Stat;
				case "State":
					return NameKind.State;
				case "Sound":
					return NameKind.Sound;
				case "BrainId":
					return NameKind.Brain;
				default:
					return NameKind.None;
			}
		}

		/// <summary>The values of every enum the parser's parameters, its named enums and the ability fields choose from.</summary>
		private static Dictionary<string, IReadOnlyList<string>> EnumsOf(AbilityParser parser)
		{
			Dictionary<string, IReadOnlyList<string>> enums = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
			foreach (Type type in parser.enumTypes.Values.Concat(new[] { typeof(AbilityBehavior), typeof(TeamFilter), typeof(AOEKind), typeof(UnitFilter.UnitFilterFlag), typeof(DamageType), typeof(UnitGroup) }))
			{
				enums[type.Name] = Enum.GetNames(type);
			}
			foreach (ParseConfig config in parser.genericClassConfigs.Values.SelectMany(c => c.parameters?.Values ?? Enumerable.Empty<ParseConfig>()))
			{
				if (config.kind == "ENUM_EXPRESSION" && config.extraParams != null && config.extraParams.Count > 0 && config.extraParams[0] is Type type && type.IsEnum)
				{
					enums[type.Name] = Enum.GetNames(type);
				}
			}
			return enums;
		}
	}
}
