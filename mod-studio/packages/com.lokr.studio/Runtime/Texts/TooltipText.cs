using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Lokr.Studio.Abilities;

namespace Lokr.Studio.Texts
{
	/// <summary>The parts of an ability's text the game shows: its name, its description and the paragraphs its tooltip adds after it (LocalizationHelper.SkillTooltipInfo: SKILL_&lt;id&gt;_DESCRIPTION_EPIC, _DATA and _EXTRA, each after a blank line, when there is one).</summary>
	public enum AbilityTextPart
	{
		Name,
		Description,
		Epic,
		Data,
		Extra
	}

	/// <summary>An ability's text as the game reads and shows it: the key of each part (SKILL_&lt;text id&gt;_NAME, _DESCRIPTION, _DESCRIPTION_EPIC, _DATA, _EXTRA), the tooltip's description as the game puts it together, its {name} values filled for a caster (the ability's AbilitySpecial values: an amount of its user's Damage worked out for the caster's), the game's style tags drawn in colours, and the {placeholders} a translation lost.</summary>
	public static class TooltipText
	{
		private static readonly Regex Placeholder = new Regex("\\{([A-Za-z_][A-Za-z0-9_]*)\\}");

		private static readonly Regex Icon = new Regex("\\{icon#[^}]*\\}");

		private static readonly Regex Style = new Regex("<style=\"?([A-Za-z_]+)\"?>(.*?)</style>", RegexOptions.Singleline);

		private static readonly Regex Attack = new Regex("^stat\\(%CASTER,\\s*#attackDamage\\)\\s*(?:([+-])\\s*(\\d+(?:\\.\\d+)?))?$");

		/// <summary>The colours the game's text styles are drawn in here (an approximation of its own), by style name.</summary>
		public static readonly IReadOnlyDictionary<string, string> Styles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			{ "buff", "#7fd46a" },
			{ "debuff", "#c58cf0" },
			{ "epic", "#f2c14e" },
			{ "rangeofdamage", "#ff8a65" },
			{ "damage", "#ff8a65" },
			{ "heal", "#7fd46a" },
			{ "keyword", "#f2c14e" }
		};

		/// <summary>The parts the tooltip shows after the description, in order.</summary>
		public static readonly IReadOnlyList<AbilityTextPart> Paragraphs = new[] { AbilityTextPart.Epic, AbilityTextPart.Data, AbilityTextPart.Extra };

		/// <summary>The key of an ability's part.</summary>
		public static string Key(AbilityDraft draft, AbilityTextPart part)
		{
			return Key(draft.TextId ?? draft.Id, part);
		}

		/// <summary>The key of a part for an ability's text id.</summary>
		public static string Key(string textId, AbilityTextPart part)
		{
			switch (part)
			{
				case AbilityTextPart.Name:
					return "SKILL_" + textId + "_NAME";
				case AbilityTextPart.Description:
					return "SKILL_" + textId + "_DESCRIPTION";
				default:
					return "SKILL_" + textId + "_DESCRIPTION_" + part.ToString().ToUpperInvariant();
			}
		}

		/// <summary>The tooltip's text as the game puts it together: the description, then each paragraph there is after a blank line.</summary>
		public static string Whole(string description, IEnumerable<string> paragraphs)
		{
			List<string> parts = new List<string> { description ?? "" };
			parts.AddRange((paragraphs ?? Enumerable.Empty<string>()).Where(p => !string.IsNullOrWhiteSpace(p)));
			return string.Join("\n\n", parts).Trim('\n');
		}

		/// <summary>A text with its {name} values filled (a name without a value left as it is), the game's {icon#...} pictures left out.</summary>
		public static string Fill(string text, IReadOnlyDictionary<string, string> values)
		{
			string filled = Placeholder.Replace(text ?? "", m => values != null && values.TryGetValue(m.Groups[1].Value, out string value) ? value : m.Value);
			return Icon.Replace(filled, "");
		}

