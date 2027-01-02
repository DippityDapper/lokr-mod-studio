using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Legends.Model.Metagame.Map.Assigners;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio.Adventures
{
	/// <summary>One of an adventure's own pictures: its brief's (Asst_MapPreview_&lt;id&gt;, atop the window that starts it) and its save slot's, also its unlock card's (Asst_SlotAdventure_&lt;id&gt;).</summary>
	public enum AdventurePicture
	{
		Brief,
		Slot
	}

	/// <summary>A map node's or stop's settings in an adventure's quest assigner, as read from it: the quest group it draws from (null: the adventure's default group), its emergent group, its own extra quests, its forced quest and its tags.</summary>
	public sealed class AdventureNode
	{
		public string Name;

		public string Group;

		public string EmergentGroup;

		public List<string> Quests = new List<string>();

		public string Forced;

		public List<string> Tags = new List<string>();
	}

	/// <summary>An adventure of a mod being changed on the adventure screen, held as the game's own two files (the entry, adventures/&lt;id&gt;.json, read as AdventureDefinition; the quest assigner, assigners/questAssigner-&lt;id&gt;.json, its adventure's entry read as MapQuestAssignerPerNodeList.AdventureConfig), both by JsonUtility, so it writes exactly the shapes the game reads and keeps every setting it doesn't show: an adventure of the mod's own, or one of the game's changed by the mod (saved as patches holding only what differs, values only added to a list said under $append, GamePatch); with its brief's title and description in each language (the mod's strings) and its brief and save-slot pictures (PNGs in the mod's assets/images/); every change one step of Undo, and whether it differs from what was last saved.</summary>
	public sealed class AdventureDraft
	{
		/// <summary>The most changes Undo goes back.</summary>
		public const int MostUndo = 100;

		/// <summary>The orientations a run's map can have: the party walks toward larger x, toward larger y, or roads lead from their from node to their to node (any other word, as the game's own Custom).</summary>
		public static readonly string[] Orientations = { "Horizontal", "Vertical", "Custom" };

		/// <summary>The quest a node gets when its group has none left, as the game's adventures have it.</summary>
		public const string GameDefaultQuest = "rlDefault";

		/// <summary>The quest group a new adventure's nodes draw from.</summary>
		public const string FirstGroup = "main";

		/// <summary>The emergent events' group a new adventure has.</summary>
		public const string EmergentGroupName = "emergents";

		private sealed class Kept
		{
			public string entry;

			public string assigner;

			public Dictionary<string, string> texts;

			public Dictionary<string, ArtImage> pictures;

			public HashSet<string> picturesGone;
		}

		private readonly ModTexts modTexts;

		private Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.Ordinal);

		private Dictionary<string, ArtImage> pictures = new Dictionary<string, ArtImage>(StringComparer.Ordinal);

		private HashSet<string> picturesGone = new HashSet<string>(StringComparer.Ordinal);

		private readonly List<Kept> undo = new List<Kept>();

		private readonly List<Kept> redo = new List<Kept>();

		private string typing;

		private string saved;

		private AdventureDraft(string modRoot, string id, JSONObject entry, JSONObject assigner, bool changesGame, bool isNew)
		{
			ModRoot = modRoot;
			Id = id;
			Entry = entry;
			AssignerFile = assigner;
			ChangesGame = changesGame;
			IsNew = isNew;
			if (changesGame)
			{
				GameEntry = GameAdventures.Entry(id) ?? new JSONObject();
				GameAssigner = GameAdventures.Assigner(id) ?? new JSONObject();
			}
			modTexts = ModTexts.Read(modRoot);
			saved = isNew ? null : State();
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>The adventure's id.</summary>
		public string Id { get; }

		/// <summary>Whether it is one of the game's adventures changed by the mod (saved as patches of the game's files).</summary>
		public bool ChangesGame { get; }

		/// <summary>Whether it was made here and never saved.</summary>
		public bool IsNew { get; private set; }

		/// <summary>The entry as the game would read it (the game's with the mod's patch merged in, for the game's), changed in place.</summary>
		public JSONObject Entry { get; private set; }

		/// <summary>The quest assigner's file as the game would read it, changed in place.</summary>
		public JSONObject AssignerFile { get; private set; }

		/// <summary>The game's own entry (for the game's adventure changed; else null).</summary>
		public JSONNode GameEntry { get; }

		/// <summary>The game's own quest assigner file (for the game's adventure changed; else null).</summary>
		public JSONNode GameAssigner { get; }

		/// <summary>The adventure's own entry in its quest assigner's file (its "adventures" entry of its id; made when missing).</summary>
		public JSONNode Config
		{
			get
			{
				JSONNode found = AdventureRules.AssignerEntry(AssignerFile, Id);
				if (found != null)
				{
					return found;
				}
				if (!AssignerFile["adventures"].IsArray)
				{
					AssignerFile["adventures"] = new JSONArray();
				}
				JSONObject made = new JSONObject();
				made["id"] = Id;
				AssignerFile["adventures"].Add(made);
				return made;
			}
		}

		/// <summary>Called after every change, Undo and Redo.</summary>
		public event Action Changed;

		/// <summary>Whether Undo has a change to go back.</summary>
		public bool CanUndo => undo.Count > 0;

		/// <summary>Whether Redo has a change undone to do again.</summary>
		public bool CanRedo => redo.Count > 0;

		/// <summary>Whether it differs from what was last saved (one never saved always does).</summary>
		public bool Unsaved => saved == null || saved != State();

		/// <summary>The entry's file (the one the mod has, else at its root).</summary>
		public string EntryPath => AdventureFiles.EntryPath(ModRoot, Id, ChangesGame);

		/// <summary>The quest assigner's file (the one the mod has, else at its root).</summary>
		public string AssignerPath => AdventureFiles.AssignerPath(ModRoot, Id, ChangesGame);

		/// <summary>The text key of its brief's title (its name on the atlas).</summary>
		public string NameKey => AtlasDraft.BriefTitleKey(Id);

		/// <summary>The text key of its brief's description.</summary>
		public string DescriptionKey => AtlasDraft.BriefTextKey(Id);

		/// <summary>Whether the game reads it as its tutorial (isTutorial).</summary>
		public bool IsTutorial => Read(Entry, "isTutorial")?.AsBool ?? false;

		/// <summary>A new adventure of the mod's own (not written until saved) on a map: its start and boss nodes named (null: the game's start and boss), the start and the boss in its quest assigner, the boss's forced quest (null: none yet), one quest group the nodes draw from, an empty group of emergent events, nothing generated, no global quests; unlocked after the tutorial.</summary>
		public static AdventureDraft Empty(string modRoot, string id, string map, string start, string boss, string bossQuest, string name = null)
		{
			JSONObject entry = new JSONObject();
			entry["id"] = id;
			entry["unlockAchievement"] = "after_tutorial";
			entry["victoryAchievements"] = new JSONArray();
			if (!string.IsNullOrEmpty(start) && start != AdventureDefinition.DefaultStartNode)
			{
				entry["startNode"] = start;
			}
			if (!string.IsNullOrEmpty(boss) && boss != AdventureDefinition.DefaultBossNode)
			{
				entry["bossNode"] = boss;
			}
			JSONObject config = new JSONObject();
			config["id"] = id;
			config["level"] = 1;
			config["mapPrefab"] = map ?? "";
			config["defaultQuest"] = GameDefaultQuest;
			config["defaultQuestGroup"] = FirstGroup;
			config["defaultEmergentQuestGroup"] = EmergentGroupName;
			config["globalQuests"] = new JSONArray();
			config["emergentInterruptChance"] = 0;
			config["mapOrientation"] = Orientations[0];
			JSONObject guild = new JSONObject();
			guild["food"] = 9;
			guild["loot"] = 0;
			config["guild"] = guild;
			config["inventory"] = new JSONArray();
			JSONObject generation = new JSONObject();
			generation["enabled"] = false;
			generation["roads"] = new JSONArray();
			generation["rules"] = new JSONArray();
			config["newMapGenerationConfig"] = generation;
			config["limits"] = new JSONArray();
			JSONArray nodes = new JSONArray();
			nodes.Add(NodeObject(string.IsNullOrEmpty(start) ? AdventureDefinition.DefaultStartNode : start, null));
			JSONObject bossNode = NodeObject(string.IsNullOrEmpty(boss) ? AdventureDefinition.DefaultBossNode : boss, null);
			if (!string.IsNullOrEmpty(bossQuest))
			{
				bossNode["forcedQuest"] = bossQuest;
			}
			nodes.Add(bossNode);
			config["nodes"] = nodes;
			JSONArray groups = new JSONArray();
			groups.Add(GroupObject(FirstGroup));
			groups.Add(GroupObject(EmergentGroupName));
			config["questGroups"] = groups;
			JSONObject file = new JSONObject();
			JSONArray adventures = new JSONArray();
			adventures.Add(config);
			file["adventures"] = adventures;
			AdventureDraft draft = new AdventureDraft(modRoot, id, entry, file, false, true);
			draft.Named(name);
			return draft;
		}

		/// <summary>A new adventure of the mod's own made from one of the game's (its entry and its quest assigner copied whole: its groups, nodes and settings; but its victory achievements, so winning the copy doesn't count as winning the game's and unlock what follows it), under an id of its own (not written until saved); throws FormatException when the game has no such adventure with a quest assigner.</summary>
		public static AdventureDraft FromGame(string modRoot, string id, string gameId, string name = null)
		{
			JSONNode entry = GameAdventures.Entry(gameId) ?? throw new FormatException("the game has no adventure " + gameId);
			JSONNode file = GameAdventures.Assigner(gameId) ?? throw new FormatException("the game's adventure " + gameId + " has no quest assigner");
			JSONNode config = AdventureRules.AssignerEntry(file, gameId) ?? throw new FormatException("the game's quest assigner of " + gameId + " has no entry for it");
			JSONObject ownEntry = (JSONObject)entry.Clone();
			ownEntry["id"] = id;
			ownEntry.Remove("isTutorial");
			ownEntry.Remove("tutorialParty");
			ownEntry["victoryAchievements"] = new JSONArray();
			JSONObject ownConfig = (JSONObject)config.Clone();
			ownConfig["id"] = id;
			JSONObject ownFile = new JSONObject();
			foreach (KeyValuePair<string, JSONNode> pair in file.Linq)
			{
				if (pair.Key != "adventures")
				{
					ownFile[pair.Key] = pair.Value.Clone();
				}
			}
			JSONArray adventures = new JSONArray();
			adventures.Add(ownConfig);
			ownFile["adventures"] = adventures;
			AdventureDraft draft = new AdventureDraft(modRoot, id, ownEntry, ownFile, false, true);
			draft.Named(name);
			return draft;
		}

		/// <summary>A copy of one of the game's adventures that takes its place: the whole entry and quest assigner under the game's own id (adventures/&lt;id&gt;.json and assigners/questAssigner-&lt;id&gt;.json replace the game's files), its victory achievements and tutorial settings kept, so players' progress carries on (not written until saved); throws FormatException when the game has no such adventure with a quest assigner.</summary>
		public static AdventureDraft Replacing(string modRoot, string gameId)
		{
			JSONNode entry = GameAdventures.Entry(gameId) ?? throw new FormatException("the game has no adventure " + gameId);
			JSONNode file = GameAdventures.Assigner(gameId) ?? throw new FormatException("the game's adventure " + gameId + " has no quest assigner");
			return new AdventureDraft(modRoot, gameId, (JSONObject)entry.Clone(), (JSONObject)file.Clone(), false, true);
		}

		/// <summary>One of the game's adventures as the mod changes it (its patches merged in when it has them; nothing written until saved); throws FormatException when the game has no such adventure or a patch can't be read.</summary>
		public static AdventureDraft ChangeGame(string modRoot, string gameId)
		{
			JSONNode entry = GameAdventures.Entry(gameId) ?? throw new FormatException("the game has no adventure " + gameId);
			JSONNode file = GameAdventures.Assigner(gameId) ?? new JSONObject();
			string entryPatch = AdventureFiles.EntryPath(modRoot, gameId, true);
			string assignerPatch = AdventureFiles.AssignerPath(modRoot, gameId, true);
			JSONNode readEntry = File.Exists(entryPatch) ? Merged(entry, File.ReadAllText(entryPatch), entryPatch) : entry;
			JSONNode readFile = File.Exists(assignerPatch) ? Merged(file, File.ReadAllText(assignerPatch), assignerPatch) : file;
			return new AdventureDraft(modRoot, gameId, (JSONObject)readEntry, (JSONObject)readFile, true, false);
		}

		/// <summary>One of the mod's adventures read from its files (its changes to a game adventure when it has only patches of one); throws FormatException when a file isn't the game's JSON.</summary>
		public static AdventureDraft Open(string modRoot, string id)
		{
			ModAdventureFiles files = AdventureFiles.Of(modRoot).Where(a => a.Id == id).OrderBy(a => a.ChangesGame ? 1 : 0).FirstOrDefault();
			if (files == null || files.ChangesGame || files.EntryPath == null && files.AssignerPath == null)
			{
				return ChangeGame(modRoot, id);
			}
			JSONNode entry = files.EntryPath == null ? Fresh(id) : ReadFile(files.EntryPath);
			JSONNode file = files.AssignerPath == null ? new JSONObject() : ReadFile(files.AssignerPath);
			if (!entry.IsObject || !file.IsObject)
			{
				throw new FormatException("an adventure's entry and its quest assigner are JSON objects");
			}
			return new AdventureDraft(modRoot, id, (JSONObject)entry, (JSONObject)file, false, false);
		}

		/// <summary>What the entry's file would hold now: the whole entry, or the patch of the game's holding only what differs (null when nothing does).</summary>
		public string EntryText()
		{
			if (!ChangesGame)
			{
				return CharacterJson.Write(Entry);
			}
			JSONObject patch = GamePatch.DiffAppending(GameEntry, Entry);
			return GamePatch.Empty(patch) ? null : CharacterJson.Write(patch);
		}

		/// <summary>What the quest assigner's file would hold now: the whole file, or the patch of the game's holding only what differs (null when nothing does).</summary>
		public string AssignerText()
		{
			if (!ChangesGame)
			{
				return CharacterJson.Write(AssignerFile);
			}
			JSONObject patch = GamePatch.DiffAppending(GameAssigner, AssignerFile);
			return GamePatch.Empty(patch) ? null : CharacterJson.Write(patch);
		}

		/// <summary>The two files as the program's content reads them while unsaved (full path to text; a patch that holds nothing as an empty one, so it changes nothing), for checks, the seed preview and the headless runs.</summary>
		public Dictionary<string, string> Edits()
		{
			Dictionary<string, string> edits = new Dictionary<string, string>(StringComparer.Ordinal);
			edits[EntryPath] = EntryText() ?? "{}\n";
			edits[AssignerPath] = AssignerText() ?? "{}\n";
			return edits;
		}

		/// <summary>The adventure's entry as the game reads it (AdventureDefinition by JsonUtility), or null with why.</summary>
		public AdventureDefinition Definition(out string why)
		{
			why = null;
			try
			{
				return JsonUtility.FromJson<AdventureDefinition>(Entry.ToString());
			}
			catch (Exception exception)
			{
				why = exception.Message;
				return null;
			}
		}

		/// <summary>The adventure's settings as the game reads them (MapQuestAssignerPerNodeList.AdventureConfig by JsonUtility), or null with why.</summary>
		public MapQuestAssignerPerNodeList.AdventureConfig Settings(out string why)
		{
			why = null;
			try
			{
				return JsonUtility.FromJson<MapQuestAssignerPerNodeList.AdventureConfig>(Config.ToString());
			}
			catch (Exception exception)
			{
				why = exception.Message;
				return null;
			}
		}

		/// <summary>The achievement that unlocks it (null: none, open from the start).</summary>
		public string UnlockAchievement => GameState.Text(Entry["unlockAchievement"]);

		/// <summary>The achievements winning it completes.</summary>
		public List<string> VictoryAchievements => Strings(Entry["victoryAchievements"]);

		/// <summary>Whether winning it rolls the credits.</summary>
		public bool CreditsOnWin => Read(Entry, "showCreditsOnWin")?.AsBool ?? false;

		/// <summary>How much farther out the map camera starts (0: as usual).</summary>
		public double MapZoom => Read(Entry, "mapZoom")?.AsDouble ?? 0d;

		/// <summary>The node runs start on (the game's default when it names none).</summary>
		public string StartNode => GameState.Text(Entry["startNode"]) ?? AdventureDefinition.DefaultStartNode;

		/// <summary>The boss's node (the game's default when it names none).</summary>
		public string BossNode => GameState.Text(Entry["bossNode"]) ?? AdventureDefinition.DefaultBossNode;

		/// <summary>The map its runs are on.</summary>
		public string Map => GameState.Text(Config["mapPrefab"]);

		/// <summary>Its map's orientation as its file says it (null: none).</summary>
		public string Orientation => GameState.Text(Config["mapOrientation"]);

		/// <summary>The food a run starts with.</summary>
		public int Food => Read(Read(Config, "guild"), "food")?.AsInt ?? 0;

		/// <summary>The gold a run starts with (the guild's loot).</summary>
		public int Gold => Read(Read(Config, "guild"), "loot")?.AsInt ?? 0;

		/// <summary>The items a run starts with.</summary>
		public List<string> Items => Strings(Config["inventory"]);

		/// <summary>The quest a node gets when its group has none left.</summary>
		public string DefaultQuest => GameState.Text(Config["defaultQuest"]);

		/// <summary>The quest group nodes naming none draw from.</summary>
		public string DefaultGroup => GameState.Text(Config["defaultQuestGroup"]);

		/// <summary>The group emergent events are drawn from where a node names none.</summary>
		public string EmergentGroup => GameState.Text(Config["defaultEmergentQuestGroup"]);

		/// <summary>The chance a stop interrupts the walk with an emergent event (0 to 1).</summary>
		public double EmergentChance => Read(Config, "emergentInterruptChance")?.AsDouble ?? 0d;

		/// <summary>The quests on no node, listening to the map's events.</summary>
		public List<string> GlobalQuests => Strings(Config["globalQuests"]);

		/// <summary>The limits: at most so many quests with a tag on one map.</summary>
		public List<(string tag, int max)> Limits => Config["limits"].Children.Where(l => l.IsObject).Select(l => (l["limitId"].Value, Read(l, "max")?.AsInt ?? 0)).ToList();

		/// <summary>The quest groups' names, in their order.</summary>
		public List<string> Groups => Config["questGroups"].Children.Where(g => g.IsObject).Select(g => g["name"].Value).ToList();

		/// <summary>A quest group's quests (each "Quest" or "Quest|LIMIT"), or none.</summary>
		public List<string> GroupQuests(string group)
		{
			return Strings(GroupNode(group)?["quests"]);
		}

		/// <summary>The nodes and stops its quest assigner names, in its order.</summary>
		public List<string> Nodes => Config["nodes"].Children.Where(n => n.IsObject).Select(n => n["name"].Value).ToList();

		/// <summary>A node's settings as its quest assigner has them, or null when it names none of that name.</summary>
		public AdventureNode Node(string name)
		{
			JSONNode node = NodeNode(name);
			if (node == null)
			{
				return null;
			}
			return new AdventureNode
			{
				Name = name,
				Group = GameState.Text(node["questGroup"]),
				EmergentGroup = GameState.Text(node["emergentQuestGroup"]),
				Quests = node["quests"].Children.Where(q => q.IsObject).Select(q => q["name"].Value).Where(q => !string.IsNullOrEmpty(q)).ToList(),
				Forced = GameState.Text(node["forcedQuest"]),
				Tags = Strings(node["tags"])
			};
		}

		/// <summary>Its map generation's settings (newMapGenerationConfig), or a missing node.</summary>
		public JSONNode MapGeneration => Config["newMapGenerationConfig"];

		/// <summary>Sets the achievement that unlocks it (null: none).</summary>
		public void SetUnlock(string achievement)
		{
			Change(() => Put(Entry, "unlockAchievement", achievement), GameState.Text(Entry["unlockAchievement"]) != achievement);
		}

		/// <summary>Sets the achievements winning it completes.</summary>
		public void SetVictoryAchievements(IEnumerable<string> achievements)
		{
			List<string> now = (achievements ?? Enumerable.Empty<string>()).Where(a => !string.IsNullOrEmpty(a)).ToList();
			Change(() => Entry["victoryAchievements"] = Array(now), !now.SequenceEqual(VictoryAchievements) || !Entry.HasKey("victoryAchievements"));
		}

		/// <summary>Sets whether winning it rolls the credits.</summary>
		public void SetCreditsOnWin(bool on)
		{
			Change(() =>
			{
				if (on)
				{
					Entry["showCreditsOnWin"] = true;
				}
				else if (Entry.HasKey("showCreditsOnWin"))
				{
					Entry["showCreditsOnWin"] = false;
				}
			}, on != CreditsOnWin);
		}

		/// <summary>Sets how much farther out the map camera starts (0 or less: as usual, the setting taken out).</summary>
		public void SetMapZoom(double zoom)
		{
			double value = Math.Round(zoom, 4);
			Change(() =>
			{
				if (value > 0d)
				{
					Entry["mapZoom"] = new JSONNumber(value);
				}
				else
				{
					Entry.Remove("mapZoom");
				}
			}, Math.Abs(value - MapZoom) > 1e-9 || value <= 0d && Entry.HasKey("mapZoom"));
		}

		/// <summary>Sets the node runs start on (the game's default start written as no setting when the entry names none).</summary>
		public void SetStartNode(string node)
		{
			Change(() => SetNodeName(Entry, "startNode", node, AdventureDefinition.DefaultStartNode), node != StartNode);
		}

		/// <summary>Sets the boss's node (the game's default boss written as no setting when the entry names none).</summary>
		public void SetBossNode(string node)
		{
			Change(() => SetNodeName(Entry, "bossNode", node, AdventureDefinition.DefaultBossNode), node != BossNode);
		}

		/// <summary>Sets the map its runs are on.</summary>
		public void SetMap(string map)
		{
			Change(() => Config["mapPrefab"] = map ?? "", map != Map);
		}

		/// <summary>Sets its map's orientation (one of Orientations; null: none said).</summary>
		public void SetOrientation(string orientation)
		{
			Change(() => Put(Config, "mapOrientation", orientation), orientation != Orientation);
		}

		/// <summary>Sets the food a run starts with (at least 0).</summary>
		public void SetFood(int food)
		{
			int value = Math.Max(0, food);
			Change(() => Guild()["food"] = value, value != Food || !Config["guild"].HasKey("food"));
		}

		/// <summary>Sets the gold a run starts with (at least 0).</summary>
		public void SetGold(int gold)
		{
			int value = Math.Max(0, gold);
			Change(() => Guild()["loot"] = value, value != Gold || !Config["guild"].HasKey("loot"));
		}

		/// <summary>Sets the items a run starts with.</summary>
		public void SetItems(IEnumerable<string> items)
		{
			List<string> now = (items ?? Enumerable.Empty<string>()).Where(i => !string.IsNullOrEmpty(i)).ToList();
			Change(() => Config["inventory"] = Array(now), !now.SequenceEqual(Items) || !Config.HasKey("inventory"));
		}

		/// <summary>Sets the quest a node gets when its group has none left.</summary>
		public void SetDefaultQuest(string quest)
		{
			Change(() => Put(Config, "defaultQuest", quest), quest != DefaultQuest);
		}

		/// <summary>Sets the quest group nodes naming none draw from.</summary>
		public void SetDefaultGroup(string group)
		{
			Change(() => Put(Config, "defaultQuestGroup", group), group != DefaultGroup);
		}

		/// <summary>Sets the group emergent events are drawn from where a node names none.</summary>
		public void SetEmergentGroup(string group)
		{
			Change(() => Put(Config, "defaultEmergentQuestGroup", group), group != EmergentGroup);
		}

		/// <summary>Sets the chance a stop interrupts the walk with an emergent event (0 to 1).</summary>
		public void SetEmergentChance(double chance)
		{
			double value = Math.Round(Math.Max(0d, Math.Min(1d, chance)), 4);
			Change(() => Config["emergentInterruptChance"] = new JSONNumber(value), Math.Abs(value - EmergentChance) > 1e-9 || !Config.HasKey("emergentInterruptChance"));
		}

		/// <summary>Sets the quests on no node.</summary>
		public void SetGlobalQuests(IEnumerable<string> quests)
		{
			List<string> now = (quests ?? Enumerable.Empty<string>()).Where(q => !string.IsNullOrEmpty(q)).ToList();
			Change(() => Config["globalQuests"] = Array(now), !now.SequenceEqual(GlobalQuests) || !Config.HasKey("globalQuests"));
		}

		/// <summary>Sets the limits (each a tag and the most quests with it on one map; blank tags left out).</summary>
		public void SetLimits(IEnumerable<(string tag, int max)> limits)
		{
			List<(string tag, int max)> now = (limits ?? Enumerable.Empty<(string, int)>()).Where(l => !string.IsNullOrWhiteSpace(l.tag)).Select(l => (l.tag.Trim(), Math.Max(0, l.max))).ToList();
			Change(() =>
			{
				JSONArray list = new JSONArray();
				foreach ((string tag, int max) in now)
				{
					JSONObject limit = new JSONObject();
					limit["limitId"] = tag;
					limit["max"] = max;
					list.Add(limit);
				}
				Config["limits"] = list;
			}, !now.SequenceEqual(Limits) || !Config.HasKey("limits"));
		}

		/// <summary>Adds a quest group of a name (empty) at the end; false when it has one of that name or the name is blank.</summary>
		public bool AddGroup(string name)
		{
			string group = (name ?? "").Trim();
			if (group.Length == 0 || Groups.Contains(group))
			{
				return false;
			}
			Change(() =>
			{
				if (!Config["questGroups"].IsArray)
				{
					Config["questGroups"] = new JSONArray();
				}
				Config["questGroups"].Add(GroupObject(group));
			});
			return true;
		}

		/// <summary>Takes a quest group out (the nodes and defaults naming it name none then); false when it has none of that name.</summary>
		public bool RemoveGroup(string name)
		{
			JSONNode group = GroupNode(name);
			if (group == null)
			{
				return false;
			}
			Change(() =>
			{
				Config["questGroups"].Remove(group);
				Renamed(name, null);
			});
			return true;
		}

		/// <summary>Renames a quest group, and every node and default naming it; false when it has none of that name, or the new name is blank or taken.</summary>
		public bool RenameGroup(string name, string newName)
		{
			string renamed = (newName ?? "").Trim();
			JSONNode group = GroupNode(name);
			if (group == null || renamed.Length == 0 || renamed == name || Groups.Contains(renamed))
			{
				return false;
			}
			Change(() =>
			{
				group["name"] = renamed;
				Renamed(name, renamed);
			});
			return true;
		}

		/// <summary>Sets a quest group's quests (each "Quest" or "Quest|LIMIT", blanks left out, kept in their order as given); false when it has none of that name.</summary>
		public bool SetGroupQuests(string name, IEnumerable<string> quests)
		{
			JSONNode group = GroupNode(name);
			if (group == null)
			{
				return false;
			}
			List<string> now = (quests ?? Enumerable.Empty<string>()).Where(q => !string.IsNullOrWhiteSpace(q)).Select(q => q.Trim()).ToList();
			Change(() => group["quests"] = Array(now), !now.SequenceEqual(GroupQuests(name)) || !group.HasKey("quests"));
			return true;
		}

		/// <summary>Adds quests to the end of a quest group (those it has left out); how many were added.</summary>
		public int AddToGroup(string name, IEnumerable<string> quests)
		{
			List<string> had = GroupQuests(name);
			List<string> added = (quests ?? Enumerable.Empty<string>()).Where(q => !string.IsNullOrWhiteSpace(q) && !had.Contains(q)).Distinct().ToList();
			if (GroupNode(name) == null || added.Count == 0)
			{
				return 0;
			}
			SetGroupQuests(name, had.Concat(added));
			return added.Count;
		}

		/// <summary>Takes a quest out of a quest group; whether it had it.</summary>
		public bool RemoveFromGroup(string name, string quest)
		{
			List<string> had = GroupQuests(name);
			return had.Remove(quest) && SetGroupQuests(name, had);
		}

		/// <summary>Adds a node or stop of the map to the quest assigner (drawing from a group, or the default group when null); false when it names one of that name or the name is blank.</summary>
		public bool AddNode(string name, string group = null)
		{
			string node = (name ?? "").Trim();
			if (node.Length == 0 || Nodes.Contains(node))
			{
				return false;
			}
			Change(() =>
			{
				if (!Config["nodes"].IsArray)
				{
					Config["nodes"] = new JSONArray();
				}
				Config["nodes"].Add(NodeObject(node, group));
			});
			return true;
		}

		/// <summary>Takes a node out of the quest assigner (it then gets the default quest); false when it names none of that name.</summary>
		public bool RemoveNode(string name)
		{
			JSONNode node = NodeNode(name);
			if (node == null)
			{
				return false;
			}
			Change(() => Config["nodes"].Remove(node));
			return true;
		}

		/// <summary>Sets the quest group a node draws from (null: the adventure's default group); false when it names no such node.</summary>
		public bool SetNodeGroup(string name, string group)
		{
			JSONNode node = NodeNode(name);
			if (node == null)
			{
				return false;
			}
			Change(() => Put(node, "questGroup", group), group != GameState.Text(node["questGroup"]));
			return true;
		}

		/// <summary>Sets the group a node's emergent events are drawn from (null: the adventure's default); false when it names no such node.</summary>
		public bool SetNodeEmergentGroup(string name, string group)
		{
			JSONNode node = NodeNode(name);
			if (node == null)
			{
				return false;
			}
			Change(() => Put(node, "emergentQuestGroup", group), group != GameState.Text(node["emergentQuestGroup"]));
			return true;
		}

		/// <summary>Sets the quest a node always gets (null: none, it draws); false when it names no such node.</summary>
		public bool SetNodeForced(string name, string quest)
		{
			JSONNode node = NodeNode(name);
			if (node == null)
			{
				return false;
			}
			Change(() => Put(node, "forcedQuest", quest), quest != GameState.Text(node["forcedQuest"]));
			return true;
		}

		/// <summary>Sets a node's own extra quests (drawn with its group's; each "Quest" or "Quest|LIMIT"); false when it names no such node.</summary>
		public bool SetNodeQuests(string name, IEnumerable<string> quests)
		{
			JSONNode node = NodeNode(name);
			if (node == null)
			{
				return false;
			}
			List<string> now = (quests ?? Enumerable.Empty<string>()).Where(q => !string.IsNullOrWhiteSpace(q)).Select(q => q.Trim()).ToList();
			Change(() =>
			{
				JSONArray list = new JSONArray();
				foreach (string quest in now)
				{
					JSONObject entry = new JSONObject();
					entry["name"] = quest;
					list.Add(entry);
				}
				node["quests"] = list;
			}, !now.SequenceEqual(Node(name).Quests) || !node.HasKey("quests") && now.Count > 0);
			return true;
		}

		/// <summary>Sets a node's tags; false when it names no such node.</summary>
		public bool SetNodeTags(string name, IEnumerable<string> tags)
		{
			JSONNode node = NodeNode(name);
			if (node == null)
			{
				return false;
			}
			List<string> now = (tags ?? Enumerable.Empty<string>()).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).ToList();
			Change(() => node["tags"] = Array(now), !now.SequenceEqual(Strings(node["tags"])) && (now.Count > 0 || node.HasKey("tags")));
			return true;
		}

		/// <summary>Sets its map generation's settings from JSON typed in Advanced (an object of the game's newMapGenerationConfig): null when taken, else why not.</summary>
		public string SetMapGeneration(string json)
		{
			JSONNode read = CharacterJson.Read(json);
			if (read == null || !read.IsObject)
			{
				return StudioText.Get("adventure.advanced.not_object");
			}
			try
			{
				JsonUtility.FromJson<MapQuestAssignerPerNodeList.NewMapGeneration>(read.ToString());
			}
			catch (Exception exception)
			{
				return exception.Message;
			}
			Change(() => Config["newMapGenerationConfig"] = read, !CharacterJson.Missing(MapGeneration) ? !GamePatch.Same(MapGeneration, read) : true);
			return null;
		}

		/// <summary>Sets the whole entry from JSON typed in Advanced (an object whose id is the adventure's, read by the game's reader): null when taken, else why not.</summary>
		public string SetEntryJson(string json)
		{
			JSONNode read = CharacterJson.Read(json);
			if (read == null || !read.IsObject)
			{
				return StudioText.Get("adventure.advanced.not_object");
			}
			if (read["id"].Value != Id)
			{
				return StudioText.Get("adventure.advanced.id_kept", ("id", Id));
			}
			try
			{
				JsonUtility.FromJson<AdventureDefinition>(read.ToString());
			}
			catch (Exception exception)
			{
				return exception.Message;
			}
			Change(() => Entry = (JSONObject)read, !GamePatch.Same(Entry, read));
			return null;
		}

		/// <summary>Sets the whole quest assigner file from JSON typed in Advanced (an object with the adventure's entry in its "adventures", read by the game's reader): null when taken, else why not.</summary>
		public string SetAssignerJson(string json)
		{
			JSONNode read = CharacterJson.Read(json);
			if (read == null || !read.IsObject)
			{
				return StudioText.Get("adventure.advanced.not_object");
			}
			JSONNode entry = AdventureRules.AssignerEntry(read, Id);
			if (entry == null)
			{
				return StudioText.Get("adventure.advanced.no_entry", ("id", Id));
			}
			try
			{
				JsonUtility.FromJson<MapQuestAssignerPerNodeList.Config>(read.ToString());
			}
			catch (Exception exception)
			{
				return exception.Message;
			}
			Change(() => AssignerFile = (JSONObject)read, !GamePatch.Same(AssignerFile, read));
			return null;
		}

		/// <summary>A text of the adventure (its brief's title or description) in a language: as changed here (null when emptied), else as the mod has it, else null.</summary>
		public string Text(string key, string language)
		{
			return texts.TryGetValue(TextKey(key, language), out string changed) ? changed : modTexts.Get(key, language);
		}

		/// <summary>Sets a text in a language (blank: none), a run of typing into one text one step of Undo.</summary>
		public void SetText(string key, string language, string text)
		{
			string value = string.IsNullOrWhiteSpace(text) ? null : text;
			if (value == Text(key, language))
			{
				return;
			}
			string at = TextKey(key, language);
			if (typing != at)
			{
				Remember();
			}
			texts[at] = value;
			typing = at;
			Changed?.Invoke();
		}

		/// <summary>The size in pixels the game's own pictures of a kind are (its brief's 1018 by 440, drawn at 509 by 220 atop the brief; its save slot's 524 by 644, filling the slot): a picture of another shape is stretched to it.</summary>
		public static (int width, int height) GameSize(AdventurePicture which)
		{
			return which == AdventurePicture.Brief ? (1018, 440) : (524, 644);
		}

		/// <summary>The image name the game looks for first as one of the adventure's pictures (Asst_MapPreview_&lt;id&gt;, Asst_SlotAdventure_&lt;id&gt;).</summary>
		public string PictureName(AdventurePicture which)
		{
			return (which == AdventurePicture.Brief ? AdventurePictures.BriefPrefix : AdventurePictures.SlotPrefix) + Id;
		}

		/// <summary>The images the game tries for one of the adventure's pictures, in its order (AdventurePictures: its own first, then what it shows without one).</summary>
		public List<string> PictureNames(AdventurePicture which, AtlasConfig atlases)
		{
			return which == AdventurePicture.Brief ? AdventurePictures.BriefNames(Id, atlases) : AdventurePictures.SlotNames(Id, atlases);
		}

		/// <summary>A picture read from the modder's file this session, not saved yet, by its image name, or null.</summary>
		public ArtImage PendingPicture(string name)
		{
			return name != null && pictures.TryGetValue(name, out ArtImage image) ? image : null;
		}

		/// <summary>Whether one of the adventure's own pictures (by image name) is to be taken out of the mod on Save.</summary>
		public bool PictureGone(string name)
		{
			return name != null && picturesGone.Contains(name) && !pictures.ContainsKey(name);
		}

		/// <summary>The mod's own image file of one of the adventure's pictures (a PNG or JPEG in its art/ or assets/images/, as the game finds them), or null (also when it is to be taken out on Save).</summary>
		public string PictureFile(AdventurePicture which)
		{
			string name = PictureName(which);
			return PictureGone(name) ? null : AtlasFiles.PictureFile(ModRoot, name);
		}

		/// <summary>Whether the adventure has a picture of its own of a kind: read this session, or the mod's file.</summary>
		public bool HasPicture(AdventurePicture which)
		{
			return PendingPicture(PictureName(which)) != null || PictureFile(which) != null;
		}

		/// <summary>Gives the adventure one of its pictures from the modder's art (written into the mod as a PNG on Save, as assets/images/&lt;name&gt;.png unless the mod has that picture elsewhere).</summary>
		public void SetPicture(AdventurePicture which, ArtImage image)
		{
			if (image == null)
			{
				return;
			}
			Change(() =>
			{
				string name = PictureName(which);
				pictures[name] = image;
				picturesGone.Remove(name);
			});
		}

		/// <summary>Takes one of the adventure's own pictures away (the mod's file taken out on Save), so the game shows what it shows without one; false when it has none.</summary>
		public bool ClearPicture(AdventurePicture which)
		{
			string name = PictureName(which);
			if (!HasPicture(which))
			{
				return false;
			}
			Change(() =>
			{
				pictures.Remove(name);
				if (AtlasFiles.PictureFile(ModRoot, name) != null)
				{
					picturesGone.Add(name);
				}
			});
			return true;
		}

		/// <summary>Goes back one change; whether there was one.</summary>
		public bool Undo()
		{
			return Step(undo, redo);
		}

		/// <summary>Does the last change undone again; whether there was one.</summary>
		public bool Redo()
		{
			return Step(redo, undo);
		}

		/// <summary>Writes the adventure into the mod, whole or not at all (ModChange): its two files (the game's adventure changed: the patches, a patch that holds nothing taken away), its texts and its own pictures read this session (PNGs; those taken away taken out); then its mod's gameApi raised to what Mod Studio's writing needs. The files written or taken away. Throws what ModChange throws.</summary>
		public List<string> Save()
		{
			List<(string path, string text)> files = new List<(string, string)> { (EntryPath, EntryText()), (AssignerPath, AssignerText()) };
			Dictionary<string, string> textFiles = TextFiles();
			List<(string path, byte[] bytes)> images = PictureWrites(out List<string> imagesGone);
			List<string> writes = files.Where(f => f.text != null).Select(f => f.path).Concat(textFiles.Keys).Concat(images.Select(i => i.path)).ToList();
			List<string> deletes = files.Where(f => f.text == null && File.Exists(f.path)).Select(f => f.path).Concat(imagesGone).ToList();
			ModChange.Run(writes, deletes, ModRoot, change =>
			{
				foreach ((string path, byte[] bytes) in images)
				{
					change.WriteBytes(path, bytes);
				}
				foreach ((string path, string text) in files.Where(f => f.text != null))
				{
					change.Write(path, text);
				}
				foreach (string gone in deletes)
				{
					change.Delete(gone);
				}
				foreach (KeyValuePair<string, string> table in textFiles)
				{
					change.Write(table.Key, table.Value);
				}
			});
			foreach (KeyValuePair<string, string> changed in texts)
			{
				string[] parts = changed.Key.Split('\n');
				modTexts.Set(parts[0], parts[1], changed.Value);
			}
			foreach (ModTextTable table in modTexts.Tables)
			{
				table.Changed = false;
			}
			texts.Clear();
			pictures.Clear();
			picturesGone.Clear();
			IsNew = false;
			saved = State();
			AtlasDraft.NeedsApi(ModRoot);
			StudioEvents.Raise("adventure.saved", ("adventure", Id));
			Changed?.Invoke();
			return writes.Concat(deletes).ToList();
		}

		/// <summary>A JSON object's value of a key, or null when it has none: read without making it (IronJSON's stand-in for a missing key makes the key when read as a number or a bool).</summary>
		public static JSONNode Read(JSONNode node, string key)
		{
			return !CharacterJson.Missing(node) && node.IsObject && node.HasKey(key) ? node[key] : null;
		}

		/// <summary>The strings of a JSON list (none for anything else).</summary>
		public static List<string> Strings(JSONNode list)
		{
			return CharacterJson.Missing(list) || !list.IsArray ? new List<string>() : list.Children.Select(v => v.Value).Where(v => !string.IsNullOrEmpty(v)).ToList();
		}

		private void Named(string name)
		{
			if (!string.IsNullOrWhiteSpace(name))
			{
				texts[TextKey(NameKey, TextLanguages.English)] = name.Trim();
			}
		}

		private JSONNode GroupNode(string name)
		{
			return name == null ? null : Config["questGroups"].Children.FirstOrDefault(g => g.IsObject && g["name"].Value == name);
		}

		private JSONNode NodeNode(string name)
		{
			return name == null ? null : Config["nodes"].Children.FirstOrDefault(n => n.IsObject && n["name"].Value == name);
		}

		private JSONNode Guild()
		{
			if (!Config["guild"].IsObject)
			{
				Config["guild"] = new JSONObject();
			}
			return Config["guild"];
		}

		private void Renamed(string from, string to)
		{
			foreach (string key in new[] { "defaultQuestGroup", "defaultEmergentQuestGroup" })
			{
				if (GameState.Text(Config[key]) == from)
				{
					Put(Config, key, to);
				}
			}
			foreach (JSONNode node in Config["nodes"].Children.Where(n => n.IsObject))
			{
				foreach (string key in new[] { "questGroup", "emergentQuestGroup" })
				{
					if (GameState.Text(node[key]) == from)
					{
						Put(node, key, to);
					}
				}
			}
		}

		private static JSONObject NodeObject(string name, string group)
		{
			JSONObject node = new JSONObject();
			node["name"] = name;
			if (!string.IsNullOrEmpty(group))
			{
				node["questGroup"] = group;
			}
			node["quests"] = new JSONArray();
			return node;
		}

		private static JSONObject GroupObject(string name)
		{
			JSONObject group = new JSONObject();
			group["name"] = name;
			group["quests"] = new JSONArray();
			return group;
		}

		private static JSONArray Array(IEnumerable<string> values)
		{
			JSONArray list = new JSONArray();
			foreach (string value in values)
			{
				list.Add(value);
			}
			return list;
		}

		private static void Put(JSONNode node, string key, string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				node.Remove(key);
			}
			else
			{
				node[key] = value;
			}
		}

		private static void SetNodeName(JSONNode entry, string key, string node, string fallback)
		{
			if (string.IsNullOrEmpty(node) || node == fallback && !entry.HasKey(key))
			{
				entry.Remove(key);
			}
			else
			{
				entry[key] = node;
			}
		}

		private static JSONObject Fresh(string id)
		{
			JSONObject entry = new JSONObject();
			entry["id"] = id;
			return entry;
		}

		private static JSONNode ReadFile(string path)
		{
			return CharacterJson.Read(File.ReadAllText(path)) ?? throw new FormatException(Path.GetFileName(path) + " is not valid JSON");
		}

		private static JSONNode Merged(JSONNode game, string patch, string path)
		{
			try
			{
				JSONNode merged = GamePatch.Apply(game, CharacterJson.Read(patch) ?? throw new FormatException(Path.GetFileName(path) + " is not valid JSON"));
				return merged.IsObject ? merged : throw new FormatException(Path.GetFileName(path) + " doesn't patch an object");
			}
			catch (FormatException exception)
			{
				throw new FormatException(Path.GetFileName(path) + ": " + exception.Message, exception);
			}
		}

		/// <summary>The adventure's files as saving would write them now, without writing them (its entry and its settings, or their patches, and its text tables), by full path; removed gets the patches saving would take away (a game adventure with nothing changed in one).</summary>
		public Dictionary<string, string> UnsavedFiles(out List<string> removed)
		{
			removed = new List<string>();
			Dictionary<string, string> files = new Dictionary<string, string>(TextFiles(), StringComparer.Ordinal);
			foreach ((string path, string text) in new[] { (EntryPath, EntryText()), (AssignerPath, AssignerText()) })
			{
				if (text != null)
				{
					files[path] = text;
				}
				else if (File.Exists(path))
				{
					removed.Add(path);
				}
			}
			return files;
		}

		/// <summary>The adventure's pictures read this session as the PNGs Save writes (over the mod's PNG of that name, else assets/images/&lt;name&gt;.png), and the files Save takes out (those taken away, and a JPEG of a name a PNG replaces).</summary>
		private List<(string path, byte[] bytes)> PictureWrites(out List<string> gone)
		{
			gone = picturesGone.Select(name => AtlasFiles.PictureFile(ModRoot, name)).Where(f => f != null).ToList();
			List<(string path, byte[] bytes)> writes = new List<(string, byte[])>();
			foreach (KeyValuePair<string, ArtImage> picture in pictures.OrderBy(p => p.Key, StringComparer.Ordinal))
			{
				string had = AtlasFiles.PictureFile(ModRoot, picture.Key);
				string path = had != null && string.Equals(Path.GetExtension(had), ".png", StringComparison.OrdinalIgnoreCase) ? had : Path.GetFullPath(Path.Combine(ModRoot, ArtIcon.StatusFolder, picture.Key + ".png"));
				if (had != null && !AtlasFiles.Same(had, path))
				{
					gone.Add(had);
				}
				writes.Add((path, ArtPng.Encode(picture.Value, System.IO.Compression.CompressionLevel.Optimal)));
			}
			return writes;
		}

		private Dictionary<string, string> TextFiles()
		{
			ModTexts now = ModTexts.Read(ModRoot);
			foreach (KeyValuePair<string, string> changed in texts)
			{
				string[] parts = changed.Key.Split('\n');
				now.Set(parts[0], parts[1], changed.Value);
			}
			return now.Changes().Where(change => !File.Exists(change.Key) || File.ReadAllText(change.Key) != change.Value).ToDictionary(c => c.Key, c => c.Value, StringComparer.Ordinal);
		}

		private static string TextKey(string key, string language)
		{
			return key + "\n" + TextLanguages.Code(language);
		}

		private string State()
		{
			return Entry.ToString() + "\n" + AssignerFile.ToString() + "\n" + string.Join("\n", texts.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => t.Key + "=" + t.Value)) + "\n" + string.Join(",", pictures.Keys.OrderBy(k => k, StringComparer.Ordinal)) + "\n" + string.Join(",", picturesGone.OrderBy(k => k, StringComparer.Ordinal));
		}

		private Kept Keep()
		{
			return new Kept { entry = Entry.ToString(), assigner = AssignerFile.ToString(), texts = new Dictionary<string, string>(texts, StringComparer.Ordinal), pictures = new Dictionary<string, ArtImage>(pictures, StringComparer.Ordinal), picturesGone = new HashSet<string>(picturesGone, StringComparer.Ordinal) };
		}

		private void Remember()
		{
			typing = null;
			undo.Add(Keep());
			if (undo.Count > MostUndo)
			{
				undo.RemoveAt(0);
			}
			redo.Clear();
		}

		private void Change(Action change, bool changes = true)
		{
			if (!changes)
			{
				return;
			}
			Remember();
			change();
			Changed?.Invoke();
		}

		private bool Step(List<Kept> from, List<Kept> to)
		{
			if (from.Count == 0)
			{
				return false;
			}
			Kept back = from[from.Count - 1];
			from.RemoveAt(from.Count - 1);
			to.Add(Keep());
			typing = null;
			Entry = (JSONObject)JSONNode.Parse(back.entry);
			AssignerFile = (JSONObject)JSONNode.Parse(back.assigner);
			texts = back.texts;
			pictures = back.pictures;
			picturesGone = back.picturesGone;
			Changed?.Invoke();
			return true;
		}
	}
}
