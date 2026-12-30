using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Lokr.Studio.Effects;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>A formula of the game's (a value's or an action's: "ceil(stat(%CASTER, #attackDamage)/2)") said in words ("half its user's Damage, rounded up"), for what is common in abilities: numbers, named values (%range, expr(%range)), a unit's stat (stat(%CASTER, #attackDamage)), + − × ÷, ceil, floor, round, min, max and random numbers; null for anything else, which is then shown only as written.</summary>
	public static class FormulaWords
	{
		/// <summary>The formula in words, or null when it holds something the words don't cover; with the stat names a unit can have (stats; null: not asked), a stat no unit has is said as one that reads 0.</summary>
		public static string Of(string formula, IReadOnlyCollection<string> stats = null)
		{
			return Of(formula, stats, null);
		}

		/// <summary>The formula in words (as Of); with unknown given, a stat no unit has is named as written, without saying so in the words, and added to unknown (once each), for a note of its own after a sentence the words go into.</summary>
		private static string Of(string formula, IReadOnlyCollection<string> stats, ICollection<string> unknown)
		{
			if (string.IsNullOrWhiteSpace(formula))
			{
				return null;
			}
			Reader reader = new Reader(formula, stats, unknown);
			string words = reader.Sum();
			return words != null && reader.AtEnd ? words : null;
		}

		/// <summary>A description written for the game ("… for {heal} health") with each {placeholder} the ability has a value of filled as the game shows it to a player: a number as it is, a formula in words (Of, with the stat names a unit can have: a stat no unit has said so) or as written; a placeholder it has no value of left as it is.</summary>
		public static string Fill(string description, OrderedJson ability, IReadOnlyCollection<string> stats = null)
		{
			return Fill(description, ability, stats, null, null);
		}

		/// <summary>A description filled as Fill does, each value filled given to mark first (null: as it is; the ability screen sets them in bold, so a value in words reads as one); with unknown given, a stat no unit has is named as written inside the sentence and added to unknown (once each), to be said after it (UnknownNote), so the sentence still reads as one.</summary>
		public static string Fill(string description, OrderedJson ability, IReadOnlyCollection<string> stats, ICollection<string> unknown, System.Func<string, string> mark)
		{
			if (string.IsNullOrEmpty(description) || ability == null)
			{
				return description;
			}
			return System.Text.RegularExpressions.Regex.Replace(description, "\\{([A-Za-z_][A-Za-z0-9_]*)\\}", match =>
			{
				(JsonPath path, string name, string type, OrderedJson value)? found = AdvancedValues.Find(ability, match.Groups[1].Value);
				if (!found.HasValue || found.Value.value == null)
				{
					return match.Value;
				}
				OrderedJson value = found.Value.value;
				string filled;
				if (value.IsNumber)
				{
					filled = value.Number.ToString("0.##", CultureInfo.InvariantCulture);
				}
				else
				{
					string text = value.Text ?? "";
					filled = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number.ToString("0.##", CultureInfo.InvariantCulture) : Of(text, stats, unknown) ?? text;
				}
				return mark != null ? mark(filled) : filled;
			});
		}

		/// <summary>What is said after a description naming stats no unit has (Fill's unknown): that each is a stat no unit has, so it reads 0; null when there are none.</summary>
		public static string UnknownNote(IReadOnlyCollection<string> unknown)
		{
			if (unknown == null || unknown.Count == 0)
			{
				return null;
			}
			return StudioText.Plural("formula_words.unknown_note", unknown.Count, ("stats", StudioText.List(unknown)));
		}

		/// <summary>A unit the game names in a formula (%CASTER), as its owner in words ("its user's"), or null.</summary>
		private static string Owner(string unit)
		{
			switch (unit)
			{
				case "%CASTER":
				case "%SOURCE":
					return StudioText.Get("formula_words.owner.caster");
				case "%TARGET":
					return StudioText.Get("formula_words.owner.target");
				case "%HITTARGET":
					return StudioText.Get("formula_words.owner.hit");
				case "%HITSOURCE":
					return StudioText.Get("formula_words.owner.hitter");
				default:
					return null;
			}
		}

		/// <summary>A stat's name (#attackDamage) in words.</summary>
		private static string Stat(string stat)
		{
			string bare = stat.TrimStart('#');
			switch (bare)
			{
				case "attackDamage":
					return StudioText.Get("formula_words.stat.damage");
				case "health":
					return StudioText.Get("formula_words.stat.health");
				case "health_max":
					return StudioText.Get("formula_words.stat.health_max");
				case "armor":
					return StudioText.Get("formula_words.stat.armor");
				default:
					return LookNames.Words(bare).ToLowerInvariant();
			}
		}

		private sealed class Reader
		{
			private readonly string text;

			private int at;

			private readonly IReadOnlyCollection<string> stats;

			private readonly ICollection<string> unknown;

			public Reader(string text, IReadOnlyCollection<string> stats, ICollection<string> unknown)
			{
				this.text = text;
				this.stats = stats;
				this.unknown = unknown;
			}

			public bool AtEnd
			{
				get
				{
					Skip();
					return at >= text.Length;
				}
			}

			/// <summary>Terms joined by + and −.</summary>
			public string Sum()
			{
				string left = Product();
				while (left != null)
				{
					Skip();
					if (Take('+'))
					{
						string right = Product();
						left = right == null ? null : StudioText.Get("formula_words.plus", ("a", left), ("b", right));
					}
					else if (Take('-'))
					{
						string right = Product();
						left = right == null ? null : StudioText.Get("formula_words.minus", ("a", left), ("b", right));
					}
					else
					{
						break;
					}
				}
				return left;
			}

			/// <summary>Factors joined by × and ÷ (÷ 2 said as half).</summary>
			private string Product()
			{
				string left = Factor();
				while (left != null)
				{
					Skip();
					if (Take('*'))
					{
						string right = Factor();
						left = right == null ? null : right == "2" ? StudioText.Get("formula_words.twice", ("a", left)) : StudioText.Get("formula_words.times", ("a", left), ("b", right));
					}
					else if (Take('/'))
					{
						string right = Factor();
						left = right == null ? null : right == "2" ? StudioText.Get("formula_words.half", ("a", left)) : StudioText.Get("formula_words.divided", ("a", left), ("b", right));
					}
					else
					{
						break;
					}
				}
				return left;
			}

			/// <summary>A number, a named value, a call, a bracketed sum or a minus before one of them.</summary>
			private string Factor()
			{
				Skip();
				if (at >= text.Length)
				{
					return null;
				}
				if (Take('-'))
				{
					string negated = Factor();
					return negated == null ? null : StudioText.Get("formula_words.negative", ("a", negated));
				}
				if (Take('('))
				{
					string inner = Sum();
					Skip();
					return inner != null && Take(')') ? inner : null;
				}
				char first = text[at];
				if (char.IsDigit(first) || first == '.')
				{
					int start = at;
					while (at < text.Length && (char.IsDigit(text[at]) || text[at] == '.'))
					{
						at++;
					}
					return double.TryParse(text.Substring(start, at - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number.ToString("0.##", CultureInfo.InvariantCulture) : null;
				}
				if (first == '%')
				{
					string name = Name(true);
					return name == null || Owner(name) != null ? null : StudioText.Get("formula_words.value", ("name", LookNames.Words(name.Substring(1)).ToLowerInvariant()));
				}
				string call = Name(false);
				Skip();
				if (call == null || !Take('('))
				{
					return null;
				}
				List<string> raw = Arguments();
				if (raw == null)
				{
					return null;
				}
				return Call(call, raw);
			}

			/// <summary>A call's words from its raw arguments, or null.</summary>
			private string Call(string call, List<string> raw)
			{
				switch (call)
				{
					case "stat":
						string owner = raw.Count == 2 ? Owner(raw[0].Trim()) : null;
						string stat = raw.Count == 2 ? raw[1].Trim() : "";
						if (owner == null || !stat.StartsWith("#"))
						{
							return null;
						}
						if (stats != null && !stats.Contains(stat.Substring(1)))
						{
							if (unknown == null)
							{
								return StudioText.Get("formula_words.stat_unknown", ("owner", owner), ("stat", stat));
							}
							if (!unknown.Contains(stat))
							{
								unknown.Add(stat);
							}
							return StudioText.Get("formula_words.stat", ("owner", owner), ("stat", stat));
						}
						return StudioText.Get("formula_words.stat", ("owner", owner), ("stat", Stat(stat)));
					case "expr":
						return raw.Count == 1 ? Of(raw[0], stats, unknown) : null;
					case "ceil":
						return One(raw, a => StudioText.Get("formula_words.ceil", ("a", a)));
					case "floor":
						return One(raw, a => StudioText.Get("formula_words.floor", ("a", a)));
					case "round":
						return One(raw, a => StudioText.Get("formula_words.round", ("a", a)));
					case "min":
						return Two(raw, (a, b) => StudioText.Get("formula_words.min", ("a", a), ("b", b)));
					case "max":
						return Two(raw, (a, b) => StudioText.Get("formula_words.max", ("a", a), ("b", b)));
					case "randomI":
						return Two(raw, (a, b) => StudioText.Get("formula_words.random_whole", ("a", a), ("b", b)));
					case "random":
					case "randomF":
						return Two(raw, (a, b) => StudioText.Get("formula_words.random", ("a", a), ("b", b)));
					default:
						return null;
				}
			}

			private string One(List<string> raw, System.Func<string, string> words)
			{
				string a = raw.Count == 1 ? Of(raw[0], stats, unknown) : null;
				return a == null ? null : words(a);
			}

			private string Two(List<string> raw, System.Func<string, string, string> words)
			{
				string a = raw.Count == 2 ? Of(raw[0], stats, unknown) : null;
				string b = raw.Count == 2 ? Of(raw[1], stats, unknown) : null;
				return a == null || b == null ? null : words(a, b);
			}

			/// <summary>A call's arguments as written (split at its top-level commas) up to its closing bracket, or null.</summary>
			private List<string> Arguments()
			{
				List<string> found = new List<string>();
				StringBuilder one = new StringBuilder();
				int depth = 0;
				while (at < text.Length)
				{
					char c = text[at++];
					if (c == '(')
					{
						depth++;
					}
					else if (c == ')')
					{
						if (depth == 0)
						{
							found.Add(one.ToString());
							return found;
						}
						depth--;
					}
					else if (c == ',' && depth == 0)
					{
						found.Add(one.ToString());
						one.Clear();
						continue;
					}
					one.Append(c);
				}
				return null;
			}

			/// <summary>A name (letters, digits, _; with %, its leading % kept), or null.</summary>
			private string Name(bool percent)
			{
				int start = at;
				if (percent)
				{
					at++;
				}
				while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] == '_'))
				{
					at++;
				}
				return at > start + (percent ? 1 : 0) ? text.Substring(start, at - start) : null;
			}

			private bool Take(char c)
			{
				if (at < text.Length && text[at] == c)
				{
					at++;
					return true;
				}
				return false;
			}

			private void Skip()
			{
				while (at < text.Length && char.IsWhiteSpace(text[at]))
				{
					at++;
				}
			}
		}
	}
}
