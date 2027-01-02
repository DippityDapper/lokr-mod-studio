using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Metagame.Map.Assigners;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Adventures
{
	/// <summary>An adventure's settings and the game's quests said in words for the adventure screen and its quest catalogue: a quest's node flag, category, difficulty, terrains and region; the map's orientation; the map generation's settings as one plain line (its kinds by the game's own token table, RoadQuestAssigner.typeMapping); how a headless run ended.</summary>
	public static class AdventureWords
	{
		/// <summary>The node flags the game's quests carry (kindFlag), for the catalogue's filter.</summary>
		public static readonly string[] Flags = { "Combat", "Challenge", "Enigma", "Recruit", "Store" };

		/// <summary>A node flag in words ("a fight"), or the flag itself for one the program doesn't know; "no flag" for none.</summary>
		public static string Flag(string flag)
		{
			switch (flag)
			{
				case null:
				case "": return StudioText.Get("quests.flag.none");
				case "Combat": return StudioText.Get("quests.flag.combat");
				case "Challenge": return StudioText.Get("quests.flag.challenge");
				case "Enigma": return StudioText.Get("quests.flag.enigma");
				case "Recruit": return StudioText.Get("quests.flag.recruit");
				case "Store": return StudioText.Get("quests.flag.store");
				default: return flag;
			}
		}

		/// <summary>A difficulty tag in words ("hard"), or the tag in lower case.</summary>
		public static string Difficulty(string tag)
		{
			switch (tag)
			{
				case null:
				case "": return null;
				case "EASY": return StudioText.Get("quests.difficulty.easy");
				case "NORMAL": return StudioText.Get("quests.difficulty.normal");
				case "HARD": return StudioText.Get("quests.difficulty.hard");
				case "ADVANCED": return StudioText.Get("quests.difficulty.advanced");
				default: return tag.ToLowerInvariant();
			}
		}

		/// <summary>A terrain tag in words: what follows TERRAIN_, in lower case with spaces ("woods").</summary>
		public static string Terrain(string tag)
		{
			if (string.IsNullOrEmpty(tag))
			{
				return null;
			}
			string name = tag.StartsWith(ContentCatalogue.TerrainPrefix, StringComparison.Ordinal) ? tag.Substring(ContentCatalogue.TerrainPrefix.Length) : tag;
			return name.Replace('_', ' ').ToLowerInvariant();
		}

		/// <summary>A category tag in words ("a fight"), the tag in lower case for one the program doesn't know.</summary>
		public static string Category(string tag)
		{
			switch (tag)
			{
				case null:
				case "": return null;
				case "COMBAT": return StudioText.Get("quests.category.combat");
				case "NARRATIVE": return StudioText.Get("quests.category.narrative");
				case "STORE": return StudioText.Get("quests.category.store");
				case "TREASURE": return StudioText.Get("quests.category.treasure");
				case "RECRUIT": return StudioText.Get("quests.category.recruit");
				default: return tag.ToLowerInvariant();
			}
		}

		/// <summary>A region in words (the game's: "the forest"; a mod's: its name).</summary>
		public static string Region(CatalogueQuest quest, ContentCatalogue catalogue)
		{
			if (quest.mod != null)
			{
				return StudioText.Get("quests.region.mod", ("mod", catalogue?.ModName(quest.mod) ?? quest.mod));
			}
			return RegionName(quest.region);
		}

		/// <summary>A region of the game's in words ("the forest"), the region itself for one the program doesn't know, or null.</summary>
		public static string RegionName(string region)
		{
			switch (region)
			{
				case null:
				case "": return null;
				case "tutorial": return StudioText.Get("quests.region.tutorial");
				case "forest": return StudioText.Get("quests.region.forest");
				case "mountain": return StudioText.Get("quests.region.mountain");
				case "wasteland": return StudioText.Get("quests.region.wasteland");
				case "silveroak": return StudioText.Get("quests.region.silveroak");
				case ContentCatalogue.GeneralRegion: return StudioText.Get("quests.region.general");
				default: return region;
			}
		}

		/// <summary>A quest's name: its first dialog's title, else its id.</summary>
		public static string Name(CatalogueQuest quest)
		{
			return quest == null ? "" : quest.title ?? quest.id;
		}

		/// <summary>A quest's detail line: its id, its flag, its difficulty, its terrains and its region (and that it plays on no node, or emerges on the road), joined.</summary>
		public static string Detail(CatalogueQuest quest, ContentCatalogue catalogue)
		{
			List<string> parts = new List<string>();
			if (quest.title != null)
			{
				parts.Add(quest.id);
			}
			if (quest.global)
			{
				parts.Add(StudioText.Get("quests.global"));
			}
			else
			{
				parts.Add(Flag(quest.kindFlag));
			}
			if (quest.tags.Contains("EMERGENT"))
			{
				parts.Add(StudioText.Get("quests.emergent"));
			}
			if (quest.difficulty != null)
			{
				parts.Add(Difficulty(quest.difficulty));
			}
			parts.AddRange(quest.terrains.Select(Terrain));
			string region = Region(quest, catalogue);
			if (region != null)
			{
				parts.Add(region);
			}
			return string.Join(StudioText.Get("quests.separator"), parts.Where(p => !string.IsNullOrEmpty(p)));
		}

		/// <summary>A quest named in an adventure (an id, or "Quest|LIMIT") in words: its name, with its extra limit said, or the id when the catalogue doesn't have it.</summary>
		public static string Named(string candidate, ContentCatalogue catalogue)
		{
			string[] parts = (candidate ?? "").Split('|');
			CatalogueQuest quest = catalogue?.Quest(parts[0].Trim());
			string name = quest == null ? parts[0].Trim() : Name(quest);
			return parts.Length > 1 ? StudioText.Get("adventure.quest_limited", ("quest", name), ("limit", string.Join(", ", parts.Skip(1).Select(p => p.Trim())))) : name;
		}

		/// <summary>A map's orientation in words: which way the party walks.</summary>
		public static string Orientation(string orientation)
		{
			switch (orientation)
			{
				case "Horizontal": return StudioText.Get("adventure.orientation.horizontal_words");
				case "Vertical": return StudioText.Get("adventure.orientation.vertical_words");
				default: return StudioText.Get("adventure.orientation.custom_words");
			}
		}

		/// <summary>The map generation's settings as one plain line: off, or its roads (each with how many nodes), what its rules draw (the kinds named by the game's token table) and how many refine rules follow.</summary>
		public static string MapGeneration(JSONNode generation)
		{
			if (CharacterJson.Missing(generation) || !generation.IsObject || !(AdventureDraft.Read(generation, "enabled")?.AsBool ?? false))
			{
				return StudioText.Get("adventure.generation.off");
			}
			List<string> roads = generation["roads"].Children.Select(r => StudioText.Plural("adventure.generation.road", r["nodes"].Count, ("road", r["roadId"].Value))).ToList();
			HashSet<string> tokens = new HashSet<string>(generation["rules"].Children.Concat(generation["refineRules"].Children).SelectMany(r => r["results"].Children).Where(r => (AdventureDraft.Read(r, "chance")?.AsInt ?? 0) > 0).Select(r => r["token"].Value), StringComparer.Ordinal);
			List<string> kinds = tokens.OrderBy(t => t, StringComparer.Ordinal).Select(Token).ToList();
			return StudioText.Get("adventure.generation.on", ("roads", roads.Count == 0 ? StudioText.Get("adventure.generation.no_roads") : string.Join(StudioText.Get("common.list_separator"), roads)), ("kinds", kinds.Count == 0 ? StudioText.Get("adventure.generation.no_kinds") : string.Join(StudioText.Get("common.list_separator"), kinds)), ("rules", generation["rules"].Count), ("refine", generation["refineRules"].Count));
		}

		/// <summary>A map generation token (C, N, S, SS, ST, SR) in words, by the category the game's assigner gives it, or the token itself.</summary>
		public static string Token(string token)
		{
			if (token != null && RoadQuestAssigner.typeMapping.TryGetValue(token, out string category))
			{
				return StudioText.Get("adventure.generation.token", ("token", token), ("kind", Category(category)));
			}
			return token == "S" ? StudioText.Get("adventure.generation.token_store") : token;
		}

		/// <summary>Why a seed's layout put its quest on a node, in words: forced, drawn from its group or one of its own quests (with the kind the map generation gave the node), the default and why none was left, not in the quest assigner, or put there another way.</summary>
		public static string Why(SeedLine line)
		{
			string kind = string.IsNullOrEmpty(line.Kind) ? null : Token(line.Kind);
			switch (line.Why)
			{
				case "forced": return StudioText.Get("adventure.preview.why_forced");
				case "group": return kind == null ? StudioText.Get("adventure.preview.why_group", ("group", line.Group ?? "")) : StudioText.Get("adventure.preview.why_group_kind", ("group", line.Group ?? ""), ("kind", kind));
				case "extra": return kind == null ? StudioText.Get("adventure.preview.why_extra") : StudioText.Get("adventure.preview.why_extra_kind", ("kind", kind));
				case "unlisted": return StudioText.Get("adventure.preview.why_unlisted");
				case "default":
					switch (line.Because)
					{
						case "empty": return StudioText.Get("adventure.preview.why_default_empty", ("group", line.Group ?? ""));
						case "used": return StudioText.Get("adventure.preview.why_default_used", ("group", line.Group ?? ""));
						case "limit": return StudioText.Get("adventure.preview.why_default_limit", ("group", line.Group ?? ""));
						case "kind": return StudioText.Get("adventure.preview.why_default_kind", ("group", line.Group ?? ""), ("kind", kind ?? ""));
						default: return StudioText.Get("adventure.preview.why_default");
					}
				default: return StudioText.Get("adventure.preview.why_other");
			}
		}

		/// <summary>How a headless run ended, in words.</summary>
		public static string Run(HeadlessRun run)
		{
			if (run.crash != null)
			{
				return StudioText.Get("adventure.play.crash", ("seed", run.seed), ("why", run.crash));
			}
			string node = run.lastNode ?? "?";
			switch (run.end)
			{
				case "Victory": return StudioText.Plural("adventure.play.won", run.fights, ("seed", run.seed));
				case "Defeat": return StudioText.Plural("adventure.play.lost", run.fights, ("seed", run.seed), ("node", node));
				case "Stall": return StudioText.Get("adventure.play.stall", ("seed", run.seed), ("node", node), ("why", run.stall ?? ""));
				case "FightLimit": return StudioText.Plural("adventure.play.limit", run.fights, ("seed", run.seed), ("node", node));
				case "NextAdventure": return StudioText.Plural("adventure.play.next", run.fights, ("seed", run.seed));
				default: return StudioText.Get("adventure.play.other", ("seed", run.seed), ("end", run.end ?? "?"));
			}
		}

		/// <summary>A number as a field shows it (no trailing zeros).</summary>
		public static string Number(double value)
		{
			return value.ToString("0.####", CultureInfo.InvariantCulture);
		}
	}
}
