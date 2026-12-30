using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Lokr.Studio.Characters
{
	/// <summary>The names a character goes by in the game's files: its id (made from its name, kept once saved), its levels' unit ids, its name key and the text keys the game reads for its name, lore, recruit lines and pictures.</summary>
	public static class CharacterIds
	{
		/// <summary>The id given when a name has no letter or digit the game's ids can hold (a name in another script).</summary>
		public const string Fallback = "Character";

		/// <summary>The most levels a character has (the game drops a fourth).</summary>
		public const int MaxLevels = 3;

		/// <summary>An id made from a name: its words joined, each starting with a capital (Bog troll: BogTroll), accents dropped, only letters A to Z and digits kept, a letter first; Fallback when nothing is left; with 2, 3, ... after it while taken says it's in use.</summary>
		public static string FromName(string name, Func<string, bool> taken = null)
		{
			StringBuilder id = new StringBuilder();
			bool start = true;
			foreach (char c in (name ?? "").Normalize(NormalizationForm.FormD))
			{
				if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
				{
					continue;
				}
				if (c < 128 && char.IsLetterOrDigit(c))
				{
					id.Append(start ? char.ToUpperInvariant(c) : c);
					start = false;
				}
				else
				{
					start = true;
				}
			}
			string made = id.Length == 0 ? Fallback : char.IsDigit(id[0]) ? Fallback + id : id.ToString();
			if (taken == null || !taken(made))
			{
				return made;
			}
			for (int n = 2; ; n++)
			{
				if (!taken(made + n))
				{
					return made + n;
				}
			}
		}

		/// <summary>The unit ids of a new character's levels: its id for the first (as the kit and the game's companions name it, so the hero, its unique id and its first unit share one id), then &lt;id&gt;Lvl2 and &lt;id&gt;Lvl3.</summary>
		public static List<string> LevelIds(string id, int count)
		{
			return Enumerable.Range(1, Math.Max(1, Math.Min(MaxLevels, count))).Select(place => place == 1 ? id : id + "Lvl" + place).ToList();
		}

		/// <summary>The unit id of a level added after these: the last one's with its place counted on when it ends in Lvl&lt;n&gt; (RLMyHeroLvl2: RLMyHeroLvl3), else &lt;id&gt;Lvl&lt;place&gt;.</summary>
		public static string NextLevelId(string id, IReadOnlyList<string> levels)
		{
			int place = levels.Count + 1;
			System.Text.RegularExpressions.Match last = levels.Count == 0 ? null : System.Text.RegularExpressions.Regex.Match(levels[levels.Count - 1], "^(.+)Lvl([0-9]+)$");
			string made = last != null && last.Success ? last.Groups[1].Value + "Lvl" + place : (place == 1 ? id : id + "Lvl" + place);
			return levels.Contains(made) ? id + "Lvl" + place + "b" : made;
		}

		/// <summary>The name key a unit's own name gets, as the kit makes it: its id in capitals, words split by _ (BogTroll: BOG_TROLL, my_mod_hero: MY_MOD_HERO).</summary>
		public static string NameKey(string id)
		{
			StringBuilder key = new StringBuilder();
			for (int i = 0; i < id.Length; i++)
			{
				if (i > 0 && char.IsUpper(id[i]) && (char.IsLower(id[i - 1]) || (i + 1 < id.Length && char.IsLower(id[i + 1]))) && id[i - 1] != '_')
				{
					key.Append('_');
				}
				key.Append(char.ToUpperInvariant(id[i]));
			}
			return key.ToString();
		}

		/// <summary>The text key of a name key's first name, as the game reads it (UNIT_&lt;key&gt;_NAME_0001; _0002 and on are more names it picks among).</summary>
		public static string NameText(string nameKey)
		{
			return "UNIT_" + nameKey + "_NAME_0001";
		}

		/// <summary>The text key of a name key's name of a number (1: its first, UNIT_&lt;key&gt;_NAME_0001; 2 and on: the others the game picks among).</summary>
		public static string NameText(string nameKey, int number)
		{
			return "UNIT_" + nameKey + "_NAME_" + number.ToString("0000", System.Globalization.CultureInfo.InvariantCulture);
		}

		/// <summary>The text key of a hero's lore, the story the hero room tells (UNIT_&lt;key&gt;_LORE).</summary>
		public static string LoreText(string nameKey)
		{
			return "UNIT_" + nameKey + "_LORE";
		}

		/// <summary>The text key of one of a recruit's lines (RECRUIT_&lt;unique id&gt;_TALK, _TEXT or _JOIN).</summary>
		public static string RecruitText(string uniqueId, RecruitLine line)
		{
			return "RECRUIT_" + uniqueId + "_" + line.ToString().ToUpperInvariant();
		}

		/// <summary>The picture's name the game looks for in a hero's portrait slot (Asst_MiniPortrait&lt;unique id&gt;, ...), as mod-assets.md lists them.</summary>
		public static string PortraitPicture(PortraitSlot slot, string uniqueId)
		{
			switch (slot)
			{
				case PortraitSlot.Mini: return "Asst_MiniPortrait" + uniqueId;
				case PortraitSlot.Big: return "Asst_BigPortrait" + uniqueId;
				case PortraitSlot.Banner: return "Asst_Banner_" + uniqueId;
				case PortraitSlot.Map: return "Asst_MapPortrait" + uniqueId;
				case PortraitSlot.Challenge: return "Asst_ChallengePortrait" + uniqueId;
				default: return "Asst_MapMiniPortrait" + uniqueId;
			}
		}
	}
}
