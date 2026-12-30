using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Lokr.Studio.Abilities.Advanced;

namespace Lokr.Studio.Abilities
{
	/// <summary>An ability draft as the game's ability JSON (abilities/&lt;id&gt;.json in a mod, the same for the moddable game and the Steam game's loader) and back: Write makes the JSON of a draft (its values in AbilitySpecial, an expression read as expr(%name), a shot's values passed to its projectile's Params, its own statuses as Modifiers, its kept fields after); Read makes a draft of JSON the draft models (read, written again and compared as the game reads them), and keeps any other ability untouched as an advanced draft (Original), written back as it was. Docs: reconstructed-project/docs/modding/ability-unit-json.md.</summary>
	public static partial class AbilityJson
	{
		/// <summary>Fields the draft doesn't model that are kept as they are, written after its own: its AI and display settings.</summary>
		public static readonly IReadOnlyList<string> KeptFields = new[] { "AIConfigB", "AbilityShowDetailFilter", "HitChanceModifier", "AbilityPrewarmCooldown", "AbilityPreWarm" };

		/// <summary>The prefix of named AI brains, kept as they are.</summary>
		public const string BrainPrefix = "AIBrain";

		/// <summary>The game's modifiers for the statuses it has (the shared ones every ability applies by name).</summary>
		public static readonly IReadOnlyDictionary<StatusKind, string> GameModifiers = new Dictionary<StatusKind, string>
		{
			[StatusKind.Stun] = "modifier_stunned",
			[StatusKind.Burn] = "modifier_burning",
			[StatusKind.Poison] = "modifier_new_poison",
			[StatusKind.Bleed] = "modifier_new_bleeding",
			[StatusKind.Root] = "modifier_rooted",
			[StatusKind.Sleep] = "modifier_asleep",
			[StatusKind.Freeze] = "modifier_new_freeze"
		};

		private static readonly string[] OwnFields =
		{
			"AbilityBehavior", "AbilityTeamFilter", "AbilityCastRange", "AbilityCastMinRange", "AbilityAOETeamFilter", "AbilityAOERange", "AbilityAOEKind", "AbilityAOEWidth",
			"AbilityAOECenterOnCaster", "AbilityAOEAffectsCaster", "AbilityCooldown", "AbilityAPCost", "AnimationID", "CastFXId", "Icon", "LocalizationId", "AbilitySpecial",
			"OnAbilityAction", "OnProjectileHitUnit", "Modifiers"
		};

		private const string AttackDamage = "stat(%CASTER, #attackDamage)";

		private const string MeleeRange = "stat(%CASTER, #meleeRange)";

		private const string RangedRange = "stat(%CASTER, #rangedAttackRange)";

		private const string RangedMinRange = "stat(%CASTER, #rangedAttackMinRange)";

		private const string AttackCost = "stat(%CASTER, #attackCostAP)";

		private static readonly HashSet<string> ModelledFlags = new HashSet<string> { "MELEE", "UNIT_TARGET", "POINT_TARGET", "AOE", "POSITIVE_EFFECT", "NEGATIVE_EFFECT", "NEEDS_CLEAR_TERRAIN", "HAS_CHANCE_TO_HIT", "PASSIVE" };

		private const string Iterator = "#newTarget";

		private static readonly Regex Reference = new Regex("%([A-Za-z_][A-Za-z0-9_]*)");

		private static readonly Regex Flags = new Regex("^\\s*[A-Z_]+(\\s*\\|\\s*[A-Z_]+)*\\s*$");

		/// <summary>The ability's JSON object (the value under its id): for an advanced draft its Original, untouched.</summary>
		public static OrderedJson Write(AbilityDraft draft)
		{
			if (draft.IsAdvanced)
			{
				return draft.Original;
			}
			return AbilitySounds.Add(new Writer(draft).Ability(), draft);
		}

		/// <summary>A file of these abilities ({"id": {...}, ...}), each advanced one as the text it was read from.</summary>
		public static string File(IEnumerable<AbilityDraft> drafts)
		{
			StringBuilder text = new StringBuilder("{\n");
			List<AbilityDraft> all = drafts.ToList();
			for (int i = 0; i < all.Count; i++)
			{
				text.Append('\t').Append(OrderedJson.String(all[i].Id)).Append(": ");
				if (all[i].IsAdvanced && all[i].Original.Raw != null)
				{
					text.Append(all[i].Original.Raw);
				}
				else
				{
					Write(all[i]).Write(text, 1);
				}
				text.Append(i + 1 < all.Count ? ",\n" : "\n");
			}
			return text.Append("}\n").ToString();
		}

		/// <summary>A file of one ability.</summary>
		public static string File(AbilityDraft draft)
		{
			return File(new[] { draft });
		}

		/// <summary>A push's or pull's hexes as older programs named the value ("distance", "distance2", ...: "tan" inside it is a maths word to the game's formula reader, which complains in its log each time it reads it); read, such a name is dropped so the hexes are written under the new name (hexes, hexes2, ...).</summary>
		private static readonly Regex OldName = new Regex("^distance[2-4]?(_[0-9]+)?$");

		/// <summary>Whether a value's name is one older programs wrote for a push's or pull's hexes (OldName).</summary>
		public static bool IsOldName(string name)
		{
			return name != null && OldName.IsMatch(name);
		}

		/// <summary>Every ability in a file's text, each a draft (advanced where the draft doesn't model it). Throws FormatException for text that isn't a JSON object.</summary>
		public static List<AbilityDraft> Read(string fileText)
		{
			OrderedJson root = OrderedJson.Parse(fileText);
			if (!root.IsObject)
			{
				throw new FormatException("an ability file is an object of abilities by id");
			}
			return root.Members.Where(m => m.Value.IsObject).Select(m => Read(m.Key, m.Value)).ToList();
		}

		/// <summary>A draft of one ability's JSON object: its sounds as it is used and as it strikes taken out first (AbilitySounds), then read as ReadPlain does; an advanced one keeps the object as it was, sounds and all.</summary>
		public static AbilityDraft Read(string id, OrderedJson ability)
		{
			OrderedJson plain = AbilitySounds.Strip(ability, out string useSound, out string hitSound);
			AbilityDraft draft = ReadPlain(id, plain);
			if (draft.IsAdvanced)
			{
				draft.Original = ability;
			}
			draft.UseSound = useSound;
			draft.HitSound = hitSound;
			return draft;
		}

		/// <summary>How an ability's JSON object is aimed, as its settings say whatever else it holds (the sentence's forms: an area from its user along a line or cone, an area round its user when it reaches no further, an area on a hex, a hex alone for POINT_TARGET, itself when it reaches no further, else one unit) and whether it is for its user's side (its team filter, its area's for an area, TEAM_FRIENDLY).</summary>
		public static (AbilityForm form, bool allies) AimOf(string id, OrderedJson ability)
		{
			return new Reader(id ?? "", ability ?? OrderedJson.Object()).Aim();
		}

		/// <summary>A draft of one ability's JSON object: modelled when the draft written again is the same ability as the game reads it, else advanced (Original set, with why), its simple fields (icon, animation, cooldown, ...) read either way for its checks.</summary>
		private static AbilityDraft ReadPlain(string id, OrderedJson ability)
		{
			Reader reader = new Reader(id, ability);
			AbilityDraft draft = reader.Draft();
			if (draft.AdvancedBecause.Count == 0)
			{
				try
				{
					OrderedJson written = new Writer(draft).Ability();
					if (!Same(Without(ability, draft), Without(written, draft)))
					{
						draft.AdvancedBecause.Add("differs");
					}
					else
					{
						Dictionary<string, (string type, OrderedJson value)> theirs = Specials(ability);
						string writtenText = written.ToString();
						foreach (string name in theirs.Keys.Except(Specials(written).Keys))
						{
							if (draft.NamesMadeSafe && IsOldName(name) && !Regex.IsMatch(writtenText, "%" + Regex.Escape(name) + "(?![A-Za-z0-9_])"))
							{
								continue;
							}
							draft.KeptValues.Add((name, theirs[name].type, theirs[name].value));
						}
					}
				}
				catch (Exception exception)
				{
					draft.AdvancedBecause.Add("unwritable:" + exception.GetType().Name);
				}
			}
			if (draft.AdvancedBecause.Count > 0)
			{
				draft.Original = ability;
			}
			return draft;
		}

