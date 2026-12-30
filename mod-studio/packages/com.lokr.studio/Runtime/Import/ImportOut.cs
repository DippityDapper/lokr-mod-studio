using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Import
{
	/// <summary>What the pieces of units, abilities and roster entries put into an import's output, with their pack's renames: the mod's own units and abilities in its own file, each of the game's it replaces a patch making the game's the old mod's whole (its keys, each object the two share patched so in turn, every key only the game's has taken out with $remove), a hero's roster entry as the workbench writes it (a game hero's a patch of what differs), a tavern recruit block (the prototype loader's) as the game's offer.</summary>
	internal static class ImportOut
	{
		/// <summary>The keys of the recruit block the game reads on a roster entry.</summary>
		private static readonly string[] RecruitKeys = { "unit", "gold", "gems", "weight", "requiresTag", "unlockAchievement", "quests" };

		/// <summary>Puts a piece of units into the output: the mod's own in its file, each game unit it replaces in a patch of the game's file.</summary>
		public static void Units(ImportOutput output, ImportItem item, ImportPack pack)
		{
			JSONNode json = WithRenames(item.Json, pack);
			ImportGame game = ImportGame.Game;
			JSONObject own = new JSONObject();
			foreach (KeyValuePair<string, JSONNode> unit in json["units"].Linq.ToList())
			{
				string original = item.UnitIds.FirstOrDefault(i => ImportDecide.Renamed(pack, i) == unit.Key) ?? unit.Key;
				ImportGameUnit replaced = pack.ReplacesUnits.Contains(original) ? game.Unit(original) : null;
				if (replaced == null)
				{
					own[unit.Key] = unit.Value;
					continue;
				}
				string path = CharacterUnits.Folder + "/" + replaced.File + ".patch.json";
				JSONNode patch = output.Units.TryGetValue(path, out (JSONNode json, ImportItem item) found) ? found.json : new JSONObject();
				JSONNode at = patch;
				foreach (string step in replaced.Character != null ? new[] { "characters", replaced.Character, "levels" } : new[] { "units" })
				{
					if (!at[step].IsObject)
					{
						at[step] = new JSONObject();
					}
					at = at[step];
				}
				at[unit.Key] = Replacing(replaced.Own, unit.Value);
				output.Units[path] = (patch, item);
			}
			if (own.Count > 0)
			{
				JSONObject file = new JSONObject();
				file["units"] = own;
				output.Units[item.Target] = (file, item);
			}
		}

		/// <summary>Puts a piece of abilities into the output: the mod's own in its file, each game ability it replaces in a patch of the game's file.</summary>
		public static void Abilities(ImportOutput output, ImportItem item, ImportPack pack)
		{
			JSONNode json = WithRenames(item.Json, pack);
			ImportGame game = ImportGame.Game;
			JSONObject own = new JSONObject();
			foreach (KeyValuePair<string, JSONNode> ability in json.Linq.ToList())
			{
				string original = item.AbilityIds.FirstOrDefault(i => ImportDecide.Renamed(pack, i) == ability.Key) ?? ability.Key;
				if (!pack.ReplacesAbilities.Contains(original) || game.Ability(original) == null)
				{
					own[ability.Key] = ability.Value;
					continue;
				}
				string path = Lokr.Studio.AbilityFiles.Folder + "/" + game.AbilityFile(original) + ".patch.json";
				JSONNode patch = output.Abilities.TryGetValue(path, out (JSONNode json, ImportItem item) found) ? found.json : new JSONObject();
				patch[ability.Key] = Replacing(game.Ability(original), ability.Value);
				output.Abilities[path] = (patch, item);
			}
			if (own.Count > 0)
			{
				output.Abilities[item.Target] = (own, item);
			}
		}

		/// <summary>A JSON tree with its pack's renamed ids given their new names wherever they stand whole (keys and values).</summary>
		internal static JSONNode WithRenames(JSONNode json, ImportPack pack)
		{
			string text = CharacterJson.Write(json);
			if (pack.Renames.Count > 0)
			{
				Regex pattern = new Regex("(?<![A-Za-z0-9_])(" + string.Join("|", pack.Renames.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape)) + ")(?![A-Za-z0-9_])");
				text = pattern.Replace(text, m => pack.Renames[m.Value]);
			}
			return CharacterJson.Read(text);
		}

		/// <summary>A patch that makes a game's object the given one, as the old mods replaced a block whole: the new object's keys, each object the two share patched so in turn, and every key only the game's has taken out ($remove).</summary>
		public static JSONNode Replacing(JSONNode game, JSONNode replacement)
		{
			if (CharacterJson.Missing(game) || !game.IsObject || !replacement.IsObject)
			{
				return replacement.Clone();
			}
			JSONObject patch = new JSONObject();
			foreach (KeyValuePair<string, JSONNode> pair in replacement.Linq)
			{
				patch[pair.Key] = game.HasKey(pair.Key) && game[pair.Key].IsObject && pair.Value.IsObject ? Replacing(game[pair.Key], pair.Value) : pair.Value.Clone();
			}
			JSONObject remove = new JSONObject();
			foreach (KeyValuePair<string, JSONNode> pair in game.Linq.Where(p => !replacement.HasKey(p.Key)))
			{
				remove[pair.Key] = true;
			}
			if (remove.Count > 0)
			{
				patch["$remove"] = remove;
			}
			return patch;
		}

		/// <summary>Puts a roster piece into the output: each hero's roster file as the workbench writes it (roster/&lt;unique id&gt;.json: id, legend, locked, unlockAchievement, recruit), a game hero's a patch of what differs (its place among the legends or companions stays the game's), the recruit lines English text by the hero's keys.</summary>
		public static void Roster(ImportOutput output, ImportItem item, ImportPack pack, List<JSONNode> entries, bool legend)
		{
			ImportGame game = ImportGame.Game;
			foreach (JSONNode entry in entries)
			{
				string hero = ImportDecide.Renamed(pack, entry["id"].Value);
				JSONNode shipped = game.Roster(hero);
				bool locked = entry.HasKey("locked") ? entry["locked"].AsBool : shipped != null && shipped.HasKey("locked") && shipped["locked"].AsBool;
				string unlock = entry.HasKey("unlockAchievement") ? entry["unlockAchievement"].Value : shipped != null && shipped.HasKey("unlockAchievement") ? shipped["unlockAchievement"].Value : "";
				JSONObject recruit = entry.HasKey("recruit") ? Recruit(hero, entry["recruit"], (key, text) => output.AddText(CharacterText.English, key, text, item), item.Notes) : null;
				JSONObject made = new JSONObject();
				made["id"] = hero;
				if (shipped == null)
				{
					if (legend)
					{
						made["legend"] = true;
					}
					made["locked"] = locked;
					if (!string.IsNullOrEmpty(unlock))
					{
						made["unlockAchievement"] = unlock;
					}
					if (recruit != null)
					{
						made["recruit"] = recruit;
					}
					output.Files[CharacterFiles.RosterFolder + "/" + hero + ".json"] = (Encoding.UTF8.GetBytes(CharacterJson.Write(made)), item);
					continue;
				}
				if (locked != (shipped.HasKey("locked") && shipped["locked"].AsBool))
				{
					made["locked"] = locked;
				}
				if (unlock != (shipped.HasKey("unlockAchievement") ? shipped["unlockAchievement"].Value : ""))
				{
					made["unlockAchievement"] = unlock;
				}
				if (recruit != null)
				{
					made["recruit"] = recruit;
				}
				if (made.Count > 1)
				{
					output.Files[CharacterFiles.RosterFolder + "/" + hero + ".patch.json"] = (Encoding.UTF8.GetBytes(CharacterJson.Write(made)), item);
				}
			}
		}

		/// <summary>A roster entry's recruit block as the game's offer: one already in the game's shape kept (its known keys); the prototype loader's (mode, archetypeId, properties, taverns, excludedTavernIds) turned into it: its unit when not the hero, its costs, weight, needed hero tag and achievement, its taverns (whitelist) or every game quest drawing recruits but those excluded (blacklist) as the quests it's met in, its lines (talkLabel, dialogText, recruitLabel) English text by the hero's keys given to line. What isn't kept is noted. Null for a block that isn't an object.</summary>
		internal static JSONObject Recruit(string hero, JSONNode block, Action<string, string> line, List<string> notes)
		{
			if (!block.IsObject)
			{
				notes.Add(StudioText.Get("import.note.recruit_not_block", ("hero", hero)));
				return null;
			}
			string[] loader = { "mode", "archetypeId", "recruitCheckTag", "properties", "taverns", "excludedTavernIds" };
			JSONObject recruit = new JSONObject();
			if (!block.Linq.Any(p => loader.Contains(p.Key)))
			{
				foreach (KeyValuePair<string, JSONNode> pair in block.Linq.Where(p => RecruitKeys.Contains(p.Key)))
				{
					recruit[pair.Key] = pair.Value;
				}
				List<string> others = block.Linq.Select(p => p.Key).Where(k => !RecruitKeys.Contains(k)).ToList();
				if (others.Count > 0)
				{
					notes.Add(StudioText.Get("import.note.recruit_unknown", ("hero", hero), ("keys", StudioText.List(others))));
				}
				return recruit;
			}
			string mode = block.HasKey("mode") ? block["mode"].Value.ToLowerInvariant() : "all";
			List<JSONNode> taverns = block["taverns"].Children.Where(t => t.IsObject && !string.IsNullOrEmpty(t["tavernId"].Value)).ToList();
			JSONNode properties = mode == "whitelist" && taverns.Count > 0 && taverns[0]["properties"].IsObject ? taverns[0]["properties"] : block["properties"];
			string unit = block["archetypeId"].Value;
			if (!string.IsNullOrEmpty(unit) && unit != hero)
			{
				recruit["unit"] = unit;
			}
			int gold = properties.HasKey("goldCost") ? properties["goldCost"].AsInt : 0;
			int gems = properties.HasKey("gemCost") ? properties["gemCost"].AsInt : 0;
			if (gold > 0)
			{
				recruit["gold"] = gold;
			}
			if (gems > 0)
			{
				recruit["gems"] = gems;
			}
			double weight = properties.HasKey("weight") ? Math.Max(0, properties["weight"].AsDouble) : 1;
			if (!string.IsNullOrEmpty(properties["requiresHeroTag"].Value))
			{
				recruit["requiresTag"] = properties["requiresHeroTag"].Value;
			}
			if (!string.IsNullOrEmpty(properties["unlockAchievement"].Value))
			{
				recruit["unlockAchievement"] = properties["unlockAchievement"].Value;
			}
			List<string> quests = new List<string>();
			if (mode == "whitelist")
			{
				quests = taverns.Select(t => t["tavernId"].Value).Distinct().ToList();
				if (quests.Count == 0)
				{
					weight = 0;
					notes.Add(StudioText.Get("import.note.recruit_no_tavern", ("hero", hero)));
				}
				List<string> own = taverns.Skip(1).Where(t => t["properties"].IsObject && CharacterJson.Write(t["properties"]) != CharacterJson.Write(properties)).Select(t => t["tavernId"].Value).ToList();
				if (own.Count > 0)
				{
					notes.Add(StudioText.Get("import.note.recruit_one_offer", ("hero", hero), ("first", taverns[0]["tavernId"].Value), ("others", StudioText.List(own))));
				}
			}
			else if (mode == "blacklist")
			{
				HashSet<string> excluded = new HashSet<string>(block["excludedTavernIds"].Children.Select(t => t.Value), StringComparer.Ordinal);
				quests = HeroWords.RecruitQuests.Where(q => !excluded.Contains(q)).ToList();
			}
			if (Math.Abs(weight - 1) > 1e-6)
			{
				recruit["weight"] = weight;
			}
			if (quests.Count > 0)
			{
				JSONArray met = new JSONArray();
				quests.ForEach(q => met.Add(q));
				recruit["quests"] = met;
			}
			foreach ((string field, RecruitLine which) in new[] { ("talkLabel", RecruitLine.Talk), ("dialogText", RecruitLine.Text), ("recruitLabel", RecruitLine.Join) })
			{
				if (!string.IsNullOrEmpty(properties[field].Value))
				{
					line(CharacterIds.RecruitText(hero, which), properties[field].Value);
				}
			}
			if (!string.IsNullOrEmpty(block["recruitCheckTag"].Value))
			{
				notes.Add(StudioText.Get("import.note.recruit_check_tag", ("hero", hero), ("tag", block["recruitCheckTag"].Value)));
			}
			return recruit;
		}
	}
}
