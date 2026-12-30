using System.Text.RegularExpressions;
using Lokr.Studio.Texts;

namespace Lokr.Studio
{
	/// <summary>Values of a modder's own on the workbench (B1): the numbers each typed field takes (NumberRule), and names read from what is typed as the game takes them (an id, an animation event, a sound moment, a language code, a colour), else null with why not in words (a sentence).</summary>
	public static class OwnValues
	{
		/// <summary>The longest id, event or moment name taken.</summary>
		public const int MostLength = 64;

		private static readonly Regex IdLetters = new Regex("^[A-Za-z0-9_]+$");

		private static readonly Regex NameLetters = new Regex("^[A-Za-z][A-Za-z0-9_]*$");

		private static readonly Regex LanguageLetters = new Regex("^[a-z]{2,3}(-[a-z0-9]{2,8})*$");

		private static readonly Regex HexLetters = new Regex("^[0-9a-fA-F]{3}$|^[0-9a-fA-F]{6}$");

		/// <summary>A character's size as a percent of a game hero's height, typed (steps go from 10% to 400%).</summary>
		public static NumberRule Size => NumberRule.Decimal(WorkbenchSession.LeastTypedSize, WorkbenchSession.MostTypedSize, 1);

		/// <summary>Its own art's detail: the tallest its figure is written, in pixels, or 0 for as drawn.</summary>
		public static NumberRule Detail => NumberRule.Wholes(LeastDetail, Art.FlipbookWriter.MostAtlas).With(0, StudioText.Get("workbench.art.detail_full"));

		/// <summary>The fewest pixels tall a figure is written at when a detail is typed.</summary>
		public const int LeastDetail = 32;

		/// <summary>An animation's frames a second, typed (decimals, and past the 60 the steps stop at).</summary>
		public static NumberRule Fps => NumberRule.Decimal(AnimationDetailsEditing.LeastTypedFps, AnimationDetailsEditing.MostTypedFps, 2);

		/// <summary>A recruit's price in gold (the game reads a whole number).</summary>
		public static NumberRule Gold => NumberRule.Wholes(0, 99999);

		/// <summary>A recruit's price in gems (the game reads a whole number).</summary>
		public static NumberRule Gems => NumberRule.Wholes(0, 9999);

		/// <summary>How often a recruit is met beside the game's heroes, each of them 1 (0: never).</summary>
		public static NumberRule Weight => NumberRule.Decimal(0, 100, 2);

		/// <summary>A mod sound's loudness, as a percent (the game's volume from 0 to 1).</summary>
		public static NumberRule Loudness => NumberRule.Wholes(0, 100);

		/// <summary>A typed number's box (TypedBox.Number) with a short hint of its own while empty (null: the range in words).</summary>
		public static TypedBox NumberBox(UnityEngine.Transform parent, string name, string label, double? now, NumberRule rule, System.Func<double, string> use, float width, float textSize, string hint)
		{
			return TypedBox.Text(parent, name, label, now.HasValue ? TypedNumber.Show(now.Value, rule) : "", text =>
			{
				double? value = TypedNumber.Read(text, rule, out string problem);
				return value.HasValue ? use(value.Value) : problem;
			}, width, textSize, hint ?? TypedNumber.RangeWords(rule));
		}

		/// <summary>An id as typed (an achievement, a tag, a quest): letters, digits and _, at most MostLength; null with why not.</summary>
		public static string Id(string typed, out string problem)
		{
			string text = (typed ?? "").Trim();
			problem = text.Length == 0 ? StudioText.Sentence(StudioText.Get("workbench.own.id_empty")) : text.Length > MostLength ? StudioText.Sentence(StudioText.Get("workbench.own.too_long", ("most", MostLength))) : !IdLetters.IsMatch(text) ? StudioText.Sentence(StudioText.Get("workbench.own.id_letters", ("typed", text))) : null;
			return problem == null ? text : null;
		}

		/// <summary>An animation event's or sound moment's name as typed: a letter, then letters, digits and _, at most MostLength; null with why not.</summary>
		public static string Name(string typed, out string problem)
		{
			string text = (typed ?? "").Trim();
			problem = text.Length == 0 ? StudioText.Sentence(StudioText.Get("workbench.own.name_empty")) : text.Length > MostLength ? StudioText.Sentence(StudioText.Get("workbench.own.too_long", ("most", MostLength))) : !NameLetters.IsMatch(text) ? StudioText.Sentence(StudioText.Get("workbench.own.name_letters", ("typed", text))) : null;
			return problem == null ? text : null;
		}

		/// <summary>A language's code as typed, as a mod's strings file is named (lower case, - between its parts: pl, pt-br, eo); null with why not.</summary>
		public static string Language(string typed, out string problem)
		{
			string code = TextLanguages.Code((typed ?? "").Trim());
			problem = code.Length == 0 ? StudioText.Sentence(StudioText.Get("workbench.own.language_empty")) : !LanguageLetters.IsMatch(code) ? StudioText.Sentence(StudioText.Get("workbench.own.language_letters", ("typed", typed.Trim()))) : null;
			return problem == null ? code : null;
		}

		/// <summary>A colour as typed (#rrggbb, rrggbb or #rgb), as the game reads a portrait's background: six hex digits, lower case, no #; null with why not.</summary>
		public static string Colour(string typed, out string problem)
		{
			string text = (typed ?? "").Trim().TrimStart('#');
			if (!HexLetters.IsMatch(text))
			{
				problem = StudioText.Sentence(StudioText.Get("workbench.own.colour", ("typed", (typed ?? "").Trim())));
				return null;
			}
			problem = null;
			if (text.Length == 3)
			{
				text = new string(new[] { text[0], text[0], text[1], text[1], text[2], text[2] });
			}
			return text.ToLowerInvariant();
		}
	}
}