		/// <summary>The AbilitySpecial name each of a draft's amounts is written under, by its place (0 the main effect, 1 to 3 the following ones): the names a description's {placeholders} use for the game to fill.</summary>
		public static IReadOnlyDictionary<int, string> AmountNames(AbilityDraft draft)
		{
			Writer writer = new Writer(draft);
			writer.Ability();
			return writer.AmountNames;
		}

		/// <summary>The AbilitySpecial names of a draft's spread amounts' least and most, by place.</summary>
		public static IReadOnlyDictionary<int, (string least, string most)> AmountRanges(AbilityDraft draft)
		{
			Writer writer = new Writer(draft);
			writer.Ability();
			return writer.AmountRanges;
		}

		/// <summary>Whether two abilities' JSON objects are the same ability as the game reads them: their AbilitySpecial values put in where they are read (%name, expr(%name)), then compared with keys in any order, numbers by value, expressions without spaces and flags in any order.</summary>
		public static bool Same(OrderedJson a, OrderedJson b)
		{
			return Normalised(a).SameAs(Normalised(b));
		}

		/// <summary>An ability's JSON object as Same compares it.</summary>
		public static OrderedJson Normalised(OrderedJson ability)
		{
			Dictionary<string, (string type, OrderedJson value)> specials = Specials(ability);
			OrderedJson copy = ability.Clone();
			copy.Remove("AbilitySpecial");
			return Normalise(copy, specials);
		}

		/// <summary>An ability's AbilitySpecial values by name: their var_type and value.</summary>
		public static Dictionary<string, (string type, OrderedJson value)> Specials(OrderedJson ability)
		{
			Dictionary<string, (string, OrderedJson)> specials = new Dictionary<string, (string, OrderedJson)>(StringComparer.Ordinal);
			OrderedJson table = ability?["AbilitySpecial"];
			foreach (KeyValuePair<string, OrderedJson> entry in table?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>())
			{
				string type = entry.Value["var_type"]?.Text ?? "FIELD_FLOAT";
				foreach (KeyValuePair<string, OrderedJson> value in entry.Value.Members.Where(m => m.Key != "var_type"))
				{
					specials[value.Key] = (type, value.Value);
				}
			}
			return specials;
		}

		/// <summary>An ability's JSON without the fields a draft keeps as they are.</summary>
		private static OrderedJson Without(OrderedJson ability, AbilityDraft draft)
		{
			OrderedJson copy = ability.Clone();
			foreach (KeyValuePair<string, OrderedJson> kept in draft.Kept)
			{
				copy.Remove(kept.Key);
			}
			return copy;
		}

		/// <summary>Whether a field is one a draft keeps as it is.</summary>
		private static bool IsKept(string key)
		{
			return KeptFields.Contains(key) || key.StartsWith(BrainPrefix, StringComparison.Ordinal);
		}

		private static OrderedJson Normalise(OrderedJson value, Dictionary<string, (string type, OrderedJson value)> specials)
		{
			switch (value.Kind)
			{
				case OrderedJson.Kinds.Object:
					OrderedJson sorted = OrderedJson.Object();
					foreach (KeyValuePair<string, OrderedJson> member in value.Members.OrderBy(m => m.Key, StringComparer.Ordinal))
					{
						sorted.Set(member.Key, Normalise(member.Value, specials));
					}
					return sorted;
				case OrderedJson.Kinds.Array:
					return OrderedJson.Array(value.Items.Select(i => Normalise(i, specials)).ToArray());
				case OrderedJson.Kinds.Number:
					return OrderedJson.Of(value.Number);
				case OrderedJson.Kinds.String:
					return Expression(Inline(value.Text, specials));
				default:
					return value;
			}
		}

		/// <summary>An expression's text with the AbilitySpecial values it reads put in: expr(%name) for any, %name for a number (a formula read as %name is the game's 0, so it stays as it is).</summary>
		private static string Inline(string text, Dictionary<string, (string type, OrderedJson value)> specials)
		{
			string result = text;
			for (int pass = 0; pass < 5; pass++)
			{
				string before = result;
				result = Regex.Replace(result, "expr\\(\\s*%([A-Za-z_][A-Za-z0-9_]*)\\s*\\)", m => specials.TryGetValue(m.Groups[1].Value, out (string type, OrderedJson value) special) ? "(" + TextOf(special.value) + ")" : m.Value);
				result = Reference.Replace(result, m => specials.TryGetValue(m.Groups[1].Value, out (string type, OrderedJson value) special) && Numeric(special.type) ? "(" + TextOf(special.value) + ")" : m.Value);
				if (result == before)
				{
					break;
				}
			}
			return result;
		}

