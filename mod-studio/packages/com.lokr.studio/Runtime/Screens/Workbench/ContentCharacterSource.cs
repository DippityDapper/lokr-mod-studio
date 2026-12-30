using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Localization;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The characters module's view of the game (ICharacterSource) in the program: the base game's content as the program reads it (StudioContent.Game, through the game's own content layer, so it works in the player where the game's files are packed): its unit files, abilities, hero roster and English text, read once a session; a body's animations told by the workbench once its stage has shown it.</summary>
	public sealed class ContentCharacterSource : ICharacterSource
	{
		private static ContentCharacterSource game;

		private readonly Dictionary<string, CharacterUnit> units = new Dictionary<string, CharacterUnit>(StringComparer.Ordinal);

		private readonly HashSet<string> uniqueIds = new HashSet<string>(StringComparer.Ordinal);

		private readonly Dictionary<string, JSONNode> abilities = new Dictionary<string, JSONNode>(StringComparer.Ordinal);

		private readonly Dictionary<string, JSONNode> rosters = new Dictionary<string, JSONNode>(StringComparer.Ordinal);

		private readonly Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly Dictionary<string, IReadOnlyCollection<string>> bodies = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal);

		private readonly List<string> heroes = new List<string>();

		private List<string> unitIds;

		private readonly List<string> enemies = new List<string>();

		private readonly ContentSet set;

		/// <summary>The base game's content, read once a session.</summary>
		public static ContentCharacterSource Game => game ?? (game = new ContentCharacterSource(StudioContent.Game));

		/// <summary>The game's view read from a content set.</summary>
		public ContentCharacterSource(ContentSet set)
		{
			this.set = set;
			using (ContentSet.Use(set))
			{
				foreach (TextAsset asset in ContentFileSystem.LoadFolder(CharacterUnits.SystemFolder).Where(a => a != null))
				{
					CharacterUnitFile file = CharacterUnits.Read(asset.name, asset.text);
					foreach (CharacterUnit unit in file.Units)
					{
						if (!units.ContainsKey(unit.Id))
						{
							units[unit.Id] = unit;
						}
						if (unit.Own.HasKey("UniqueId"))
						{
							uniqueIds.Add(unit.Own["UniqueId"].Value);
						}
						if (asset.name.StartsWith("EnemiesDefinitions", StringComparison.Ordinal))
						{
							enemies.Add(unit.Id);
						}
					}
				}
				foreach (TextAsset asset in ContentFileSystem.LoadFolder(CharacterFiles.AbilitiesSystemFolder).Where(a => a != null))
				{
					JSONNode root = CharacterJson.Read(asset.text);
					if (CharacterJson.Missing(root) || !root.IsObject)
					{
						continue;
					}
					foreach (KeyValuePair<string, JSONNode> ability in root.Linq.Where(a => a.Value != null && a.Value.IsObject))
					{
						if (!abilities.ContainsKey(ability.Key))
						{
							abilities[ability.Key] = ability.Value;
						}
					}
				}
				ReadRoster();
			}
		}

		private void ReadRoster()
		{
			foreach (TextAsset asset in ContentFileSystem.LoadFolder(CharacterFiles.RosterSystemFolder).Where(a => a != null && a.name != "HeroRoster"))
			{
				JSONNode entry = CharacterJson.Read(asset.text);
				if (!CharacterJson.Missing(entry) && entry.IsObject && entry.HasKey("id"))
				{
					rosters[entry["id"].Value] = entry;
				}
			}
			TextAsset listed = ContentFileSystem.LoadFile(CharacterFiles.RosterSystemFolder + "/HeroRoster");
			JSONNode list = listed == null ? null : CharacterJson.Read(listed.text);
			List<string> order = new List<string>();
			foreach (string key in new[] { "legends", "companions" })
			{
				JSONNode named = CharacterJson.Missing(list) ? null : list[key];
				if (CharacterJson.Missing(named) || !named.IsArray)
				{
					continue;
				}
				foreach (JSONNode hero in named.Children)
				{
					string id = hero["id"].Value;
					if (string.IsNullOrEmpty(id))
					{
						continue;
					}
					order.Add(id);
					if (!rosters.ContainsKey(id))
					{
						rosters[id] = new JSONObject();
						rosters[id]["id"] = id;
					}
					if (key == "legends")
					{
						rosters[id]["legend"] = true;
					}
				}
			}
			foreach (string id in order.Concat(rosters.Keys.Except(order)).Distinct())
			{
				CharacterUnit first = units.Values.FirstOrDefault(u => u.Own.HasKey("UniqueId") && u.Own["UniqueId"].Value == id);
				if (first != null)
				{
					heroes.Add(first.Id);
				}
			}
		}

		/// <summary>The game's heroes on its roster by their first level's unit id, legends first.</summary>
		public IReadOnlyList<string> Heroes => heroes;

		/// <summary>Every unit id of the game, in its files' order.</summary>
		public IReadOnlyList<string> UnitIds => unitIds ?? (unitIds = units.Keys.ToList());

		/// <summary>The game's enemies by unit id.</summary>
		public IReadOnlyList<string> Enemies => enemies;

		/// <summary>The game's unit of this id as its file writes it, or null.</summary>
		public CharacterUnit Unit(string unitId)
		{
			return unitId != null && units.TryGetValue(unitId, out CharacterUnit unit) ? unit : null;
		}

		/// <summary>Whether a game hero has this unique id.</summary>
		public bool HasUniqueId(string uniqueId)
		{
			return uniqueId != null && uniqueIds.Contains(uniqueId);
		}

		/// <summary>An ability's behaviour flags as its file writes them (inherited from its parent), "" when it states none, null when the game hasn't it.</summary>
		public string AbilityBehavior(string abilityId)
		{
			for (int depth = 0; abilityId != null && depth < 50 && abilities.TryGetValue(abilityId, out JSONNode ability); depth++)
			{
				if (ability.HasKey("AbilityBehavior"))
				{
					return ability["AbilityBehavior"].Value;
				}
				if (!ability.HasKey("InheritsFrom"))
				{
					return "";
				}
				abilityId = ability["InheritsFrom"].Value;
			}
			return abilityId != null && abilities.ContainsKey(abilityId) ? "" : null;
		}

		/// <summary>The game's English text of a key (other languages aren't known here: null), as the game's own words.</summary>
		public string Text(string key, string language)
		{
			if (key == null || CharacterFiles.Language(language) != CharacterText.English)
			{
				return null;
			}
			if (texts.TryGetValue(key, out string known))
			{
				return known;
			}
			string text = null;
			using (ContentSet.Use(set))
			{
				try
				{
					text = LocalizationManager.instance.LocalizeString(key);
				}
				catch (Exception exception)
				{
					Debug.LogWarning("STUDIO_WORKBENCH no game text for " + key + ": " + exception.Message);
				}
			}
			text = string.IsNullOrEmpty(text) || text == key ? null : text;
			texts[key] = text;
			return text;
		}

		/// <summary>A game ability as its file writes it, or null.</summary>
		public JSONNode AbilityJson(string abilityId)
		{
			return abilityId != null && abilities.TryGetValue(abilityId, out JSONNode ability) ? ability : null;
		}

		/// <summary>A modifier a game ability defines, by name, or null (the index made on the first ask).</summary>
		public JSONNode ModifierJson(string name)
		{
			modifiers = modifiers ?? CharacterAnimations.Modifiers(abilities.Values);
			return name != null && modifiers.TryGetValue(name, out JSONNode modifier) ? modifier : null;
		}

		private Dictionary<string, JSONNode> modifiers;

		/// <summary>The animations a game body plays, as the workbench's stage told them (Tell), or null before it has shown that body.</summary>
		public IReadOnlyCollection<string> Animations(string model, string metaExo)
		{
			return bodies.TryGetValue(BodyKey(model, metaExo), out IReadOnlyCollection<string> known) ? known : null;
		}

		/// <summary>Remembers the animations a game body (its Model and rig) has, as the stage found them.</summary>
		public void Tell(string model, string metaExo, IEnumerable<string> animations)
		{
			if (!string.IsNullOrEmpty(model) && animations != null)
			{
				bodies[BodyKey(model, metaExo)] = animations.Distinct().ToList();
			}
		}

		/// <summary>A game hero's roster entry by its unique id, or null.</summary>
		public JSONNode Roster(string uniqueId)
		{
			return uniqueId != null && rosters.TryGetValue(uniqueId, out JSONNode entry) ? entry : null;
		}

		private static string BodyKey(string model, string metaExo)
		{
			return model + "|" + (metaExo ?? "");
		}
	}
}
