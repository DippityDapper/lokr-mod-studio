using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Ironhide.AssetBundles;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Legends.View.Map;
using Ironhide.Localization;
using Lokr.Studio.Adventures;
using Lokr.Studio.Characters;
using Lokr.Studio.Maps;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio.Import
{
	/// <summary>The prototype Lab's adventure projects (the archived kit's importer, ported: LokrAdventureLab/&lt;id&gt;/ with adventure.json, both schema versions) as the game's own, in the files the adventure and map screens open: the adventure's entry and its quest assigner as the adventure screen makes a new one (AdventureDraft: unlocked after the tutorial; its quest groups, each node's group, extra quests and forced quest, its default quests, guild and inventory), on the Lab's game map or, for a map drawn in the Lab, a map of the mod's named after the adventure (assets/scenario/&lt;id&gt;Map/map.json as the map screen writes one: its nodes where the Lab put them, its roads away from the start through the Lab's points, its camera's box, its art at the size the Lab fitted it there); its combat quests (labQuests, each quests/&lt;id&gt;.json: its fight on a game battlefield, or on the battlefield a Lab encounter project beside it becomes (LabEncounters), started on arrival, the quest context the fight's spawns are gated on set first as the Lab did, by a hook of the mod's own C#, its rewards the two tiers the game's WolfRoad gives); its brief in the mod's text. A Lab quest of a game quest's id is left to the game's, as the Lab did; one fighting a Lab encounter project that isn't there or can't be taken, or no fight, is left out, with every group and node naming it.</summary>
	public static class LabAdventures
	{
		/// <summary>The name of the empty quest group the Lab used for a node with none.</summary>
		public const string EmptyGroup = "empty";

		/// <summary>The quest context keys the Lab's combat quests set on arrival (the difficulty band and a room variant), which battlefields' spawns are gated on.</summary>
		public static readonly string[] ContextKeys = { "diffVariant", "variant" };

		/// <summary>The class of a mod's hook setting them, after the mod's id in Pascal case.</summary>
		public const string HookClass = "LabQuests";

		/// <summary>The hook's method.</summary>
		public const string HookMethod = "SetContext";

		/// <summary>The id an adventure project's import gives its adventure (a Lab atlas's polaroid names it by its folder): its folder's id made a legal name (lab_ before one that doesn't start with a letter).</summary>
		public static string NameOf(string folderId)
		{
			string id = ImportScan.ModId(LabProjects.Ids(folderId)).Replace('-', '_').Replace('.', '_');
			return id.Length > 0 && char.IsLetter(id[0]) ? id : "lab_" + id;
		}

		/// <summary>The mod's C# file holding the hook, for a mod id.</summary>
		public static string ScriptFile(string modId)
		{
			return Ironhide.Legends.Model.Content.ModFolders.Scripts + "/" + Pascal(modId) + HookClass + ".cs";
		}

		/// <summary>The hook as a quest's cinematic names it, for a mod id.</summary>
		public static string Hook(string modId)
		{
			return Pascal(modId) + HookClass + "." + HookMethod;
		}

		/// <summary>A mod id in Pascal case (its words run together, each with a capital; Mod before one that doesn't start with a letter), as a C# class's name begins.</summary>
		public static string Pascal(string modId)
		{
			string joined = string.Concat((modId ?? "").Split(new[] { '-', '_', '.', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)));
			joined = new string(joined.Where(c => c < 128 && char.IsLetterOrDigit(c)).ToArray());
			return joined.Length > 0 && char.IsLetter(joined[0]) ? joined : "Mod" + joined;
		}

		/// <summary>One of the Lab's combat quests as the import takes it: its id, the Lab's settings, the battlefield it fights on and the quest context keys its spawns are gated on.</summary>
		private sealed class LabQuest
		{
			public string id;

			public JSONNode lab;

			public string encounter;

			public List<string> gated = new List<string>();

			public bool NeedsHook => gated.Any(ContextKeys.Contains);
		}

		/// <summary>What an adventure project becomes: the adventure's files (relative to the mod) with their text, its map's art, its quests, its texts and the notes said.</summary>
		private sealed class Conversion
		{
			public string id;

			public string map;

			public readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(StringComparer.Ordinal);

			public readonly List<LabQuest> quests = new List<LabQuest>();

			public readonly List<(string language, string key, string text)> texts = new List<(string, string, string)>();

			public readonly List<string> notes = new List<string>();
		}

		/// <summary>Adds an adventure project's piece to a pack: what it becomes, or why it can't be taken.</summary>
		internal static void Add(ImportPack pack, string folder)
		{
			string id = NameOf(Path.GetFileName(folder));
			ImportItem item = OldPacks.Add(pack, ImportKind.Adventure, id, folder, OldPacks.Files(folder, true).ToArray());
			item.Stem = id;
			string file = Path.Combine(folder, "adventure.json");
			if (!File.Exists(file))
			{
				Refuse(item, StudioText.Get("import.why.lab_no_adventure"));
				return;
			}
			JSONNode lab;
			try
			{
				lab = CharacterJson.Read(LabProjects.Expand(OldPacks.ReadText(file), LabProjects.Aliases(folder)));
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				lab = null;
			}
			if (CharacterJson.Missing(lab) || !lab.IsObject)
			{
				Refuse(item, StudioText.Get("import.why.lab_adventure_unreadable"));
				return;
			}
			Conversion made;
			try
			{
				made = Convert(lab, id, folder);
			}
			catch (FormatException exception)
			{
				Refuse(item, exception.Message);
				return;
			}
			item.Adventures.Add(id);
			item.Quests.AddRange(made.quests.Select(q => q.id));
			if (made.map != null)
			{
				item.Maps.Add(made.map);
			}
			item.Owns.Add(AdventureFiles.EntryFolder + "/" + id + ".json");
			item.Notes.AddRange(made.notes);
			List<string> words = made.files.Keys.Where(k => !k.EndsWith(".png", StringComparison.Ordinal)).Concat(made.quests.Select(q => QuestFile(q.id))).ToList();
			item.Say = (into, notes) =>
			{
				string modId = ModIdOf(into);
				List<string> all = words.ToList();
				if (made.quests.Any(q => q.NeedsHook))
				{
					all.Add(ScriptFile(modId));
					foreach (LabQuest quest in made.quests.Where(q => q.NeedsHook))
					{
						notes.Add(StudioText.Get("import.note.lab_quest_context", ("quest", quest.id), ("keys", StudioText.List(quest.gated.Where(ContextKeys.Contains))), ("hook", Hook(modId)), ("file", ScriptFile(modId))));
					}
				}
				return StudioText.Get("import.becomes.adventure", ("id", id), ("files", StudioText.List(all)));
			};
			item.Fill = output =>
			{
				string modId = ModIdOf(pack);
				foreach (KeyValuePair<string, byte[]> made1 in made.files)
				{
					output.Files[made1.Key] = (made1.Value, item);
				}
				bool hooked = made.quests.Any(q => q.NeedsHook);
				foreach (LabQuest quest in made.quests)
				{
					output.Files[QuestFile(quest.id)] = (Encoding.UTF8.GetBytes(CharacterJson.Write(Quest(quest, quest.NeedsHook ? Hook(modId) : null))), item);
				}
				if (hooked)
				{
					output.Files[ScriptFile(modId)] = (Encoding.UTF8.GetBytes(ContextScript(Pascal(modId))), item);
				}
				foreach ((string language, string key, string text) in made.texts)
				{
					output.AddText(language, key, text, item);
				}
			};
		}

		/// <summary>The file a quest goes in, relative to the mod.</summary>
		public static string QuestFile(string id)
		{
			return "quests/" + id + ".json";
		}

		/// <summary>The id of the mod a pack goes into (its folder's name), or the pack's own id before that is decided.</summary>
		private static string ModIdOf(ImportPack pack)
		{
			return string.IsNullOrEmpty(pack.Target) ? pack.ModId : Path.GetFileName(pack.Target.TrimEnd('/', '\\'));
		}

		private static void Refuse(ImportItem item, string why)
		{
			item.Problem = why;
			item.Ticked = false;
		}

		private static Conversion Convert(JSONNode lab, string id, string folder)
		{
			Conversion made = new Conversion { id = id };
			if (GameAdventures.Ids.Contains(id))
			{
				throw new FormatException(StudioText.Get("import.why.lab_adventure_game", ("id", id)));
			}
			Dictionary<string, JSONNode> nodes = new Dictionary<string, JSONNode>(StringComparer.Ordinal);
			List<string> order = new List<string>();
			foreach (JSONNode node in lab["nodes"].Children.Where(n => n.IsObject && !string.IsNullOrEmpty(n["nodeId"].Value)))
			{
				if (!nodes.ContainsKey(node["nodeId"].Value))
				{
					nodes[node["nodeId"].Value] = node;
					order.Add(node["nodeId"].Value);
				}
			}
			foreach (string end in new[] { AdventureDefinition.DefaultStartNode, AdventureDefinition.DefaultBossNode })
			{
				if (!nodes.ContainsKey(end))
				{
					throw new FormatException(StudioText.Get("import.why.lab_adventure_end", ("node", end)));
				}
			}
			string basePrefab = string.IsNullOrEmpty(lab["mapPrefab"].Value) ? ModMaps.DefaultBase : lab["mapPrefab"].Value;
			bool authored = lab["authoredMap"].AsBool;
			string mapName = basePrefab;
			string orientation = OrientationOf(basePrefab);
			if (authored)
			{
				mapName = id + "Map";
				made.map = mapName;
				orientation = AdventureDraft.Orientations[2];
				List<(string from, string to, JSONNode road)> roads = lab["roads"].Children.Where(r => r.IsObject && nodes.ContainsKey(r["from"].Value) && nodes.ContainsKey(r["to"].Value) && r["from"].Value != r["to"].Value).Select(r => (r["from"].Value, r["to"].Value, r)).ToList();
				Map(lab, basePrefab, nodes, order, roads, folder, mapName, made);
				made.notes.Add(StudioText.Get("import.note.lab_roads_one_way"));
			}
			HashSet<string> leftOut = new HashSet<string>(StringComparer.Ordinal);
			foreach (JSONNode quest in lab["labQuests"].Children.Where(q => q.IsObject && !string.IsNullOrEmpty(q["id"].Value)))
			{
				string questId = quest["id"].Value;
				if (made.quests.Any(q => q.id == questId))
				{
					continue;
				}
				if (ImportGame.Game.HasQuest(questId))
				{
					made.notes.Add(StudioText.Get("import.note.lab_game_quest", ("quest", questId)));
					continue;
				}
				string labEncounter = quest["labEncounterId"].Value;
				string project = null;
				if (!string.IsNullOrEmpty(labEncounter))
				{
					project = LabEncounters.ProjectOf(folder, labEncounter);
					string why = project == null ? StudioText.Get("import.note.lab_quest_encounter_missing") : LabEncounters.Why(project);
					if (why != null)
					{
						made.notes.Add(StudioText.Get("import.note.lab_quest_encounter", ("quest", questId), ("encounter", labEncounter), ("why", why)));
						leftOut.Add(questId);
						continue;
					}
				}
				string encounter = project != null ? LabEncounters.NameOf(Path.GetFileName(project)) : quest["encounter"].Value;
				if (string.IsNullOrEmpty(encounter))
				{
					made.notes.Add(StudioText.Get("import.note.lab_quest_no_fight", ("quest", questId)));
					leftOut.Add(questId);
					continue;
				}
				if (project != null)
				{
					made.notes.Add(StudioText.Get("import.note.lab_quest_lab_fight", ("quest", questId), ("encounter", labEncounter), ("name", encounter)));
				}
				LabQuest taken = new LabQuest { id = questId, lab = quest, encounter = encounter, gated = project != null ? LabEncounters.QuestContextKeys(project) : GatedOn(encounter) };
				foreach (string other in taken.gated.Where(k => !ContextKeys.Contains(k)))
				{
					made.notes.Add(StudioText.Get("import.note.lab_quest_context_never", ("quest", questId), ("key", other)));
				}
				made.quests.Add(taken);
			}
			AdventureDraft draft = Assigner(lab, id, mapName, orientation, nodes, order, leftOut);
			MapQuestAssignerCheck(draft);
			made.files[AdventureFiles.EntryFolder + "/" + id + ".json"] = Encoding.UTF8.GetBytes(draft.EntryText());
			made.files[AdventureFiles.AssignerFolder + "/" + AdventureRules.AssignerName(id) + ".json"] = Encoding.UTF8.GetBytes(draft.AssignerText());
			Brief(lab, id, folder, made);
			return made;
		}

		/// <summary>Throws FormatException with the game's reason when the game's reader can't read the adventure's two files.</summary>
		private static void MapQuestAssignerCheck(AdventureDraft draft)
		{
			if (draft.Definition(out string entryWhy) == null)
			{
				throw new FormatException(entryWhy);
			}
			if (draft.Settings(out string settingsWhy) == null)
			{
				throw new FormatException(settingsWhy);
			}
		}

		/// <summary>The direction the game's adventure on this map walks (its quest assigner's mapOrientation), Horizontal when none of the game's is on it.</summary>
		private static string OrientationOf(string map)
		{
			foreach (string adventure in GameAdventures.Ids)
			{
				JSONNode config = AdventureRules.AssignerEntry(GameAdventures.Assigner(adventure), adventure);
				if (config != null && config["mapPrefab"].Value == map && !string.IsNullOrEmpty(config["mapOrientation"].Value))
				{
					return config["mapOrientation"].Value;
				}
			}
			return AdventureDraft.Orientations[0];
		}

		/// <summary>A map drawn in the Lab as the mod's map.json, as the map screen writes one (MapSpec): its base, its art (the project's image as a PNG, at the pixels per unit the Lab drew it at, fitted whole inside its camera's box), its nodes where the Lab put them over its art, its roads from the node nearer the start to the farther (Custom orientation: roads one way) through the Lab's points, and its camera's box (the Lab's own when its file has none); with art, the whole moved as far as the game's builder draws the art from the box's middle (where the Lab drew it), so the nodes stand on the art where they stood in the Lab.</summary>
		private static void Map(JSONNode lab, string basePrefab, Dictionary<string, JSONNode> nodes, List<string> order, List<(string from, string to, JSONNode road)> roads, string folder, string mapName, Conversion made)
		{
			MapSpec map = new MapSpec { baseMap = basePrefab };
			JSONNode box = lab["bounds"];
			float minX = box["minX"].AsFloat, minY = box["minY"].AsFloat, maxX = box["maxX"].AsFloat, maxY = box["maxY"].AsFloat;
			if (minX == 0f && minY == 0f && maxX == 0f && maxY == 0f)
			{
				(minX, minY, maxX, maxY) = (-16f, -10f, 16f, 10f);
			}
			(minX, maxX) = (Math.Min(minX, maxX), Math.Max(minX, maxX));
			(minY, maxY) = (Math.Min(minY, maxY), Math.Max(minY, maxY));
			if (minX < maxX && minY < maxY)
			{
				map.bounds = Rect.MinMaxRect(minX, minY, maxX, maxY);
			}
			string folderPath = MapsFolder + "/" + mapName + "/";
			string background = lab["background"].Value;
			string image = Inside(folder, background);
			Vector2 shift = Vector2.zero;
			if (image != null && OldPacks.IsImage(image) && map.bounds.HasValue)
			{
				Vector2Int size = Size(image);
				if (size.x > 0 && size.y > 0)
				{
					string name = AtlasDraft.Safe(mapName + "_map");
					float width = Math.Min(map.bounds.Value.width, map.bounds.Value.height * size.x / size.y);
					map.background = name;
					map.pixelsPerUnit = width > 0f ? Rounded(size.x / width) : (float?)null;
					made.files[folderPath + name + ".png"] = OldPacks.Png(image);
					Rect? art = ArtBox(map, mapName, image);
					if (art.HasValue)
					{
						shift = new Vector2(Rounded(art.Value.center.x - map.bounds.Value.center.x), Rounded(art.Value.center.y - map.bounds.Value.center.y));
						map.bounds = Rect.MinMaxRect(map.bounds.Value.xMin + shift.x, map.bounds.Value.yMin + shift.y, map.bounds.Value.xMax + shift.x, map.bounds.Value.yMax + shift.y);
					}
				}
				else
				{
					made.notes.Add(StudioText.Get("import.note.lab_map_art_gone", ("file", background)));
				}
			}
			else if (!string.IsNullOrEmpty(background))
			{
				made.notes.Add(StudioText.Get("import.note.lab_map_art_gone", ("file", background)));
			}
			Vector2 At(JSONNode point) => Point(point) + shift;
			foreach (string id in order)
			{
				map.nodes.Add(new MapSpec.Node { id = id, position = At(nodes[id]) });
			}
			Dictionary<string, int> distance = new Dictionary<string, int>(StringComparer.Ordinal) { { AdventureDefinition.DefaultStartNode, 0 } };
			Queue<string> next = new Queue<string>(new[] { AdventureDefinition.DefaultStartNode });
			while (next.Count > 0)
			{
				string at = next.Dequeue();
				foreach (string other in roads.Where(r => r.from == at || r.to == at).Select(r => r.from == at ? r.to : r.from).Where(o => !distance.ContainsKey(o)))
				{
					distance[other] = distance[at] + 1;
					next.Enqueue(other);
				}
			}
			foreach ((string from, string to, JSONNode road) in roads)
			{
				int a = distance.TryGetValue(from, out int d1) ? d1 : int.MaxValue, b = distance.TryGetValue(to, out int d2) ? d2 : int.MaxValue;
				bool turned = b < a;
				string first = turned ? to : from, last = turned ? from : to;
				List<Vector2> bends = road["points"].Children.Where(p => p.IsObject).Select(At).ToList();
				if (turned)
				{
					bends.Reverse();
				}
				MapSpec.Road made1 = new MapSpec.Road { from = first, to = last };
				made1.points.Add(At(nodes[first]));
				made1.points.AddRange(bends);
				made1.points.Add(At(nodes[last]));
				map.connections.Add(made1);
			}
			made.files[folderPath + "map.json"] = Encoding.UTF8.GetBytes(map.Write());
		}

		/// <summary>Where the game's builder draws a map's own art (ModMaps.Build with no camera box of its own, which then fits the art: ModMaps.CameraArea), or null when it can't be built.</summary>
		private static Rect? ArtBox(MapSpec map, string mapName, string image)
		{
			MapSpec bare = map.Copy();
			bare.bounds = null;
			bare.nodes.Clear();
			bare.connections.Clear();
			bare.nodes.Add(new MapSpec.Node { id = AdventureDefinition.DefaultStartNode });
			Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
			GameObject built = null;
			try
			{
				if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(image)))
				{
					return null;
				}
				GameBundles.Ensure();
				built = ModMaps.Build(bare.Json(), mapName, _ => MapLooks.SpriteOf(texture));
				return ModMaps.CameraArea(built.GetComponent<MapContentData>());
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_IMPORT where the game draws " + image + " on " + map.Base + " isn't known: " + exception.Message);
				return null;
			}
			finally
			{
				if (built != null)
				{
					UnityEngine.Object.DestroyImmediate(built);
				}
				UnityEngine.Object.DestroyImmediate(texture);
			}
		}

		/// <summary>Where a mod's map folders go, relative to the mod (the map screen's: assets/scenario).</summary>
		public const string MapsFolder = Ironhide.Legends.Model.Content.ModFolders.Assets + "/" + MapDraft.Folder;

		/// <summary>The adventure's two files as the adventure screen makes a new adventure's (AdventureDraft.Empty), then the Lab's settings: its map and orientation, default quests, guild and inventory, its quest groups (an empty one for nodes and defaults naming none), and each node of the Lab's in its order with its group, extra quests and forced quest; the quests left out taken off its groups and nodes.</summary>
		private static AdventureDraft Assigner(JSONNode lab, string id, string map, string orientation, Dictionary<string, JSONNode> nodes, List<string> order, HashSet<string> leftOut)
		{
			AdventureDraft draft = AdventureDraft.Empty(null, id, map, null, null, null);
			string defaultGroup = string.IsNullOrEmpty(lab["defaultQuestGroup"].Value) ? EmptyGroup : lab["defaultQuestGroup"].Value;
			string emergentGroup = string.IsNullOrEmpty(lab["defaultEmergentQuestGroup"].Value) ? EmptyGroup : lab["defaultEmergentQuestGroup"].Value;
			List<string> groups = new List<string>();
			foreach (JSONNode group in lab["questGroups"].Children.Where(g => g.IsObject && !string.IsNullOrEmpty(g["name"].Value)))
			{
				string name = group["name"].Value;
				if (groups.Contains(name))
				{
					continue;
				}
				groups.Add(name);
				draft.AddGroup(name);
				draft.SetGroupQuests(name, Strings(group["quests"]).Where(q => !leftOut.Contains(q)));
			}
			foreach (string group in new[] { EmptyGroup, defaultGroup, emergentGroup }.Where(g => !groups.Contains(g)).Distinct())
			{
				groups.Add(group);
				draft.AddGroup(group);
			}
			foreach (string made in new[] { AdventureDraft.FirstGroup, AdventureDraft.EmergentGroupName }.Where(g => !groups.Contains(g)))
			{
				draft.RemoveGroup(made);
			}
			draft.SetDefaultGroup(defaultGroup);
			draft.SetEmergentGroup(emergentGroup);
			draft.SetDefaultQuest(string.IsNullOrEmpty(lab["defaultQuest"].Value) ? AdventureDraft.GameDefaultQuest : lab["defaultQuest"].Value);
			draft.SetOrientation(orientation);
			draft.SetFood(lab["guild"]["food"].AsInt);
			draft.SetGold(lab["guild"]["loot"].AsInt);
			draft.SetItems(Strings(lab["inventory"]));
			if (lab["emergentInterruptChance"].AsDouble > 0d)
			{
				draft.SetEmergentChance(lab["emergentInterruptChance"].AsDouble);
			}
			foreach (string made in draft.Nodes)
			{
				draft.RemoveNode(made);
			}
			foreach (string name in order)
			{
				JSONNode node = nodes[name];
				string group = node["questGroup"].Value;
				draft.AddNode(name, string.IsNullOrEmpty(group) ? null : group);
				draft.SetNodeQuests(name, Strings(node["quests"]).Where(q => !leftOut.Contains(q)));
				string forced = node["forcedQuest"].Value;
				if (!string.IsNullOrEmpty(forced) && !leftOut.Contains(forced))
				{
					draft.SetNodeForced(name, forced);
				}
			}
			return draft;
		}

		private static List<string> Strings(JSONNode list)
		{
			return list.Children.Select(v => v.Value).Where(v => !string.IsNullOrEmpty(v)).Distinct().ToList();
		}

		/// <summary>The quest context keys a game battlefield has spawns gated on ("variant-quest-context": EncounterSetup.DefaultQuestContext), none when it has no battlefield or the game's battlefields can't be read.</summary>
		private static List<string> GatedOn(string encounter)
		{
			try
			{
				GameBundles.Ensure();
				AssetBundleManager.LoadAssetBundle(FightLoadouts.TemplatesBundle);
				EncounterTemplate template = EncounterSession.Template(encounter);
				return template == null ? new List<string>() : EncounterSetup.DefaultQuestContext(template).Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_IMPORT the battlefield of " + encounter + " couldn't be read: " + exception.Message);
				return new List<string>();
			}
		}

		/// <summary>A Lab combat quest as the game's JSON quest (as the game's WolfRoad is): its fight started on arrival (after its hook setting the quest context, when given), its rewards the game's of its two tiers (loot and star XP, the complex ones for a party at the normal star limit, an item of its loot table by the item chance, injuries checked), left without rewards.</summary>
		private static JSONNode Quest(LabQuest labQuest, string hook)
		{
			JSONNode lab = labQuest.lab;
			JSONNode rewards = lab["rewards"];
			string Tier(string key, string fallback)
			{
				string tier = rewards[key].Value;
				return string.IsNullOrEmpty(tier) ? fallback : tier;
			}
			JSONNode Choose(JSONNode complex, JSONNode simple)
			{
				JSONObject when = new JSONObject();
				when["param"] = "complex";
				JSONObject branch = new JSONObject();
				branch["when"] = when;
				branch["then"] = complex;
				JSONArray choose = new JSONArray();
				choose.Add(branch);
				JSONObject value = new JSONObject();
				value["choose"] = choose;
				value["else"] = simple;
				return value;
			}
			JSONObject Config(string path)
			{
				JSONObject config = new JSONObject();
				config["config"] = path;
				return config;
			}
			JSONObject quest = new JSONObject();
			quest["id"] = labQuest.id;
			quest["visual"] = "Orc";
			quest["kindFlag"] = string.IsNullOrEmpty(lab["kind"].Value) ? "Combat" : lab["kind"].Value;
			JSONArray encounters = new JSONArray();
			encounters.Add(labQuest.encounter);
			quest["encounters"] = encounters;
			JSONArray tags = new JSONArray();
			foreach (string tag in lab["tags"].Count > 0 ? Strings(lab["tags"]) : new List<string> { "COMBAT" })
			{
				tags.Add(tag);
			}
			quest["tags"] = tags;
			quest["canAbandonCombat"] = false;
			JSONArray success = new JSONArray();
			JSONObject loot = new JSONObject();
			loot["type"] = "guild.attribute";
			loot["kind"] = "loot";
			loot["amount"] = Choose(Config("rewards.loot." + Tier("complexLootTier", "mid")), Config("rewards.loot." + Tier("simpleLootTier", "low")));
			success.Add(loot);
			JSONObject xp = new JSONObject();
			xp["type"] = "giveXP";
			xp["amount"] = Choose(Config("rewards.starXp." + Tier("complexXpTier", "mid")), Config("rewards.starXp." + Tier("simpleXpTier", "low")));
			success.Add(xp);
			JSONObject injuries = new JSONObject();
			injuries["type"] = "checkInjuries";
			success.Add(injuries);
			string simpleTable = rewards["simpleItemLootTableId"].Value, complexTable = rewards["complexItemLootTableId"].Value;
			if (!string.IsNullOrEmpty(simpleTable) || !string.IsNullOrEmpty(complexTable))
			{
				JSONObject table = new JSONObject();
				table["type"] = "itemList";
				table["id"] = Choose(string.IsNullOrEmpty(complexTable) ? simpleTable : complexTable, string.IsNullOrEmpty(simpleTable) ? complexTable : simpleTable);
				JSONObject when = new JSONObject();
				when["when"] = Config(string.IsNullOrEmpty(rewards["itemChanceKey"].Value) ? "rewards.itemChance.mid" : rewards["itemChanceKey"].Value);
				when["then"] = 1;
				JSONArray chance = new JSONArray();
				chance.Add(when);
				JSONObject quantity = new JSONObject();
				quantity["choose"] = chance;
				quantity["else"] = 0;
				JSONObject lazy = new JSONObject();
				lazy["lazy"] = quantity;
				table["quantity"] = lazy;
				table["slot"] = 1;
				JSONArray tables = new JSONArray();
				tables.Add(table);
				JSONObject from = new JSONObject();
				from["lootFromTable"] = tables;
				JSONObject item = new JSONObject();
				item["type"] = "item";
				item["loot"] = from;
				success.Add(item);
			}
			JSONArray leave = new JSONArray();
			JSONObject leaveInjuries = new JSONObject();
			leaveInjuries["type"] = "checkInjuries";
			leave.Add(leaveInjuries);
			JSONObject results = new JSONObject();
			results["success"] = success;
			results["leaveCombat"] = leave;
			quest["results"] = results;
			quest["revealDistance"] = lab.HasKey("revealDistance") ? lab["revealDistance"].AsInt : 1;
			quest["cinematics"] = CharacterJson.Read("{\n\t\"onReach\": [" + (hook != null ? "{ \"instant\": \"" + hook + "\" }, " : "") + "{ \"setEncounters\": \"quest\" }],\n\t\"onWinCombat\": [{ \"showRewards\": { \"title\": \"MAP_RESULT_TITLE_VICTORY\", \"results\": \"success\", \"params\": { \"complex\": { \"partyStarsAtLeast\": { \"config\": \"starLimit.normal\" } } } } }],\n\t\"onLeaveCombat\": [{ \"showRewards\": { \"title\": \"MAP_RESULT_TITLE_LEAVE\", \"results\": \"leaveCombat\" } }]\n}\n");
			return quest;
		}

		/// <summary>The C# of a mod's hook setting the quest context as the Lab did when the party reached one of its combat quests: diffVariant 1 for a party at the normal star limit, else 0, and variant one of 1 to 4 at random.</summary>
		private static string ContextScript(string pascal)
		{
			return "using System.Collections.Generic;\nusing Ironhide.Legends.Model.Content.Quests;\nusing Ironhide.Legends.Model.Metagame.Map.Quests;\nusing static Ironhide.Legends.Model.Content.Quests.ContentApi;\n\nnamespace Mods." + pascal + "\n{\n\t/// <summary>The quest context the prototype Lab's combat quests set when the party reaches them, which battlefields' spawns are gated on (imported by Mod Studio).</summary>\n\t[ContentHooks]\n\tpublic static class " + pascal + HookClass + "\n\t{\n\t\t/// <summary>Sets the current quest's diffVariant (1 for a party at the normal star limit, else 0) and variant (1 to 4, at random).</summary>\n\t\tpublic static void " + HookMethod + "(MapQuestDefinition definition)\n\t\t{\n\t\t\tMap.CurrentQuestStatus().context.SetObject(\"diffVariant\", Map.PartyStars() >= Config(\"starLimit.normal\") ? \"1\" : \"0\");\n\t\t\tMap.CurrentQuestStatus().context.SetObject(\"variant\", Map.RandomItem(new List<string> { \"1\", \"2\", \"3\", \"4\" }));\n\t\t}\n\t}\n}\n";
		}

		/// <summary>The adventure's brief (the atlas shows it): its English title and description in the mod's English text, and the Lab's translations of them (its keys named after the project's folder) under the adventure's keys.</summary>
		private static void Brief(JSONNode lab, string id, string folder, Conversion made)
		{
			string folderId = Path.GetFileName(folder);
			Dictionary<string, Dictionary<string, string>> tables = Tables(folder);
			foreach ((string part, string field, string key) in new[] { ("TITLE", "briefTitle", AtlasDraft.BriefTitleKey(id)), ("DESCRIPTION", "briefDescription", AtlasDraft.BriefTextKey(id)) })
			{
				string english = lab[field].Value;
				if (!string.IsNullOrEmpty(english))
				{
					made.texts.Add((TextLanguages.English, key, english));
				}
				foreach (KeyValuePair<string, Dictionary<string, string>> table in tables)
				{
					if (table.Value.TryGetValue("ADVENTURE_BRIEF_" + folderId + "_" + part, out string text) && text.Length > 0 && !(table.Key == TextLanguages.English && !string.IsNullOrEmpty(english)))
					{
						made.texts.Add((table.Key, key, text));
					}
				}
			}
		}

		/// <summary>A Lab project's text tables (localizations/&lt;language&gt;.txt) by the language code a mod's strings file has, in its files' order.</summary>
		internal static Dictionary<string, Dictionary<string, string>> Tables(string folder)
		{
			Dictionary<string, Dictionary<string, string>> tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
			string texts = Path.Combine(folder, "localizations");
			foreach (string file in Directory.Exists(texts) ? OldPacks.Files(texts).Where(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) : Enumerable.Empty<string>())
			{
				string language = OldPacks.GameLanguage(Path.GetFileNameWithoutExtension(file));
				if (language == null || tables.ContainsKey(language))
				{
					continue;
				}
				try
				{
					tables[language] = LocalizationManager.ParseLineTable(OldPacks.ReadText(file));
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_IMPORT " + file + " isn't a text table: " + exception.Message);
				}
			}
			return tables;
		}

		/// <summary>A file of the project by its relative path, or null when it isn't there or lies outside the project.</summary>
		internal static string Inside(string folder, string relative)
		{
			if (string.IsNullOrEmpty(relative) || relative.IndexOf(':') >= 0)
			{
				return null;
			}
			try
			{
				string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
				string full = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar)));
				return full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) && File.Exists(full) ? full : null;
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException)
			{
				return null;
			}
		}

		/// <summary>An image file's size in pixels (0 by 0 when it can't be read).</summary>
		internal static Vector2Int Size(string file)
		{
			Texture2D image = new Texture2D(2, 2);
			try
			{
				return ImageConversion.LoadImage(image, File.ReadAllBytes(file)) ? new Vector2Int(image.width, image.height) : Vector2Int.zero;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return Vector2Int.zero;
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(image);
			}
		}

		/// <summary>A number of the map's or atlas's units to a ten-thousandth, as Mod Studio writes them.</summary>
		internal static float Rounded(float value)
		{
			return (float)Math.Round(value, 4);
		}

		private static Vector2 Point(JSONNode point)
		{
			return new Vector2(Rounded(point["x"].AsFloat), Rounded(point["y"].AsFloat));
		}
	}
}