		/// <summary>A text with the game's style tags as colours (an unknown style as plain text) and any other tag but bold and italic shown as written.</summary>
		public static string Styled(string text)
		{
			string escaped = Regex.Replace(text ?? "", "<(?!/?(b|i|style)\\b)", "<\u200B");
			return Style.Replace(escaped, m => Styles.TryGetValue(m.Groups[1].Value, out string color) ? "<color=" + color + ">" + m.Groups[2].Value + "</color>" : m.Groups[2].Value);
		}

		/// <summary>The {placeholders} a text holds (the game's {icon#...} left out), each once, in order.</summary>
		public static List<string> Placeholders(string text)
		{
			return Placeholder.Matches(text ?? "").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
		}

		/// <summary>The placeholders the English text has that a translation lacks.</summary>
		public static List<string> Lost(string english, string translation)
		{
			if (string.IsNullOrWhiteSpace(translation))
			{
				return new List<string>();
			}
			HashSet<string> kept = new HashSet<string>(Placeholders(translation), StringComparer.Ordinal);
			return Placeholders(english).Where(p => !kept.Contains(p)).ToList();
		}

		/// <summary>An ability's values a description can name ({name}, the game filling each for the hero and level), each with what it is for a caster of this Damage (null: unknown, its formula shown): its amounts worked out (a spread one's least and most too), its numbers as they are.</summary>
		public static List<(string name, string value)> Values(AbilityDraft draft, int? attackDamage)
		{
			List<(string, string)> values = new List<(string, string)>();
			if (draft == null)
			{
				return values;
			}
			OrderedJson written;
			try
			{
				written = AbilityJson.Write(draft);
			}
			catch (Exception)
			{
				return values;
			}
			Dictionary<string, (string type, OrderedJson value)> specials = AbilityJson.Specials(written);
			Dictionary<string, string> known = new Dictionary<string, string>(StringComparer.Ordinal);
			if (!draft.IsAdvanced)
			{
				List<AbilityEffect> effects = draft.Effects.ToList();
				int first = draft.Main != null ? 0 : 1;
				foreach (KeyValuePair<int, string> amount in AbilityJson.AmountNames(draft))
				{
					AbilityEffect effect = effects.ElementAtOrDefault(amount.Key - first);
					if (effect != null && (!effect.Amount.FromAttack || attackDamage.HasValue))
					{
						known[amount.Value] = Number(effect.Amount.For(attackDamage ?? 0));
					}
				}
				foreach (KeyValuePair<int, (string least, string most)> range in AbilityJson.AmountRanges(draft))
				{
					AbilityEffect effect = effects.ElementAtOrDefault(range.Key - first);
					if (effect != null && (!effect.Amount.FromAttack || attackDamage.HasValue))
					{
						int start = effect.Amount.FromAttack ? attackDamage ?? 0 : 0;
						known[range.Value.least] = Number(start + effect.Amount.Least);
						known[range.Value.most] = Number(start + effect.Amount.Most);
					}
				}
			}
			foreach (KeyValuePair<string, (string type, OrderedJson value)> special in specials.OrderBy(s => s.Key, StringComparer.Ordinal))
			{
				string value = known.TryGetValue(special.Key, out string worked) ? worked : Worked(special.Value.value, attackDamage);
				values.Add((special.Key, value));
			}
			return values;
		}

		/// <summary>A value's number as the tooltip shows it, or null when it can't be worked out here.</summary>
		private static string Worked(OrderedJson value, int? attackDamage)
		{
			if (value == null)
			{
				return null;
			}
			if (value.IsNumber)
			{
				return Number(value.Number);
			}
			if (value.IsString && double.TryParse(value.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
			{
				return Number(number);
			}
			Match attack = value.IsString ? Attack.Match(value.Text.Trim()) : Match.Empty;
			if (attack.Success && attackDamage.HasValue)
			{
				double bonus = attack.Groups[2].Success ? double.Parse(attack.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
				return Number(attackDamage.Value + (attack.Groups[1].Value == "-" ? -bonus : bonus));
			}
			return null;
		}

		private static string Number(double value)
		{
			return Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);
		}
	}
}
