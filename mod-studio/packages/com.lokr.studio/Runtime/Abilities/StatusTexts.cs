using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lokr.Studio.Abilities
{
	/// <summary>The words of the statuses an ability defines: the game asks every modifier with an icon for its COMBAT_MODIFIER_&lt;LocalizationId&gt;_TITLE and _DESCRIPTION texts (its check-content reports one without them, and the fight shows the icon with no words), so saving an ability gives each of its statuses that has none a name and a line (the made-for-you statuses' own words, a status card's stats), and Share this mod lists a status of the mod's still without them.</summary>
	public static class StatusTexts
	{
		/// <summary>The problem code of a status with an icon but no name or description text.</summary>
		public const string NoText = "status_no_text";

		/// <summary>The statuses of an ability's JSON the game shows (those with an icon): each modifier's id and the id its texts are named by (its LocalizationId, else its own).</summary>
		public static List<(string modifier, string textId)> Shown(OrderedJson ability)
		{
			List<(string, string)> shown = new List<(string, string)>();
			foreach (KeyValuePair<string, OrderedJson> member in ability?["Modifiers"]?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>())
			{
				if (member.Value.IsObject && !string.IsNullOrWhiteSpace(member.Value["Icon"]?.Text))
				{
					string textId = member.Value["LocalizationId"]?.Text;
					shown.Add((member.Key, string.IsNullOrWhiteSpace(textId) ? member.Key : textId.Trim()));
				}
			}
			return shown;
		}

		/// <summary>A status's name's and description's text keys by the id its texts are named by.</summary>
		public static (string title, string description) Keys(string textId)
		{
			return ("COMBAT_MODIFIER_" + textId + "_TITLE", "COMBAT_MODIFIER_" + textId + "_DESCRIPTION");
		}

		/// <summary>The statuses of an ability's JSON shown with no name or no description in English, by modifier id: text gives a key's words (the mod's and the game's; null or empty: none).</summary>
		public static List<string> Missing(OrderedJson ability, Func<string, string> text)
		{
			List<string> missing = new List<string>();
			foreach ((string modifier, string textId) in Shown(ability))
			{
				(string title, string description) = Keys(textId);
				if (string.IsNullOrWhiteSpace(text(title)) || string.IsNullOrWhiteSpace(text(description)))
				{
					missing.Add(modifier);
				}
			}
			return missing;
		}

		/// <summary>The words saving an ability gives each status it shows that has none (text: a key's words now, the mod's and the game's; abilityName its name, for a status it says nothing else of): a made-for-you status's own ("More damage", "Deals 2 more damage."), a status card's stats and states, else its id in words.</summary>
		public static Dictionary<string, string> Defaults(AbilityDraft draft, OrderedJson ability, Func<string, string> text, string abilityName)
		{
			Dictionary<string, string> made = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach ((string modifier, string textId) in Shown(ability))
			{
				(string title, string description) = Keys(textId);
				(string name, string line) = Words(draft, ability["Modifiers"][modifier], modifier, abilityName);
				if (string.IsNullOrWhiteSpace(text(title)))
				{
					made[title] = name;
				}
				if (string.IsNullOrWhiteSpace(text(description)))
				{
					made[description] = line;
				}
			}
			return made;
		}

		/// <summary>A status's name and line from what it is: a made-for-you one by its kind, a status card by its stats and states, else its id in words and the ability giving it.</summary>
		private static (string name, string line) Words(AbilityDraft draft, OrderedJson body, string modifier, string abilityName)
		{
			string id = Regex.Escape(draft.Id ?? "");
			int Count(string stat) => (int)Math.Round(body?["PropertiesAdd"]?[stat]?.Number ?? 0);
			if (Regex.IsMatch(modifier, "^" + id + "_shield(_[0-9]+)?$"))
			{
				return (StudioText.Get("status_text.shield.name"), StudioText.Sentence(StudioText.Get("status_text.shield.line")));
			}
			if (Regex.IsMatch(modifier, "^" + id + "_damage_up(_[0-9]+)?$"))
			{
				return (StudioText.Get("status_text.damage_up.name"), StudioText.Sentence(StudioText.Plural("status_text.damage_up.line", Count("extraDamage"))));
			}
			if (Regex.IsMatch(modifier, "^" + id + "_armor_up(_[0-9]+)?$"))
			{
				return (StudioText.Get("status_text.armor_up.name"), StudioText.Sentence(StudioText.Plural("status_text.armor_up.line", Count("armor_max"))));
			}
			string readable = GameNames.ReadableStatus(modifier);
			string named = string.IsNullOrEmpty(readable) ? modifier : char.ToUpper(readable[0], CultureInfo.InvariantCulture) + readable.Substring(1);
			StatusCard card = draft.Statuses.FirstOrDefault(c => c.Id == modifier);
			if (card != null && (card.Body.Stats.Count > 0 || card.Body.States.Count > 0))
			{
				return (named, StudioText.Sentence(StudioText.Get("status_text.card.line", ("what", AbilityWords.Body(card.Body)))));
			}
			return (named, StudioText.Sentence(StudioText.Get("status_text.other.line", ("ability", string.IsNullOrWhiteSpace(abilityName) ? draft.Id ?? "" : abilityName))));
		}
	}
}
