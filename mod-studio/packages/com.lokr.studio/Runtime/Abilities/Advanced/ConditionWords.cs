using System;
using System.Text.RegularExpressions;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>A condition of the game's (a Conditional's "isOnState(%HITTARGET, #WEAKENED) && hitIsLegendary(%HIT)") said in words ("the unit hit is weakened and the hit is legendary"), for the conditions common in abilities: a unit's state (isOnState), a hit that is legendary (hitIsLegendary), lands (hitConnected) or has a tag (hasTags(hitTags(%HIT), #MELEE)), a unit's modifier (hasModifier), each of them with not( ), joined by && and ||; null for anything else, which is then shown as written.</summary>
	public static class ConditionWords
	{
		private static readonly Regex Name = new Regex("^\\s*([A-Za-z_][A-Za-z0-9_]*)\\s*\\(");

		/// <summary>The condition in words, or null when it holds something the words don't cover.</summary>
		public static string Of(string condition)
		{
			if (string.IsNullOrWhiteSpace(condition))
			{
				return null;
			}
			return Either(condition.Trim(), false);
		}

		/// <summary>Terms joined by || (with not: each said negated, joined by and).</summary>
		private static string Either(string text, bool not)
		{
			string[] parts = Split(text, "||");
			if (parts == null)
			{
				return null;
			}
			string words = null;
			foreach (string part in parts)
			{
				string said = Both(part, not);
				if (said == null)
				{
					return null;
				}
				words = words == null ? said : (not ? StudioText.Get("condition_words.and", ("a", words), ("b", said)) : StudioText.Get("condition_words.or", ("a", words), ("b", said)));
			}
			return words;
		}

		/// <summary>Terms joined by && (with not: each said negated, joined by or).</summary>
		private static string Both(string text, bool not)
		{
			string[] parts = Split(text, "&&");
			if (parts == null)
			{
				return null;
			}
			string words = null;
			foreach (string part in parts)
			{
				string said = One(part.Trim(), not);
				if (said == null)
				{
					return null;
				}
				words = words == null ? said : (not ? StudioText.Get("condition_words.or", ("a", words), ("b", said)) : StudioText.Get("condition_words.and", ("a", words), ("b", said)));
			}
			return words;
		}

		/// <summary>One call, a bracketed condition or not( ).</summary>
		private static string One(string text, bool not)
		{
			if (text.StartsWith("(", StringComparison.Ordinal) && Closing(text, 0) == text.Length - 1)
			{
				return Either(text.Substring(1, text.Length - 2).Trim(), not);
			}
			Match name = Name.Match(text);
			if (!name.Success)
			{
				return null;
			}
			int open = name.Length - 1;
			if (Closing(text, open) != text.Length - 1)
			{
				return null;
			}
			string inside = text.Substring(open + 1, text.Length - open - 2);
			string[] args = Split(inside, ",");
			if (args == null)
			{
				return null;
			}
			for (int i = 0; i < args.Length; i++)
			{
				args[i] = args[i].Trim();
			}
			switch (name.Groups[1].Value)
			{
				case "not" when args.Length == 1:
					return Either(args[0], !not);
				case "isOnState" when args.Length == 2 && Unit(args[0]) != null && Hash(args[1]) != null:
					return (not ? StudioText.Get("condition_words.not_state", ("unit", Unit(args[0])), ("state", Words(Hash(args[1])))) : StudioText.Get("condition_words.state", ("unit", Unit(args[0])), ("state", Words(Hash(args[1])))));
				case "hitIsLegendary" when args.Length == 1 && args[0] == "%HIT":
					return (not ? StudioText.Get("condition_words.not_legendary") : StudioText.Get("condition_words.legendary"));
				case "hitConnected" when args.Length == 1 && args[0] == "%HIT":
					return (not ? StudioText.Get("condition_words.not_connected") : StudioText.Get("condition_words.connected"));
				case "hasModifier" when args.Length == 2 && Unit(args[0]) != null && Hash(args[1]) != null:
					string modifier = Hash(args[1]);
					string modifierWords = Lokr.Studio.Effects.LookNames.Words(modifier.StartsWith("modifier_", StringComparison.Ordinal) ? modifier.Substring("modifier_".Length) : modifier);
					return not ? StudioText.Get("condition_words.not_modifier", ("unit", Unit(args[0])), ("modifier", modifierWords)) : StudioText.Get("condition_words.modifier", ("unit", Unit(args[0])), ("modifier", modifierWords));
				case "hasTags" when args.Length == 2 && Regex.IsMatch(args[0], "^hitTags\\(\\s*%HIT\\s*\\)$") && Hash(args[1]) != null:
					return (not ? StudioText.Get("condition_words.not_tag", ("tag", Words(Hash(args[1])))) : StudioText.Get("condition_words.tag", ("tag", Words(Hash(args[1])))));
				default:
					return null;
			}
		}

		/// <summary>A unit the game names (%TARGET, %CASTER, ...) in words, or null.</summary>
		private static string Unit(string unit)
		{
			switch (unit)
			{
				case "%TARGET":
					return StudioText.Get("ability_advanced.summary.target");
				case "%CASTER":
				case "%SOURCE":
					return StudioText.Get("ability_advanced.summary.caster");
				case "%HITTARGET":
					return StudioText.Get("ability_advanced.summary.hit");
				case "%HITSOURCE":
					return StudioText.Get("ability_advanced.summary.hitter");
				default:
					return null;
			}
		}

		/// <summary>A #name's name, or null when it isn't one.</summary>
		private static string Hash(string text)
		{
			Match hash = Regex.Match(text, "^#([A-Za-z_][A-Za-z0-9_]*)$");
			return hash.Success ? hash.Groups[1].Value : null;
		}

		/// <summary>A state's or tag's name in lower-case words ("IMMOBILIZED" is "immobilized", "CANTBEBLOCKED" stays one word).</summary>
		private static string Words(string name)
		{
			return name.Replace('_', ' ').ToLowerInvariant();
		}

		/// <summary>The place of the bracket closing the one at open, or -1.</summary>
		private static int Closing(string text, int open)
		{
			int depth = 0;
			for (int i = open; i < text.Length; i++)
			{
				if (text[i] == '(')
				{
					depth++;
				}
				else if (text[i] == ')' && --depth == 0)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>The text split at a separator outside brackets, or null when its brackets don't match.</summary>
		private static string[] Split(string text, string separator)
		{
			System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string>();
			int depth = 0;
			int start = 0;
			for (int i = 0; i < text.Length; i++)
			{
				if (text[i] == '(')
				{
					depth++;
				}
				else if (text[i] == ')')
				{
					depth--;
					if (depth < 0)
					{
						return null;
					}
				}
				else if (depth == 0 && string.CompareOrdinal(text, i, separator, 0, separator.Length) == 0)
				{
					parts.Add(text.Substring(start, i - start));
					start = i + separator.Length;
					i += separator.Length - 1;
				}
			}
			if (depth != 0)
			{
				return null;
			}
			parts.Add(text.Substring(start));
			return parts.ToArray();
		}
	}
}
