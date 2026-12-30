using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Lokr.Studio.Abilities
{
	/// <summary>An ability's player-facing description, from the same templates as its sentence, in the language in use: for the program (each amount as its number for a user of a known Damage, else its formula) or for the game (an amount of its user's Damage as the game's {placeholder} of its AbilitySpecial value, a spread one as its least and most ({minDamage}–{maxDamage}), which the game fills for each hero and level; every other number as it is), plain text without the sentence's slots. Null for an advanced ability, whose text is its modder's own.</summary>
	public static class AbilityDescription
	{
		/// <summary>The description as the program shows it: numbers for a user of this Damage, else the formulas ("Damage + 2").</summary>
		public static string Of(AbilityDraft draft, string caster = null, int? attackDamage = null)
		{
			if (draft.IsAdvanced)
			{
				return null;
			}
			Func<AbilityEffect, int, string> words = (effect, place) => attackDamage.HasValue ? AbilityWords.Number(effect.Amount, attackDamage.Value) : AbilityWords.Formula(effect.Amount);
			return Plain(AbilitySentence.With(draft, caster, words).Text);
		}

		/// <summary>The description for the mod's text (the ability's SKILL_&lt;id&gt;_DESCRIPTION): an amount of its user's Damage as {name}, its AbilitySpecial value, for the game to fill.</summary>
		public static string ForGame(AbilityDraft draft, string caster = null)
		{
			if (draft.IsAdvanced)
			{
				return null;
			}
			IReadOnlyDictionary<int, string> names = AbilityJson.AmountNames(draft);
			IReadOnlyDictionary<int, (string least, string most)> ranges = AbilityJson.AmountRanges(draft);
			Func<AbilityEffect, int, string> words = (effect, place) =>
			{
				if (!effect.Amount.FromAttack)
				{
					return effect.Amount.IsRange ? AbilityWords.Range(effect.Amount.Least, effect.Amount.Most) : AbilityWords.Formula(effect.Amount);
				}
				if (ranges.TryGetValue(place, out (string least, string most) range))
				{
					return AbilityWords.Range("{" + range.least + "}", "{" + range.most + "}");
				}
				return names.TryGetValue(place, out string name) ? "{" + name + "}" : AbilityWords.Formula(effect.Amount);
			};
			return Plain(AbilitySentence.With(draft, caster, words).Text);
		}

		/// <summary>Text without any rich-text tags.</summary>
		private static string Plain(string text)
		{
			return Regex.Replace(text ?? "", "<[^>]*>", "");
		}
	}
}
