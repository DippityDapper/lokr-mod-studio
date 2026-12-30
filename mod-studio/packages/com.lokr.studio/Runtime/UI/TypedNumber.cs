using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Lokr.Studio
{
	/// <summary>What a number typed into a field may be: its least and most, whole or with decimals (at most Decimals places kept), a % sign allowed after it, and one value that stands for something said in words (a status's −1 "for good"), typed as the number or as those words.</summary>
	public sealed class NumberRule
	{
		/// <summary>The least it can be.</summary>
		public double Least;

		/// <summary>The most it can be.</summary>
		public double Most = double.MaxValue;

		/// <summary>Whether only whole numbers are taken.</summary>
		public bool Whole = true;

		/// <summary>The decimal places kept of a number with decimals (rounded to them).</summary>
		public int Decimals = 2;

		/// <summary>A value outside Least to Most that is taken too (−1 for good), or null.</summary>
		public double? Special;

		/// <summary>The words that stand for Special (typed or shown, in the language in use), or null.</summary>
		public string SpecialWords;

		/// <summary>A rule for whole numbers from least to most.</summary>
		public static NumberRule Wholes(double least, double most)
		{
			return new NumberRule { Least = least, Most = most, Whole = true };
		}

		/// <summary>A rule for numbers with decimals (decimals places kept) from least to most.</summary>
		public static NumberRule Decimal(double least, double most, int decimals = 2)
		{
			return new NumberRule { Least = least, Most = most, Whole = false, Decimals = decimals };
		}

		/// <summary>The same rule with a value outside its range taken too, standing for these words.</summary>
		public NumberRule With(double special, string words)
		{
			return new NumberRule { Least = Least, Most = Most, Whole = Whole, Decimals = Decimals, Special = special, SpecialWords = words };
		}
	}

	/// <summary>Reads numbers typed into the program's fields as the game takes them (beside its lists, sliders and steppers): a number with a point or a comma for its decimals, a leading + or − (also the typographic minus), a % after it, and two numbers as a range ("3 to 5", "3-5", "3–5", "3..5"); a value out of its rule's range, or with decimals where only whole numbers are taken, is refused with the reason in words, nothing changed.</summary>
	public static class TypedNumber
	{
		private static readonly Regex Range = new Regex("^\\s*([+\\-−]?[0-9]+(?:[.,][0-9]+)?)\\s*(?:\\.\\.|–|—|~|-|\\s+(?<word>\\p{L}+)\\s+)\\s*([+\\-−]?[0-9]+(?:[.,][0-9]+)?)\\s*$");

		/// <summary>A typed number by its rule, or null with why not in words (a sentence) in problem: empty, not a number, decimals where only whole numbers are taken, or out of its range (the range said, and its special value's words).</summary>
		public static double? Read(string typed, NumberRule rule, out string problem)
		{
			problem = null;
			string text = (typed ?? "").Trim();
			if (rule.Special.HasValue && !string.IsNullOrEmpty(rule.SpecialWords) && string.Equals(text, rule.SpecialWords.Trim(), StringComparison.CurrentCultureIgnoreCase))
			{
				return rule.Special.Value;
			}
			if (text.Length == 0)
			{
				problem = StudioText.Sentence(StudioText.Get("typed.empty", ("range", RangeWords(rule))));
				return null;
			}
			if (!Parse(text, out double value))
			{
				problem = StudioText.Sentence(StudioText.Get("typed.not_number", ("typed", text), ("range", RangeWords(rule))));
				return null;
			}
			if (rule.Special.HasValue && Math.Abs(value - rule.Special.Value) < 1e-9)
			{
				return rule.Special.Value;
			}
			if (rule.Whole && Math.Abs(value - Math.Round(value)) > 1e-9)
			{
				problem = StudioText.Sentence(StudioText.Get("typed.not_whole", ("typed", Show(value, NumberRule.Decimal(value, value, 6))), ("range", RangeWords(rule))));
				return null;
			}
			double kept = rule.Whole ? Math.Round(value) : Math.Round(value, Math.Max(0, rule.Decimals), MidpointRounding.AwayFromZero);
			if (kept < rule.Least - 1e-9)
			{
				problem = StudioText.Sentence(StudioText.Get("typed.too_low", ("typed", Show(kept, rule)), ("least", Show(rule.Least, rule)), ("range", RangeWords(rule))));
				return null;
			}
			if (kept > rule.Most + 1e-9)
			{
				problem = StudioText.Sentence(StudioText.Get("typed.too_high", ("typed", Show(kept, rule)), ("most", Show(rule.Most, rule)), ("range", RangeWords(rule))));
				return null;
			}
			return kept;
		}

		/// <summary>A typed whole number by its rule (Read), or null with why not.</summary>
		public static int? ReadWhole(string typed, NumberRule rule, out string problem)
		{
			double? value = Read(typed, rule, out problem);
			return value.HasValue ? (int)Math.Round(value.Value) : (int?)null;
		}

		/// <summary>A typed range of two numbers ("3 to 5", "3-5", or one number for both ends) by its rule, each end read as Read does, the lower first; null with why not (a range whose ends are the wrong way round is turned the right way).</summary>
		public static (double least, double most)? ReadRange(string typed, NumberRule rule, out string problem)
		{
			string text = (typed ?? "").Trim();
			Match match = Range.Match(text);
			if (match.Success && (!match.Groups["word"].Success || IsRangeWord(match.Groups["word"].Value)))
			{
				double? first = Read(match.Groups[1].Value, rule, out problem);
				if (!first.HasValue)
				{
					return null;
				}
				double? second = Read(match.Groups[2].Value, rule, out problem);
				if (!second.HasValue)
				{
					return null;
				}
				return (Math.Min(first.Value, second.Value), Math.Max(first.Value, second.Value));
			}
			double? one = Read(text, rule, out problem);
			if (!one.HasValue)
			{
				if (match.Success || Regex.IsMatch(text, "[0-9].*\\s.*[0-9]"))
				{
					problem = StudioText.Sentence(StudioText.Get("typed.not_range", ("typed", text), ("example", StudioText.Get("typed.range_example"))));
				}
				return null;
			}
			return (one.Value, one.Value);
		}

		/// <summary>Whether a word joins a range's two numbers: the language's (typed.range_word) or English "to".</summary>
		private static bool IsRangeWord(string word)
		{
			return string.Equals(word, StudioText.Get("typed.range_word"), StringComparison.CurrentCultureIgnoreCase) || string.Equals(word, "to", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>Reads a number as it may be typed: a leading + or − (or the typographic minus), a point or a comma for its decimals, a % after it; whether it is one.</summary>
		public static bool Parse(string text, out double value)
		{
			string clean = (text ?? "").Trim().Replace('−', '-').Replace(" ", "");
			if (clean.EndsWith("%", StringComparison.Ordinal))
			{
				clean = clean.Substring(0, clean.Length - 1);
			}
			if (clean.IndexOf('.') < 0 && clean.Count(',') == 1)
			{
				clean = clean.Replace(',', '.');
			}
			return double.TryParse(clean, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value);
		}

		/// <summary>A number as a field shows it: whole, or with up to its rule's decimals (trailing zeros left out), its special value as its words.</summary>
		public static string Show(double value, NumberRule rule = null)
		{
			if (rule != null && rule.Special.HasValue && Math.Abs(value - rule.Special.Value) < 1e-9 && !string.IsNullOrEmpty(rule.SpecialWords))
			{
				return rule.SpecialWords;
			}
			int decimals = rule == null ? 2 : rule.Whole ? 0 : Math.Max(0, rule.Decimals);
			return Math.Round(value, decimals, MidpointRounding.AwayFromZero).ToString(decimals == 0 ? "0" : "0." + new string('#', decimals), CultureInfo.InvariantCulture);
		}

		/// <summary>The numbers a rule takes in words ("a whole number from 1 to 30", "a number from 0.1 to 10", and its special value's: "or −1 for good").</summary>
		public static string RangeWords(NumberRule rule)
		{
			string least = Show(rule.Least, rule);
			string range;
			if (rule.Most >= double.MaxValue / 2)
			{
				if (rule.Whole)
				{
					range = StudioText.Get("typed.range_whole_from", ("least", least));
				}
				else
				{
					range = StudioText.Get("typed.range_from", ("least", least));
				}
			}
			else if (rule.Whole)
			{
				range = StudioText.Get("typed.range_whole", ("least", least), ("most", Show(rule.Most, rule)));
			}
			else
			{
				range = StudioText.Get("typed.range", ("least", least), ("most", Show(rule.Most, rule)));
			}
			if (rule.Special.HasValue)
			{
				range = StudioText.Get("typed.range_special", ("range", range), ("special", Show(rule.Special.Value, NumberRule.Decimal(rule.Special.Value, rule.Special.Value))), ("words", rule.SpecialWords ?? ""));
			}
			return range;
		}

		private static int Count(this string text, char letter)
		{
			int count = 0;
			foreach (char c in text)
			{
				if (c == letter)
				{
					count++;
				}
			}
			return count;
		}
	}
}