		/// <summary>A string as Same compares it: spaces taken out, outer brackets that wrap all of it taken off, a number as a number, flags sorted.</summary>
		private static OrderedJson Expression(string text)
		{
			if (Flags.IsMatch(text) && text.Contains("|"))
			{
				return OrderedJson.String(string.Join("|", text.Split('|').Select(f => f.Trim()).OrderBy(f => f, StringComparer.Ordinal)));
			}
			string compact = Regex.Replace(text, "\\s+", "");
			while (compact.Length > 1 && compact[0] == '(' && Closing(compact, 0) == compact.Length - 1)
			{
				compact = compact.Substring(1, compact.Length - 2);
			}
			return double.TryParse(compact, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? OrderedJson.Of(number) : OrderedJson.String(compact);
		}

		/// <summary>Where the bracket opening at start closes, or -1.</summary>
		private static int Closing(string text, int start)
		{
			int depth = 0;
			for (int i = start; i < text.Length; i++)
			{
				depth += text[i] == '(' ? 1 : text[i] == ')' ? -1 : 0;
				if (depth == 0)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>A value's text as an expression reads it.</summary>
		private static string TextOf(OrderedJson value)
		{
			return value.IsNumber ? value.Number.ToString("R", CultureInfo.InvariantCulture) : value.Text ?? "";
		}

		/// <summary>Where a pull's knockback is pushed away from: the hex beyond the unit pulled, seen from the ability's user, so it moves toward its user.</summary>
		private static string PullCenter(string unit, string caster)
		{
			return "hexPosition(hexNeighbour(unitHex(" + unit + "), unitHex(" + caster + "), 3))";
		}

		/// <summary>Whether an AbilitySpecial var_type holds a plain number, which %name reads (a FIELD_EXPRESSION read as %name is the game's 0).</summary>
		private static bool Numeric(string type)
		{
			return type == "FIELD_FLOAT" || type == "FIELD_INTEGER";
		}

		/// <summary>The id of an ability's own modifier for a status it defines itself (Slow, Shield, DamageUp, ArmorUp): &lt;id&gt;_&lt;status&gt;, then _2, _3, ... for the effect at that place.</summary>
		public static string OwnModifier(string abilityId, StatusKind status, int place)
		{
			return abilityId + "_" + OwnName(status) + (place > 0 ? "_" + (place + 1) : "");
		}

		/// <summary>A status's part of an own modifier's id.</summary>
		private static string OwnName(StatusKind status)
		{
			switch (status)
			{
				case StatusKind.Slow:
					return "slow";
				case StatusKind.Shield:
					return "shield";
				case StatusKind.DamageUp:
					return "damage_up";
				default:
					return "armor_up";
			}
		}

		/// <summary>The game modifier's id for a status the game has, or the ability's own modifier's.</summary>
		public static string ModifierOf(string abilityId, StatusKind status, int place)
		{
			return GameModifiers.TryGetValue(status, out string id) ? id : OwnModifier(abilityId, status, place);
		}

		/// <summary>The modifier an effect gives: its named one (StatusId), else its status's (ModifierOf).</summary>
		public static string ModifierOf(string abilityId, AbilityEffect effect, int place)
		{
			return !string.IsNullOrEmpty(effect.StatusId) ? effect.StatusId : ModifierOf(abilityId, effect.Status, place);
		}

		/// <summary>Whether a status is written as a modifier of the ability's own (Slow, Shield, DamageUp, ArmorUp, unless named by an id).</summary>
		public static bool OwnStatus(AbilityEffect effect)
		{
			return string.IsNullOrEmpty(effect.StatusId) && !GameModifiers.ContainsKey(effect.Status);
		}

		/// <summary>Whether a text can be a status's modifier id as the sentence names one: a letter or _, then letters, digits and _ (the game reads ModifierName as it is).</summary>
		public static bool NamedStatus(string id)
		{
			return !string.IsNullOrEmpty(id) && Regex.IsMatch(id, "^[A-Za-z_][A-Za-z0-9_]*$");
		}

		/// <summary>Makes one draft's JSON.</summary>
		private sealed partial class Writer
		{
			private readonly AbilityDraft draft;

			private readonly List<(string name, string type, OrderedJson value)> specials = new List<(string, string, OrderedJson)>();

			private readonly OrderedJson modifiers = OrderedJson.Object();

			private OrderedJson projectileParams;

			/// <summary>The AbilitySpecial name each effect's amount was written under, by its place (0 the main effect).</summary>
			public readonly Dictionary<int, string> AmountNames = new Dictionary<int, string>();

			/// <summary>The AbilitySpecial names of each spread amount's least and most, by its place.</summary>
			public readonly Dictionary<int, (string least, string most)> AmountRanges = new Dictionary<int, (string, string)>();

			public Writer(AbilityDraft draft)
			{
				this.draft = draft;
			}

			public OrderedJson Ability()
			{
				if (string.IsNullOrEmpty(draft.Id))
				{
					throw new ArgumentException("an ability needs an id");
				}
				if (draft.Kind == AbilityKind.Passive)
				{
					return PassiveAbility();
				}
				AbilityForm form = draft.Form;
				OrderedJson ability = OrderedJson.Object();
				ability.Set("AbilityBehavior", Behaviour(form) + (draft.CanMiss ? " | HAS_CHANCE_TO_HIT" : ""));
				string team = Team(form);
				if (team != null)
				{
					ability.Set("AbilityTeamFilter", team);
				}
				ability.Set("AbilityCastRange", CastRange(form));
				if (draft.MinReach != 0 && (form == AbilityForm.One || form == AbilityForm.Area || form == AbilityForm.Hex))
				{
					ability.Set("AbilityCastMinRange", draft.MinReach < 0 ? OrderedJson.String(RangedMinRange) : OrderedJson.Of(draft.MinReach));
				}
				if (form == AbilityForm.Area || form == AbilityForm.Around || form == AbilityForm.From)
				{
					ability.Set("AbilityAOETeamFilter", draft.Target == AbilityTarget.EveryAlly ? "TEAM_FRIENDLY" : "TEAM_ENEMY");
					ability.Set("AbilityAOERange", AreaSize());
					ability.Set("AbilityAOEKind", AreaKind());
					if (draft.Area.Shape == AreaShape.Line || draft.Area.Shape == AreaShape.Cone)
					{
						ability.Set("AbilityAOEWidth", AreaWidth());
					}
					ability.Set("AbilityAOECenterOnCaster", form == AbilityForm.From ? 1 : 0);
					ability.Set("AbilityAOEAffectsCaster", form == AbilityForm.Around && draft.Target == AbilityTarget.EveryAlly ? 1 : 0);
				}
				ability.Set("AbilityCooldown", draft.Cooldown);
				ability.Set("AbilityAPCost", draft.ApCost < 0 ? OrderedJson.String(AttackCost) : OrderedJson.Of(draft.ApCost));
				ability.Set("AnimationID", string.IsNullOrEmpty(draft.Animation) ? "Attack" : draft.Animation);
				if (!string.IsNullOrEmpty(draft.CastEffect))
				{
					ability.Set("CastFXId", draft.CastEffect);
				}
				if (!string.IsNullOrEmpty(draft.Icon))
				{
					ability.Set("Icon", draft.Icon);
				}
				if (!string.IsNullOrEmpty(draft.TextId) && draft.TextId != draft.Id)
				{
					ability.Set("LocalizationId", draft.TextId);
				}
				ability.Set("AbilitySpecial", OrderedJson.Object());
				OrderedJson onAction = OrderedJson.Array();
				ability.Set("OnAbilityAction", onAction);
				Actions(form, onAction, ability);
				Repeated(onAction);
				foreach ((string name, string type, OrderedJson value) in draft.KeptValues)
				{
					Add(name, type, value);
				}
				OwnStatuses();
				ability.Set("AbilitySpecial", SpecialTable());
				if (modifiers.Members.Count > 0)
				{
					ability.Set("Modifiers", modifiers);
				}
				foreach (KeyValuePair<string, OrderedJson> kept in draft.Kept)
				{
					ability.Set(kept.Key, kept.Value);
				}
				return ability;
			}

			private string Behaviour(AbilityForm form)
			{
				bool allies = draft.Target == AbilityTarget.EveryAlly || draft.Target == AbilityTarget.OneAlly;
				switch (form)
				{
					case AbilityForm.One:
						if ((draft.Kind == AbilityKind.Strike || draft.Kind == AbilityKind.Push) && draft.Reach.Kind == ReachKind.Adjacent)
						{
							return "MELEE";
						}
						return allies ? "UNIT_TARGET | POSITIVE_EFFECT" : "UNIT_TARGET";
					case AbilityForm.Itself:
						return "UNIT_TARGET | POSITIVE_EFFECT";
					case AbilityForm.Around:
						return allies ? "UNIT_TARGET | AOE | POSITIVE_EFFECT" : "UNIT_TARGET | NEGATIVE_EFFECT | AOE";
					case AbilityForm.Hex:
						return "POINT_TARGET | NEEDS_CLEAR_TERRAIN";
					default:
						return allies ? "POINT_TARGET | AOE | POSITIVE_EFFECT" : "POINT_TARGET | AOE";
				}
			}

			private string Team(AbilityForm form)
			{
				switch (form)
				{
					case AbilityForm.One:
						return draft.Target == AbilityTarget.OneAlly ? "TEAM_FRIENDLY" : "TEAM_ENEMY";
					case AbilityForm.Itself:
					case AbilityForm.Around:
						return "TEAM_FRIENDLY";
					default:
						return null;
				}
			}

			private OrderedJson CastRange(AbilityForm form)
			{
				switch (form)
				{
					case AbilityForm.Itself:
					case AbilityForm.Around:
						return OrderedJson.Of(0);
					case AbilityForm.From:
						return AreaSize();
				}
				switch (draft.Reach.Kind)
				{
					case ReachKind.Adjacent:
						return OrderedJson.String(MeleeRange);
					case ReachKind.AttackRange:
						return OrderedJson.String(RangedRange);
					case ReachKind.Hexes:
						return OrderedJson.String(Number(draft.ReachName ?? "range", draft.Reach.Hexes));
					default:
						return OrderedJson.Of(0);
				}
			}

			private OrderedJson AreaSize()
			{
				return OrderedJson.String(Number(draft.AreaSizeName ?? (draft.Area.Shape == AreaShape.Line ? "length" : "radius"), draft.Area.Size));
			}

			private OrderedJson AreaWidth()
			{
				return OrderedJson.String(Number(draft.AreaWidthName ?? "width", draft.Area.Width));
			}

			private string AreaKind()
			{
				return draft.Area.Shape == AreaShape.Line ? "RANGE_TUNNEL" : draft.Area.Shape == AreaShape.Cone ? "RANGE_CONE" : "RANGE_CIRCLE";
			}

			private void Actions(AbilityForm form, OrderedJson onAction, OrderedJson ability)
			{
				List<(AbilityEffect effect, int place)> effects = draft.Effects.Select((e, i) => (e, draft.Main != null ? i : i + 1)).ToList();
				switch (draft.Kind)
				{
					case AbilityKind.Shoot:
						projectileParams = OrderedJson.Object();
						OrderedJson projectile = OrderedJson.Object()
							.Set("Target", "%TARGET")
							.Set("SourcePos", "unitPosition(%SOURCE, #CastPoint)")
							.Set("TargetPos", "unitPosition(%TARGET, #Chest)")
							.Set("Model", string.IsNullOrEmpty(draft.Projectile) ? "SimpleArrowProjectile" : draft.Projectile);
						if (draft.CanMiss)
						{
							projectile.Set("WillHit", "hitChanceCalc(%TARGET)").Set("MissPosition", "unitPosition(%TARGET)");
						}
						projectile.Set("Params", projectileParams);
						onAction.Add(Action("TrackingProjectile", projectile));
						OrderedJson onHit = OrderedJson.Array();
						Single(onHit, effects, form);
						ability.Set("OnProjectileHitUnit", onHit);
						if (projectileParams.Members.Count == 0)
						{
							projectile.Remove("Params");
						}
						projectileParams = null;
						return;
					case AbilityKind.Dash:
						onAction.Add(Action("MoveUnit", OrderedJson.Object().Set("Target", "%SOURCE").Set("Position", "%TARGET")));
						Grouped(onAction, effects, form, () => OrderedJson.Object().Set("Center", "%TARGET").Set("Radius", 1).Set("Teams", "TEAM_ENEMY"));
						return;
					case AbilityKind.Teleport when form == AbilityForm.Hex:
						onAction.Add(Action("MoveUnit", OrderedJson.Object().Set("Target", "%SOURCE").Set("Position", OffBoard)));
						onAction.Add(Action("MoveUnit", OrderedJson.Object().Set("Target", "%SOURCE").Set("Position", "%TARGET")));
						Grouped(onAction, effects.Skip(1).ToList(), form, () => OrderedJson.Object().Set("Center", "%TARGET").Set("Radius", 1).Set("Teams", "TEAM_ENEMY"));
						return;
				}
				if (form == AbilityForm.Area || form == AbilityForm.Around || form == AbilityForm.From)
				{
					Grouped(onAction, effects, form, AreaTargets);
					return;
				}
				Single(onAction, effects, form);
			}

			/// <summary>The effects on one target: a main hit holds every following effect in its Actions (on the unit hit and its hitter, so they follow only a hit that lands), as the game's own strikes do; anything else is followed by them in order.</summary>
			private void Single(OrderedJson into, List<(AbilityEffect effect, int place)> effects, AbilityForm form)
			{
				if (effects.Count > 0 && effects[0].place == 0 && effects[0].effect.What == EffectKind.Damage)
				{
					OrderedJson hit = Effect(into, effects[0].effect, 0, "%TARGET", form, "%SOURCE");
					OrderedJson inner = OrderedJson.Array();
					foreach ((AbilityEffect effect, int place) in effects.Skip(1))
					{
						Effect(inner, effect, place, "%HITTARGET", form, "%HITSOURCE");
					}
					if (inner.Items.Count > 0)
					{
						hit.Set("Actions", inner);
					}
					return;
				}
				foreach ((AbilityEffect effect, int place) in effects)
				{
					Effect(into, effect, place, "%TARGET", form, "%SOURCE");
				}
			}

			private OrderedJson AreaTargets()
			{
				OrderedJson target = OrderedJson.Object();
				if (draft.Area.Shape == AreaShape.Line || draft.Area.Shape == AreaShape.Cone)
				{
					target.Set("Kind", AreaKind());
				}
				target.Set("Center", "%TARGET").Set("Radius", AreaSize());
				if (draft.Area.Shape == AreaShape.Line || draft.Area.Shape == AreaShape.Cone)
				{
					target.Set("Width", AreaWidth());
				}
				if (draft.Area.Shape == AreaShape.Line)
				{
					target.Set("SourcePos", "unitPosition(%SOURCE)");
				}
				return target.Set("Teams", draft.Target == AbilityTarget.EveryAlly ? "TEAM_FRIENDLY" : "TEAM_ENEMY");
			}

			/// <summary>The effects on an area's units: runs of them in one ActOnTargets over the area each (a main hit holding the effects on the units that follow it right after, in its Actions), and those on its user between them, once.</summary>
			private void Grouped(OrderedJson into, List<(AbilityEffect effect, int place)> effects, AbilityForm form, Func<OrderedJson> targets)
			{
				OrderedJson loop = null;
				string each = "%" + Iterator.Substring(1);
				for (int i = 0; i < effects.Count; i++)
				{
					(AbilityEffect effect, int place) = effects[i];
					if (effect.Who == EffectWho.Caster)
					{
						loop = null;
						Effect(into, effect, place, "%SOURCE", form, "%SOURCE");
						continue;
					}
					if (loop == null)
					{
						loop = OrderedJson.Array();
						into.Add(Action("ActOnTargets", OrderedJson.Object().Set("Target", targets()).Set("IteratorName", Iterator).Set("Actions", loop)));
					}
					OrderedJson made = Effect(loop, effect, place, each, form, "%SOURCE");
					if (place != 0 || effect.What != EffectKind.Damage)
					{
						continue;
					}
					OrderedJson inner = OrderedJson.Array();
					while (i + 1 < effects.Count && effects[i + 1].effect.Who == EffectWho.Targets)
					{
						i++;
						Effect(inner, effects[i].effect, effects[i].place, "%HITTARGET", form, "%HITSOURCE");
					}
					if (inner.Items.Count > 0)
					{
						made.Set("Actions", inner);
					}
				}
			}

			/// <summary>Adds an effect's actions on its unit (targets, or caster for one on its user); returns the parameters of the action added (a Hit's, for its Actions).</summary>
			private OrderedJson Effect(OrderedJson into, AbilityEffect effect, int place, string targets, AbilityForm form, string caster)
			{
				string unit = effect.Who == EffectWho.Caster ? caster : targets;
				if (effect.If != null)
				{
					return Conditional(into, effect, place, targets, form, caster, unit);
				}
				switch (effect.What)
				{
					case EffectKind.Cleanse:
					case EffectKind.Armor:
					case EffectKind.Kill:
					case EffectKind.Summon:
					case EffectKind.Teleport:
					case EffectKind.Swap:
						return KindEffect(into, effect, place, targets, form, caster, unit);
					case EffectKind.Damage:
						OrderedJson hit = OrderedJson.Object().Set("Target", unit);
						if (!string.IsNullOrEmpty(draft.HitEffect))
						{
							hit.Set("EffectName", draft.HitEffect);
						}
						hit.Set("Tags", Tags(effect, place, form));
						hit.Set("InitActions", OrderedJson.Array(Action("AddDamage", OrderedJson.Object().Set("Type", DamageType(effect.Type)).Set("Damage", Amount(effect, "damage", place)))));
						into.Add(Action("Hit", hit));
						return hit;
					case EffectKind.Heal:
						OrderedJson heal = OrderedJson.Object().Set("Target", unit).Set("HealAmount", Amount(effect, "heal", place));
						into.Add(Action("Heal", heal));
						if (!string.IsNullOrEmpty(draft.HitEffect))
						{
							into.Add(Action("AttachEffect", OrderedJson.Object().Set("EffectName", draft.HitEffect).Set("Target", unit)));
						}
						return heal;
					case EffectKind.Status:
						string modifier = ModifierOf(draft.Id, effect, place);
						if (OwnStatus(effect))
						{
							modifiers.Set(modifier, OwnModifierBody(effect, modifier));
						}
						OrderedJson apply = OrderedJson.Object().Set("ModifierName", modifier).Set("Target", unit).Set("Duration", Read(effect.TurnsName ?? Named("turns", place), effect.Turns)).Set("Refresh", 1);
						into.Add(Action("ApplyModifier", apply));
						return apply;
					case EffectKind.Push:
						string center = form == AbilityForm.Area || Lands ? "%TARGET" : "unitPosition(" + caster + ")";
						OrderedJson push = OrderedJson.Object().Set("Target", unit).Set("Center", center).Set("Strength", Read(effect.DistanceName ?? Named("hexes", place), effect.Distance));
						into.Add(Action("Knockback", push));
						return push;
					default:
						OrderedJson pull = OrderedJson.Object().Set("Target", unit).Set("Center", PullCenter(unit, caster)).Set("Strength", Read(effect.DistanceName ?? Named("hexes", place), effect.Distance));
						into.Add(Action("Knockback", pull));
						return pull;
				}
			}

			/// <summary>Whether its user lands on the hex aimed at (a dash, a teleport to a hex), its following effects on the enemies next to it there.</summary>
			private bool Lands => draft.Kind == AbilityKind.Dash || draft.Kind == AbilityKind.Teleport && draft.Target == AbilityTarget.Hex;

			private string Tags(AbilityEffect effect, int place, AbilityForm form)
			{
				List<string> tags = new List<string>();
				if (effect.Who == EffectWho.Caster)
				{
					tags.Add("#INTERNAL");
				}
				else if (form == AbilityForm.Area || form == AbilityForm.Around || form == AbilityForm.From || Lands)
				{
					tags.Add("#AOE");
				}
				else if (place == 0 && draft.Kind == AbilityKind.Strike)
				{
					tags.Add("#MELEE");
					tags.Add("#TARGETED");
				}
				else if (place == 0 && draft.Kind == AbilityKind.Shoot)
				{
					tags.Add("#PROJECTILE");
					tags.Add("#TARGETED");
				}
				else
				{
					tags.Add("#TARGETED");
				}
				if (effect.Type == DamageKind.Magic)
				{
					tags.Add("#MAGICAL");
				}
				return "stringList(" + string.Join(", ", tags) + ")";
			}

			private OrderedJson OwnModifierBody(AbilityEffect effect, string id)
			{
				switch (effect.Status)
				{
					case StatusKind.Slow:
						return OrderedJson.Object().Set("PropertiesAdd", OrderedJson.Object().Set("walkSpeed", -effect.Size));
					case StatusKind.Shield:
						OrderedJson guard = OrderedJson.Object()
							.Set("Condition", "hitConnected(%HIT) && not(hasTags(hitTags(%HIT), #CANTBESHIELDED))")
							.Set("Actions", OrderedJson.Array(Action("CancelHit", OrderedJson.Object()), Action("RemoveModifier", OrderedJson.Object().Set("ModifierName", id).Set("Target", "%TARGET"))));
						return OrderedJson.Object().Set("Tags", "shield").Set("Icon", "ShieldOfShadows").Set("IconPriority", 50).Set("OnPreHit", OrderedJson.Array(Action("Conditional", guard)));
					case StatusKind.DamageUp:
						return OrderedJson.Object().Set("Icon", "KeenFocus").Set("IconPriority", 50).Set("PropertiesAdd", OrderedJson.Object().Set("extraDamage", effect.Size));
					default:
						return OrderedJson.Object()
							.Set("Icon", "Fortify")
							.Set("IconPriority", 50)
							.Set("PropertiesAdd", OrderedJson.Object().Set("armor_max", effect.Size))
							.Set("OnAdded", OrderedJson.Array(Action("GiveArmor", OrderedJson.Object().Set("Target", "%TARGET").Set("ArmorAmount", effect.Size))))
							.Set("OnRemoved", OrderedJson.Array(Action("GiveArmor", OrderedJson.Object().Set("Target", "%TARGET").Set("ArmorAmount", 0))));
				}
			}

			private static string DamageType(DamageKind type)
			{
				return type == DamageKind.Magic ? "DAMAGE_MAGICAL" : type == DamageKind.True ? "DAMAGE_TRUE" : type == DamageKind.Armor ? "DAMAGE_ARMOR" : "DAMAGE_PHYSICAL";
			}

			/// <summary>A value's name the program makes (the name, then 2, 3 or 4 for a following effect's), made safe for the game's formula reader (ExpressionCheck.MadeSafe: no maths word inside it).</summary>
			private static string Named(string name, int place)
			{
				if (place > AbilityDraft.OtherwiseClause)
				{
					return ExpressionCheck.MadeSafe(name + "Else" + (place - AbilityDraft.OtherwiseClause + 1));
				}
				return ExpressionCheck.MadeSafe(place == 0 ? name : name + (place + 1));
			}

			private static OrderedJson Action(string name, OrderedJson parameters)
			{
				return OrderedJson.Object().Set(name, parameters);
			}

			/// <summary>An effect's amount where it is read: a formula (its user's Damage and a bonus) as a FIELD_EXPRESSION read with expr(), a flat number as a FIELD_FLOAT; a spread one as randomI of its least and most; inside a projectile's event, passed in its Params under the amount's name and read there by it.</summary>
			private string Amount(AbilityEffect effect, string usual, int place)
			{
				AbilityAmount amount = effect.Amount;
				string name = effect.AmountName ?? Named(usual, place);
				if (amount.IsFormula)
				{
					string formula = Add(name, "FIELD_EXPRESSION", OrderedJson.String(amount.Text));
					AmountNames[place] = formula;
					return Passed(formula, "expr(%" + formula + ")");
				}
				if (!amount.IsRange)
				{
					string used = amount.FromAttack ? Add(name, "FIELD_EXPRESSION", OrderedJson.String(Formula(amount.Value))) : Add(name, "FIELD_FLOAT", OrderedJson.Of(amount.Value));
					AmountNames[place] = used;
					return Passed(used, amount.FromAttack ? "expr(%" + used + ")" : "%" + used);
				}
				string capital = char.ToUpperInvariant(name[0]) + name.Substring(1);
				string least = Bound(effect.AmountMinName ?? ExpressionCheck.MadeSafe("min" + capital), amount, amount.Least);
				string most = Bound(effect.AmountMaxName ?? ExpressionCheck.MadeSafe("max" + capital), amount, amount.Most);
				AmountRanges[place] = (least, most);
				string random = "randomI(" + (amount.FromAttack ? "expr(%" + least + ")" : "%" + least) + ", " + (amount.FromAttack ? "expr(%" + most + ")" : "%" + most) + ")";
				if (projectileParams == null)
				{
					return random;
				}
				projectileParams.Set(name, OrderedJson.Object().Set("type", "FIELD_FLOAT").Set("value", random));
				return "%" + name;
			}

			private string Bound(string name, AbilityAmount amount, int value)
			{
				return amount.FromAttack ? Add(name, "FIELD_EXPRESSION", OrderedJson.String(Formula(value))) : Add(name, "FIELD_FLOAT", OrderedJson.Of(value));
			}

			private static string Formula(int bonus)
			{
				return bonus == 0 ? AttackDamage : AttackDamage + (bonus > 0 ? " + " : " - ") + Math.Abs(bonus);
			}

			/// <summary>A number read where it is (FIELD_FLOAT, %name), passed to the projectile inside its event.</summary>
			private string Read(string name, double value)
			{
				string used = Add(name, "FIELD_FLOAT", OrderedJson.Of(value));
				return Passed(used, "%" + used);
			}

			/// <summary>A number read outside any projectile event (a field of the ability).</summary>
			private string Number(string name, double value)
			{
				return "%" + Add(name, "FIELD_FLOAT", OrderedJson.Of(value));
			}

			private string Passed(string name, string reference)
			{
				if (projectileParams == null)
				{
					return reference;
				}
				projectileParams.Set(name, OrderedJson.Object().Set("type", "FIELD_FLOAT").Set("value", reference));
				return "%" + name;
			}

			/// <summary>Adds a value to AbilitySpecial under a name (the same name and value again adds nothing; another value under a taken name gets _2, _3, ...); the name used.</summary>
			private string Add(string name, string type, OrderedJson value)
			{
				for (int n = 1; ; n++)
				{
					string candidate = n == 1 ? name : name + "_" + n;
					(string name, string type, OrderedJson value) found = specials.FirstOrDefault(s => s.name == candidate);
					if (found.name == null)
					{
						specials.Add((candidate, type, value));
						return candidate;
					}
					if (found.type == type && found.value.SameAs(value))
					{
						return candidate;
					}
				}
			}

			private OrderedJson SpecialTable()
			{
				OrderedJson table = OrderedJson.Object();
				for (int i = 0; i < specials.Count; i++)
				{
					table.Set((i + 1).ToString("00", CultureInfo.InvariantCulture), OrderedJson.Object().Set("var_type", specials[i].type).Set(specials[i].name, specials[i].value));
				}
				return table;
			}
		}

		/// <summary>Reads one ability's JSON into a draft, noting why when it can't.</summary>
		private sealed partial class Reader
		{
			private readonly string id;

			private readonly OrderedJson ability;

			private readonly Dictionary<string, (string type, OrderedJson value)> specials;

			private readonly AbilityDraft draft;

			private Dictionary<string, OrderedJson> passed;

			public Reader(string id, OrderedJson ability)
			{
				this.id = id;
				this.ability = ability;
				specials = Specials(ability);
				draft = new AbilityDraft { Id = id, Main = null };
			}

			public AbilityDraft Draft()
			{
				draft.Cooldown = (int)Math.Round(NumberOr(ability["AbilityCooldown"], 0));
				draft.ApCost = Compact(ability["AbilityAPCost"]?.Text) == Compact(AttackCost) ? AbilityDraft.UsersOwn : (int)Math.Round(NumberOr(ability["AbilityAPCost"], 1));
				draft.Animation = ability["AnimationID"]?.Text ?? "Attack";
				draft.CastEffect = ability["CastFXId"]?.Text;
				draft.Icon = ability["Icon"]?.Text;
				draft.TextId = ability["LocalizationId"]?.Text;
				foreach (KeyValuePair<string, OrderedJson> member in ability.Members)
				{
					if (IsKept(member.Key))
					{
						draft.Kept.Add(member);
					}
					else if (!OwnFields.Contains(member.Key))
					{
						Fail("field:" + member.Key);
					}
				}
				if (draft.AdvancedBecause.Count > 0)
				{
					return draft;
				}
				try
				{
					Shape();
				}
				catch (Unreadable unreadable)
				{
					Fail(unreadable.Message);
				}
				catch (Exception exception)
				{
					Fail("unreadable:" + exception.GetType().Name);
				}
				return draft;
			}

			/// <summary>How the ability is aimed by its settings alone (AimOf), as Shape works it out.</summary>
			public (AbilityForm form, bool allies) Aim()
			{
				HashSet<string> flags = new HashSet<string>((ability["AbilityBehavior"]?.Text ?? "").Split('|').Select(f => f.Trim()).Where(f => f.Length > 0));
				OrderedJson castRange = ability["AbilityCastRange"];
				bool area = flags.Contains("AOE");
				string kind = ability["AbilityAOEKind"]?.Text?.Trim();
				bool fromCaster = kind == "RANGE_TUNNEL" || kind == "RANGE_CONE";
				bool zeroRange = castRange != null && Number(castRange, out double range, out _) && range == 0;
				AbilityForm form = area ? fromCaster ? AbilityForm.From : zeroRange ? AbilityForm.Around : AbilityForm.Area : flags.Contains("POINT_TARGET") ? AbilityForm.Hex : zeroRange ? AbilityForm.Itself : AbilityForm.One;
				bool allies = (area ? ability["AbilityAOETeamFilter"]?.Text : ability["AbilityTeamFilter"]?.Text)?.Trim() == "TEAM_FRIENDLY";
				return (form, allies);
			}

			private void Shape()
			{
				HashSet<string> flags = new HashSet<string>((ability["AbilityBehavior"]?.Text ?? "").Split('|').Select(f => f.Trim()).Where(f => f.Length > 0));
				string unmodelled = flags.FirstOrDefault(f => !ModelledFlags.Contains(f));
				if (unmodelled != null)
				{
					throw new Unreadable("flag:" + unmodelled);
				}
				if (flags.Contains("PASSIVE"))
				{
					ReadPassive(flags);
					return;
				}
				draft.CanMiss = flags.Contains("HAS_CHANCE_TO_HIT");
				OrderedJson castRange = ability["AbilityCastRange"];
				bool area = flags.Contains("AOE");
				string kind = ability["AbilityAOEKind"]?.Text?.Trim();
				bool fromCaster = kind == "RANGE_TUNNEL" || kind == "RANGE_CONE";
				bool zeroRange = castRange != null && Number(castRange, out double range, out _) && range == 0;
				AbilityForm form = area ? fromCaster ? AbilityForm.From : zeroRange ? AbilityForm.Around : AbilityForm.Area : flags.Contains("POINT_TARGET") ? AbilityForm.Hex : zeroRange ? AbilityForm.Itself : AbilityForm.One;
				bool allies = (area ? ability["AbilityAOETeamFilter"]?.Text : ability["AbilityTeamFilter"]?.Text)?.Trim() == "TEAM_FRIENDLY";
				switch (form)
				{
					case AbilityForm.One:
						draft.Target = allies ? AbilityTarget.OneAlly : AbilityTarget.OneEnemy;
						break;
					case AbilityForm.Itself:
						draft.Target = AbilityTarget.Itself;
						break;
					case AbilityForm.Hex:
						draft.Target = AbilityTarget.Hex;
						break;
					default:
						draft.Target = allies ? AbilityTarget.EveryAlly : AbilityTarget.EveryEnemy;
						break;
				}
				if (form == AbilityForm.One || form == AbilityForm.Area || form == AbilityForm.Hex)
				{
					draft.Reach = ReachOf(castRange);
					draft.MinReach = Compact(ability["AbilityCastMinRange"]?.Text) == Compact(RangedMinRange) ? AbilityDraft.UsersOwn : (int)Math.Round(NumberOr(ability["AbilityCastMinRange"], 0));
				}
				else
				{
					draft.Reach = new AbilityReach(ReachKind.Itself);
				}
				if (area)
				{
					if (!Number(ability["AbilityAOERange"], out double size, out string sizeName))
					{
						throw new Unreadable("area");
					}
					draft.AreaSizeName = sizeName;
					AreaShape shape = kind == "RANGE_TUNNEL" ? AreaShape.Line : kind == "RANGE_CONE" ? AreaShape.Cone : form == AbilityForm.Around ? AreaShape.Around : AreaShape.Circle;
					int width = 0;
					if (shape == AreaShape.Line || shape == AreaShape.Cone)
					{
						if (!Number(ability["AbilityAOEWidth"], out double w, out string widthName))
						{
							throw new Unreadable("area");
						}
						width = (int)Math.Round(w);
						draft.AreaWidthName = widthName;
					}
					draft.Area = new AbilityArea(shape, (int)Math.Round(size), width);
				}
				List<OrderedJson> actions = Unrepeated(List(ability["OnAbilityAction"], "OnAbilityAction"));
				List<AbilityEffect> effects;
				OrderedJson first = actions.Count > 0 ? actions[0] : null;
				string firstName = first != null ? NameOf(first) : null;
				if (firstName == "MoveUnit" && form == AbilityForm.Hex && actions.Count > 1 && IsHop(first) && NameOf(actions[1]) == "MoveUnit")
				{
					draft.Kind = AbilityKind.Teleport;
					OrderedJson landing = actions[1]["MoveUnit"];
					if (Compact(landing["Target"]?.Text) != "%SOURCE" || Compact(landing["Position"]?.Text) != "%TARGET")
					{
						throw new Unreadable("teleport");
					}
					effects = Grouped(actions.Skip(2));
					effects.Insert(0, new AbilityEffect { What = EffectKind.Teleport, Moves = TeleportHow.ToHex });
				}
				else if (firstName == "TrackingProjectile")
				{
					draft.Kind = AbilityKind.Shoot;
					OrderedJson projectile = first[firstName];
					draft.Projectile = projectile["Model"]?.Text;
					passed = (projectile["Params"]?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>()).ToDictionary(p => p.Key, p => p.Value["value"]);
					effects = Effects(List(ability["OnProjectileHitUnit"], "OnProjectileHitUnit"), "%TARGET");
					passed = null;
					if (actions.Count != 1)
					{
						throw new Unreadable("action:" + NameOf(actions[1]));
					}
				}
				else if (firstName == "MoveUnit" && form == AbilityForm.Hex)
				{
					draft.Kind = AbilityKind.Dash;
					effects = Grouped(actions.Skip(1));
				}
				else if (area)
				{
					effects = Grouped(actions);
				}
				else
				{
					effects = Effects(actions, "%TARGET");
				}
				if (draft.Kind != AbilityKind.Dash)
				{
					if (effects.Count == 0)
					{
						throw new Unreadable("no_effect");
					}
					draft.Main = effects[0];
					effects.RemoveAt(0);
					if (draft.Kind != AbilityKind.Shoot)
					{
						draft.Kind = KindOf(draft.Main.What, form, flags);
					}
					else if (draft.Main.What != EffectKind.Damage || form != AbilityForm.One)
					{
						throw new Unreadable("shot");
					}
				}
				if (effects.Count > AbilityDraft.MostThen)
				{
					throw new Unreadable("too_many_effects");
				}
				draft.Then = effects;
				if (draft.Main != null && draft.Main.If != null || draft.Then.Any(t => t.What == EffectKind.Summon || t.What == EffectKind.Teleport || t.What == EffectKind.Swap))
				{
					throw new Unreadable("effect_order");
				}
				ReadStatuses();
			}

			private static AbilityKind KindOf(EffectKind main, AbilityForm form, HashSet<string> flags)
			{
				switch (main)
				{
					case EffectKind.Damage:
						return form == AbilityForm.One ? AbilityKind.Strike : AbilityKind.Blast;
					case EffectKind.Heal:
						return AbilityKind.Heal;
					case EffectKind.Status:
						return AbilityKind.Status;
					case EffectKind.Push:
						return AbilityKind.Push;
					case EffectKind.Cleanse:
						return AbilityKind.Cleanse;
					case EffectKind.Summon:
						return AbilityKind.Summon;
					case EffectKind.Teleport:
						return AbilityKind.Teleport;
					case EffectKind.Swap:
						return AbilityKind.Swap;
					case EffectKind.Armor:
					case EffectKind.Kill:
						throw new Unreadable("then_first");
					default:
						return AbilityKind.Pull;
				}
			}

			private AbilityReach ReachOf(OrderedJson castRange)
			{
				string text = Compact(castRange?.Text);
				if (text == Compact(MeleeRange))
				{
					return new AbilityReach(ReachKind.Adjacent);
				}
				if (text == Compact(RangedRange))
				{
					return new AbilityReach(ReachKind.AttackRange);
				}
				if (castRange != null && Number(castRange, out double hexes, out string name))
				{
					draft.ReachName = name;
					return new AbilityReach(ReachKind.Hexes, (int)Math.Round(hexes));
				}
				throw new Unreadable("reach");
			}

			private List<AbilityEffect> Grouped(IEnumerable<OrderedJson> actions)
			{
				List<AbilityEffect> effects = new List<AbilityEffect>();
				List<OrderedJson> casters = new List<OrderedJson>();
				foreach (OrderedJson action in actions)
				{
					string name = NameOf(action);
					if (name == "ActOnTargets")
					{
						effects.AddRange(Effects(casters, "%SOURCE"));
						casters.Clear();
						OrderedJson loop = action[name];
						if (loop["IteratorName"]?.Text != Iterator)
						{
							throw new Unreadable("loop");
						}
						List<AbilityEffect> inside = Effects(List(loop["Actions"], "Actions"), "%" + Iterator.Substring(1));
						if (inside.Any(e => e.Who != EffectWho.Targets))
						{
							throw new Unreadable("loop");
						}
						effects.AddRange(inside);
					}
					else
					{
						casters.Add(action);
					}
				}
				effects.AddRange(Effects(casters, "%SOURCE"));
				return effects;
			}

			private List<AbilityEffect> Effects(List<OrderedJson> actions, string targets, string caster = "%SOURCE")
			{
				List<AbilityEffect> effects = new List<AbilityEffect>();
				for (int i = 0; i < actions.Count; i++)
				{
					string name = NameOf(actions[i]);
					OrderedJson parameters = actions[i][name];
					if (KindActions.Contains(name))
					{
						effects.Add(KindEffect(actions, ref i, targets, caster));
						continue;
					}
					if (name != "Hit" && name != "Heal" && name != "ApplyModifier" && name != "Knockback")
					{
						throw new Unreadable("action:" + name);
					}
					AbilityEffect effect = new AbilityEffect();
					string unit = parameters["Target"]?.Text?.Trim();
					effect.Who = unit == caster ? EffectWho.Caster : unit == targets ? EffectWho.Targets : throw new Unreadable("target");
					List<AbilityEffect> following = null;
					switch (name)
					{
						case "Hit":
							effect.What = EffectKind.Damage;
							List<OrderedJson> init = List(parameters["InitActions"], "InitActions");
							OrderedJson add = init.Count == 1 && NameOf(init[0]) == "AddDamage" ? init[0]["AddDamage"] : throw new Unreadable("hit");
							effect.Amount = AmountOf(add["Damage"], effect);
							string type = add["Type"]?.Text?.Trim() ?? "DAMAGE_PHYSICAL";
							effect.Type = type == "DAMAGE_MAGICAL" ? DamageKind.Magic : type == "DAMAGE_TRUE" ? DamageKind.True : type == "DAMAGE_ARMOR" ? DamageKind.Armor : type == "DAMAGE_PHYSICAL" ? DamageKind.Physical : throw new Unreadable("damage_type");
							draft.HitEffect = draft.HitEffect ?? parameters["EffectName"]?.Text;
							if (parameters["Actions"] != null)
							{
								following = Effects(List(parameters["Actions"], "Actions"), "%HITTARGET", "%HITSOURCE");
							}
							break;
						case "Heal":
							effect.What = EffectKind.Heal;
							effect.Amount = AmountOf(parameters["HealAmount"], effect);
							if (i + 1 < actions.Count && NameOf(actions[i + 1]) == "AttachEffect" && actions[i + 1]["AttachEffect"]["Target"]?.Text?.Trim() == unit)
							{
								draft.HitEffect = draft.HitEffect ?? actions[i + 1]["AttachEffect"]["EffectName"]?.Text;
								i++;
							}
							break;
						case "ApplyModifier":
							effect.What = EffectKind.Status;
							StatusOf(parameters["ModifierName"]?.Text, effect);
							effect.Turns = (int)Math.Round(Number(parameters["Duration"], out double turns, out effect.TurnsName) ? turns : throw new Unreadable("turns"));
							break;
						default:
							effect.What = Compact(parameters["Center"]?.Text) == Compact(PullCenter(unit, caster)) ? EffectKind.Pull : EffectKind.Push;
							effect.Distance = (int)Math.Round(Number(parameters["Strength"], out double distance, out effect.DistanceName) ? distance : throw new Unreadable("distance"));
							if (IsOldName(effect.DistanceName))
							{
								effect.DistanceName = null;
								draft.NamesMadeSafe = true;
							}
							break;
					}
					effects.Add(effect);
					if (following != null)
					{
						effects.AddRange(following);
					}
				}
				return effects;
			}

			private void StatusOf(string modifier, AbilityEffect effect)
			{
				foreach (KeyValuePair<StatusKind, string> game in GameModifiers)
				{
					if (game.Value == modifier)
					{
						effect.Status = game.Key;
						return;
					}
				}
				if (!string.IsNullOrWhiteSpace(modifier) && NamedStatus(modifier) && (ability["Modifiers"]?[modifier] == null || IsCard(modifier)) && !Regex.IsMatch(modifier, "^" + Regex.Escape(id) + "_(slow|shield|damage_up|armor_up)(_[0-9]+)?$"))
				{
					effect.StatusId = modifier;
					return;
				}
				foreach (StatusKind own in new[] { StatusKind.Slow, StatusKind.Shield, StatusKind.DamageUp, StatusKind.ArmorUp })
				{
					string stem = id + "_" + OwnName(own);
					if (modifier != null && (modifier == stem || Regex.IsMatch(modifier, "^" + Regex.Escape(stem) + "_[0-9]+$")))
					{
						effect.Status = own;
						OrderedJson body = ability["Modifiers"]?[modifier] ?? throw new Unreadable("modifier:" + modifier);
						OrderedJson properties = body["PropertiesAdd"];
						double size = own == StatusKind.Slow ? -NumberOr(properties?["walkSpeed"], -1) : own == StatusKind.DamageUp ? NumberOr(properties?["extraDamage"], 2) : own == StatusKind.ArmorUp ? NumberOr(properties?["armor_max"], 2) : 1;
						effect.Size = (int)Math.Round(size);
						return;
					}
				}
				throw new Unreadable("modifier:" + modifier);
			}

			private static readonly Regex SingleReference = new Regex("^(?:expr\\(%([A-Za-z_][A-Za-z0-9_]*)\\)|%([A-Za-z_][A-Za-z0-9_]*))$");

			private static readonly Regex RandomRange = new Regex("^randomI\\((.+)\\)$");

			/// <summary>An effect's amount from where it is read, noting the AbilitySpecial (or projectile Params) names it is read by: a number, its user's Damage and a bonus, or randomI of two of them (a spread); a formula read as %name is the game's 0, which the draft never makes, so it can't be read.</summary>
			private AbilityAmount AmountOf(OrderedJson node, AbilityEffect effect)
			{
				if (node == null)
				{
					throw new Unreadable("amount");
				}
				string text = node.IsNumber ? TextOf(node) : Compact(node.Text);
				string written = node.IsNumber ? text : (node.Text ?? "").Trim();
				Match reference = SingleReference.Match(text);
				if (reference.Success)
				{
					text = Resolve(reference, true, out effect.AmountName);
					written = Written(reference, true) ?? text;
				}
				Match random = RandomRange.Match(text);
				if (!random.Success)
				{
					try
					{
						return Exact(text, out _);
					}
					catch (Unreadable) when (OwnFormula(text))
					{
						return AbilityAmount.Formula(written);
					}
				}
				List<string> bounds = Split(random.Groups[1].Value);
				if (bounds.Count != 2)
				{
					throw new Unreadable("amount");
				}
				AbilityAmount least = Exact(bounds[0], out effect.AmountMinName);
				AbilityAmount most = Exact(bounds[1], out effect.AmountMaxName);
				if (least.FromAttack != most.FromAttack || most.Value < least.Value)
				{
					throw new Unreadable("amount");
				}
				return AbilityAmount.Between(least.FromAttack, least.Value, most.Value);
			}

			/// <summary>Whether a text the amount reads can be a formula of one's own: not a %name (a formula read so is the game's 0), not empty.</summary>
			private static bool OwnFormula(string text)
			{
				return !string.IsNullOrWhiteSpace(text) && !SingleReference.IsMatch(text) && !RandomRange.IsMatch(text);
			}

			/// <summary>The text a reference reads as written (its spaces kept): its AbilitySpecial value's, through a projectile's Params; null when it reads none.</summary>
			private string Written(Match reference, bool allowParams)
			{
				bool plain = reference.Groups[2].Success;
				string name = plain ? reference.Groups[2].Value : reference.Groups[1].Value;
				if (plain && allowParams && passed != null && passed.TryGetValue(name, out OrderedJson param))
				{
					Match inner = SingleReference.Match(param == null ? "" : param.IsNumber ? TextOf(param) : Compact(param.Text));
					return inner.Success ? Written(inner, false) : (param?.Text ?? "").Trim();
				}
				return specials.TryGetValue(name, out (string type, OrderedJson value) special) ? special.value.IsNumber ? TextOf(special.value) : (special.value.Text ?? "").Trim() : null;
			}

			/// <summary>One amount without a spread: a number or its user's Damage and a bonus, written there or read from AbilitySpecial (its name noted).</summary>
			private AbilityAmount Exact(string text, out string name)
			{
				name = null;
				Match reference = SingleReference.Match(text);
				if (reference.Success)
				{
					text = Resolve(reference, false, out name);
				}
				if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double flat))
				{
					return AbilityAmount.Flat((int)Math.Round(flat));
				}
				Match formula = Regex.Match(text, "^" + Regex.Escape(Compact(AttackDamage)) + "(?:([+-])([0-9]+))?$");
				if (!formula.Success)
				{
					throw new Unreadable("amount");
				}
				int bonus = formula.Groups[2].Success ? int.Parse(formula.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
				return AbilityAmount.Attack(formula.Groups[1].Value == "-" ? -bonus : bonus);
			}

			/// <summary>What a reference reads: inside a projectile's event (when params are allowed) the value its projectile passes under that name, read on; else its AbilitySpecial value (a formula only through expr()); its name given.</summary>
			private string Resolve(Match reference, bool allowParams, out string name)
			{
				bool plain = reference.Groups[2].Success;
				name = plain ? reference.Groups[2].Value : reference.Groups[1].Value;
				if (plain && allowParams && passed != null && passed.TryGetValue(name, out OrderedJson param))
				{
					string value = param == null ? "" : param.IsNumber ? TextOf(param) : Compact(param.Text);
					Match inner = SingleReference.Match(value);
					return inner.Success ? Resolve(inner, false, out _) : value;
				}
				if (!specials.TryGetValue(name, out (string type, OrderedJson value) special) || plain && !Numeric(special.type))
				{
					throw new Unreadable("amount");
				}
				return special.value.IsNumber ? TextOf(special.value) : Compact(special.value.Text);
			}

			/// <summary>A text split at its top-level commas.</summary>
			private static List<string> Split(string text)
			{
				List<string> parts = new List<string>();
				int depth = 0;
				int start = 0;
				for (int i = 0; i < text.Length; i++)
				{
					depth += text[i] == '(' ? 1 : text[i] == ')' ? -1 : 0;
					if (text[i] == ',' && depth == 0)
					{
						parts.Add(text.Substring(start, i - start));
						start = i + 1;
					}
				}
				parts.Add(text.Substring(start));
				return parts;
			}

			private bool Number(OrderedJson node, out double value, out string name)
			{
				name = null;
				value = 0;
				if (node == null)
				{
					return false;
				}
				if (node.IsNumber)
				{
					value = node.Number;
					return true;
				}
				string text = Compact(node.Text);
				Match reference = Regex.Match(text, "^(?:expr\\(%([A-Za-z_][A-Za-z0-9_]*)\\)|%([A-Za-z_][A-Za-z0-9_]*))$");
				if (reference.Success)
				{
					string found = reference.Groups[1].Success ? reference.Groups[1].Value : reference.Groups[2].Value;
					if (passed != null && reference.Groups[2].Success && passed.TryGetValue(found, out OrderedJson param))
					{
						Match inner = Regex.Match(Compact(param?.Text ?? ""), "^(?:expr\\(%([A-Za-z_][A-Za-z0-9_]*)\\)|%([A-Za-z_][A-Za-z0-9_]*))$");
						if (!inner.Success || (inner.Groups[1].Success ? inner.Groups[1].Value : inner.Groups[2].Value) != found)
						{
							return false;
						}
					}
					if (!specials.TryGetValue(found, out (string type, OrderedJson value) special) || reference.Groups[2].Success && !(passed != null && passed.ContainsKey(found)) && !Numeric(special.type))
					{
						return false;
					}
					name = found;
					if (special.value.IsNumber)
					{
						value = special.value.Number;
						return true;
					}
					text = Compact(special.value.Text);
				}
				return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
			}

			private double NumberOr(OrderedJson node, double otherwise)
			{
				return Number(node, out double value, out _) ? value : otherwise;
			}

			private static List<OrderedJson> List(OrderedJson node, string what)
			{
				if (node == null)
				{
					return new List<OrderedJson>();
				}
				if (!node.IsArray || node.Items.Any(i => !i.IsObject || i.Members.Count != 1))
				{
					throw new Unreadable("list:" + what);
				}
				return node.Items.ToList();
			}

			private static string NameOf(OrderedJson action)
			{
				return action.Members.Count == 1 ? action.Members[0].Key : throw new Unreadable("action");
			}

			private static string Compact(string text)
			{
				return text == null ? null : Regex.Replace(text, "\\s+", "");
			}

			private void Fail(string why)
			{
				if (!draft.AdvancedBecause.Contains(why))
				{
					draft.AdvancedBecause.Add(why);
				}
			}
		}

		/// <summary>Why a part of an ability's JSON can't be read into a draft, as a code.</summary>
		private sealed class Unreadable : Exception
		{
			public Unreadable(string why) : base(why)
			{
			}
		}
	}
}
