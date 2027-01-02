using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Adventures;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Lokr.Studio.Texts;

namespace Lokr.Studio.Quests
{
	/// <summary>Where a dialog node of a quest is: its dialog's key and the places down to it (nodes[i0], then children[i1], ...).</summary>
	public sealed class NodePlace
	{
		/// <summary>The dialog's key in the quest's "dialogs".</summary>
		public readonly string Dialog;

		/// <summary>The places down to the node.</summary>
		public readonly int[] Path;

		/// <summary>A node's place.</summary>
		public NodePlace(string dialog, params int[] path)
		{
			Dialog = dialog;
			Path = path ?? new int[0];
		}

		/// <summary>The place of its node's parent (null for a dialog's top node).</summary>
		public NodePlace Parent => Path.Length <= 1 ? null : new NodePlace(Dialog, Path.Take(Path.Length - 1).ToArray());

		/// <summary>Its place among its siblings.</summary>
		public int Index => Path.Length == 0 ? -1 : Path[Path.Length - 1];

		/// <summary>The place of one of its node's next nodes.</summary>
		public NodePlace Child(int index)
		{
			return new NodePlace(Dialog, Path.Concat(new[] { index }).ToArray());
		}

		/// <summary>The place of a sibling.</summary>
		public NodePlace Sibling(int index)
		{
			int[] path = Path.ToArray();
			path[path.Length - 1] = index;
			return new NodePlace(Dialog, path);
		}

		/// <summary>Whether it is the same place as another.</summary>
		public bool Same(NodePlace other)
		{
			return other != null && other.Dialog == Dialog && other.Path.SequenceEqual(Path);
		}

		/// <summary>The place in a developer's words.</summary>
		public override string ToString()
		{
			return Dialog + "/" + string.Join(".", Path);
		}
	}

	/// <summary>A quest of a mod being changed on the quest screen, held as the game's file holds it (its JSON, every key kept: those the screen doesn't change stay as they are, guarded reads never making keys): a quest of the mod's own (quests/&lt;id&gt;.json, or the file of the mod's holding it, its other quests kept) or one of the game's changed by the mod (its patch of the game's file, only what differs, made by GamePatch, entry by id for a file of several quests; the mod's changes to the game's other quests in that patch kept); its lines in English in the quest itself, in other languages the mod's strings by the keys the game looks them up by (&lt;quest&gt;.&lt;n&gt;, the quest's localizationIdOverride or id in lower case); its lines' own pictures read from the modder's files (written into art/quests/&lt;id&gt;/ on Save, still or animated as the game reads pictures); every change one step of Undo, and whether it differs from what was last saved.</summary>
	public sealed class QuestDraft
	{
		/// <summary>The most changes Undo goes back.</summary>
		public const int MostUndo = 100;

		/// <summary>The folder under the mod's art/ its quests' own pictures are written into (then the quest's id).</summary>
		public const string PicturesFolder = "quests";

		private sealed class Kept
		{
			public string quest;

			public Dictionary<string, string> texts;

			public Dictionary<string, AtlasArt> pictures;
		}

		private readonly ModTexts modTexts;

		private Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.Ordinal);

		private Dictionary<string, AtlasArt> pictures = new Dictionary<string, AtlasArt>(StringComparer.Ordinal);

		private readonly List<Kept> undo = new List<Kept>();

		private readonly List<Kept> redo = new List<Kept>();

		private string typing;

		private string saved;

		private QuestDraft(string modRoot, string id, JSONObject quest, GameQuest game, bool isNew)
		{
			ModRoot = modRoot;
			Id = id;
			Quest = quest;
			Game = game;
			IsNew = isNew;
			modTexts = ModTexts.Read(modRoot);
			saved = isNew ? null : State();
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>The quest's id.</summary>
		public string Id { get; }

		/// <summary>Its JSON as the game's file holds it (changed in place by the draft's changes).</summary>
		public JSONObject Quest { get; private set; }

		/// <summary>The game's quest it changes, or null for one of the mod's own.</summary>
		public GameQuest Game { get; }

		/// <summary>Whether it is one of the game's changed by the mod (saved as a patch of the game's file).</summary>
		public bool ChangesGame => Game != null;

		/// <summary>Whether it was made here and never saved.</summary>
		public bool IsNew { get; private set; }

		/// <summary>Called after every change, Undo and Redo.</summary>
		public event Action Changed;

		/// <summary>Whether Undo has a change to go back.</summary>
		public bool CanUndo => undo.Count > 0;

		/// <summary>Whether Redo has a change undone to do again.</summary>
		public bool CanRedo => redo.Count > 0;

		/// <summary>Whether it differs from what was last saved (one never saved always does).</summary>
		public bool Unsaved => saved == null || saved != State();

		/// <summary>The file it is saved into: the mod's file holding it (else quests/&lt;id&gt;.json), or the mod's patch of the game's file.</summary>
		public string FilePath => ChangesGame ? QuestFiles.PatchPath(ModRoot, Game.File) : QuestFiles.PathOf(ModRoot, Id);

		/// <summary>The id its lines are translated by, as the game takes it (its localizationIdOverride, else its id, in lower case).</summary>
		public string TextId => (string.IsNullOrWhiteSpace(Text("localizationIdOverride")) ? Id : Text("localizationIdOverride")).ToLowerInvariant();

		/// <summary>One of the mod's own quests, or one of the game's as the mod changes it, read from its file; throws FormatException when its file can't be read as the game's shape, or the game has no such quest.</summary>
		public static QuestDraft Open(string modRoot, string id, bool changesGame)
		{
			if (changesGame)
			{
				GameQuest game = QuestFiles.GameQuestOf(id) ?? throw new FormatException("the game has no quest " + id);
				string patch = QuestFiles.PatchPath(modRoot, game.File);
				string merged = File.Exists(patch) ? GamePatch.Apply(game.FileText, File.ReadAllText(patch)) : game.FileText;
				JSONObject quest = Find(CharacterJson.Read(merged), id) ?? throw new FormatException(Path.GetFileName(patch) + " takes the game's " + id + " out");
				return new QuestDraft(modRoot, id, quest, game, false);
			}
			string path = QuestFiles.PathOf(modRoot, id);
			JSONObject own = Find(CharacterJson.Read(File.ReadAllText(path)) ?? throw new FormatException(Path.GetFileName(path) + " isn't JSON"), id) ?? throw new FormatException(Path.GetFileName(path) + " has no quest " + id);
			return new QuestDraft(modRoot, id, own, null, false);
		}

		/// <summary>A new quest of the mod's own (not written until saved): empty (no marker, no fight, an onReach with no steps), or a copy of one of the game's (everything it has, under the new id).</summary>
		public static QuestDraft New(string modRoot, string id, string copyOf = null)
		{
			JSONObject quest = QuestFiles.GameQuestOf(copyOf)?.Definition;
			if (quest == null)
			{
				quest = new JSONObject();
				quest["id"] = id;
				JSONObject cinematics = new JSONObject();
				cinematics["onReach"] = new JSONArray();
				quest["cinematics"] = cinematics;
			}
			else
			{
				quest["id"] = id;
			}
			return new QuestDraft(modRoot, id, quest, null, true);
		}

		/// <summary>A change to one of the game's quests the mod has no patch of yet, as the game's file has it.</summary>
		public static QuestDraft ChangeGame(string modRoot, string id)
		{
			return Open(modRoot, id, true);
		}

		/// <summary>The quest of an id in a file's JSON (the file itself, or its entry of that id when it holds several), a copy; null when it has none.</summary>
		public static JSONObject Find(JSONNode root, string id)
		{
			if (CharacterJson.Missing(root))
			{
				return null;
			}
			JSONNode found = root.IsArray ? root.Children.FirstOrDefault(q => q.IsObject && q.HasKey("id") && q["id"].Value == id) : root.IsObject && root.HasKey("id") && root["id"].Value == id ? root : null;
			return found?.Clone() as JSONObject;
		}

		/// <summary>A field of the quest, or null when it hasn't one (read without making it).</summary>
		public JSONNode Field(string key)
		{
			return Quest.HasKey(key) ? Quest[key] : null;
		}

		/// <summary>A text field of the quest, or null.</summary>
		public string Text(string key)
		{
			JSONNode value = Field(key);
			return value != null && value.IsString ? value.Value : null;
		}

		/// <summary>A true/false field of the quest, or null when it hasn't one or it is C# ({"hook": name}).</summary>
		public bool? Bool(string key)
		{
			JSONNode value = Field(key);
			return value != null && value.IsBoolean ? value.AsBool : (bool?)null;
		}

		/// <summary>The C# hook a field is decided by ({"hook": name}), or null.</summary>
		public string HookOf(string key)
		{
			JSONNode value = Field(key);
			return value != null && value.IsObject && value.HasKey("hook") && value["hook"].IsString ? value["hook"].Value : null;
		}

		/// <summary>A number field of the quest, or null.</summary>
		public double? Number(string key)
		{
			JSONNode value = Field(key);
			return value != null && value.IsNumber ? value.AsDouble : (double?)null;
		}

		/// <summary>A list of texts of the quest (its tags, its encounters), empty when it has none.</summary>
		public List<string> Strings(string key)
		{
			JSONNode value = Field(key);
			return value != null && value.IsArray ? value.Children.Select(v => v.Value).ToList() : new List<string>();
		}

		/// <summary>Sets a field of the quest (null takes it out); whether it changed.</summary>
		public bool Set(string key, JSONNode value)
		{
			JSONNode had = Field(key);
			if (value == null ? had == null : had != null && GamePatch.Same(had, value))
			{
				return false;
			}
			Remember();
			if (value == null)
			{
				Quest.Remove(key);
			}
			else
			{
				Quest[key] = value.Clone();
			}
			Done();
			return true;
		}

		/// <summary>Sets a list of texts (none takes it out); whether it changed.</summary>
		public bool SetStrings(string key, IEnumerable<string> values)
		{
			List<string> list = (values ?? Enumerable.Empty<string>()).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).Distinct().ToList();
			if (list.Count == 0)
			{
				return Set(key, null);
			}
			JSONArray array = new JSONArray();
			foreach (string value in list)
			{
				array.Add(value);
			}
			return Set(key, array);
		}

		/// <summary>The keys of its dialogs, in its file's order.</summary>
		public List<string> DialogKeys => Part("dialogs")?.Linq.Select(d => d.Key).ToList() ?? new List<string>();

		/// <summary>A dialog by its key, or null.</summary>
		public JSONNode Dialog(string key)
		{
			JSONNode dialogs = Part("dialogs");
			return dialogs != null && key != null && dialogs.HasKey(key) && dialogs[key].IsObject ? dialogs[key] : null;
		}

		/// <summary>Adds a dialog (its key the first free of theDialog, dialog2, ...; its id its key) with no lines yet; its key.</summary>
		public string AddDialog()
		{
			List<string> keys = DialogKeys;
			string key = new[] { "theDialog" }.Concat(Enumerable.Range(2, 999).Select(n => "dialog" + n)).First(k => !keys.Contains(k));
			Remember();
			JSONObject dialog = new JSONObject();
			dialog["id"] = key;
			dialog["nodes"] = new JSONArray();
			MakePart("dialogs")[key] = dialog;
			Done();
			return key;
		}

		/// <summary>Takes a dialog out (and the steps showing it); whether it was there.</summary>
		public bool RemoveDialog(string key)
		{
			if (Dialog(key) == null)
			{
				return false;
			}
			Remember();
			Part("dialogs").Remove(key);
			if (Part("dialogs").Count == 0)
			{
				Quest.Remove("dialogs");
			}
			foreach (string moment in Moments)
			{
				JSONArray steps = Steps(moment);
				for (int i = steps.Count - 1; i >= 0; i--)
				{
					if (steps[i].IsObject && steps[i].HasKey("showDialog") && steps[i]["showDialog"].Value == key)
					{
						steps.Remove(i);
					}
				}
			}
			Done();
			return true;
		}

		/// <summary>A dialog node at a place, or null.</summary>
		public JSONNode Node(NodePlace place)
		{
			if (place == null || place.Path.Length == 0)
			{
				return null;
			}
			JSONNode list = Nodes(place.Dialog);
			JSONNode node = null;
			foreach (int index in place.Path)
			{
				if (list == null || !list.IsArray || index < 0 || index >= list.Count)
				{
					return null;
				}
				node = list[index];
				list = node.IsObject && node.HasKey("children") ? node["children"] : null;
			}
			return node;
		}

		/// <summary>The list a place's node is in: its dialog's top nodes, or its parent's next nodes (made when asked for).</summary>
		public JSONArray ListOf(NodePlace place, bool make = false)
		{
			if (place.Path.Length <= 1)
			{
				return Nodes(place.Dialog);
			}
			return NextOf(Node(place.Parent), make);
		}

		/// <summary>A node's next nodes (its "children"), made when asked for, or null.</summary>
		public static JSONArray NextOf(JSONNode node, bool make = false)
		{
			if (node == null || !node.IsObject)
			{
				return null;
			}
			if (node.HasKey("children") && node["children"].IsArray)
			{
				return (JSONArray)node["children"];
			}
			if (!make)
			{
				return null;
			}
			JSONArray children = new JSONArray();
			node["children"] = children;
			return children;
		}

		/// <summary>A dialog's top nodes, or null.</summary>
		public JSONArray Nodes(string dialog)
		{
			JSONNode found = Dialog(dialog);
			return found != null && found.HasKey("nodes") && found["nodes"].IsArray ? (JSONArray)found["nodes"] : null;
		}

		/// <summary>Adds a node of a kind (QuestLines' kinds) at the end of a dialog's top nodes (under: null) or of a node's next nodes, its lines numbered in the quest so they can be translated; its place, or null.</summary>
		public NodePlace AddNode(string dialog, NodePlace under, string kind)
		{
			JSONNode made = QuestLines.Make(kind, this);
			if (made == null || Dialog(dialog) == null || under != null && Node(under) == null)
			{
				return null;
			}
			Remember();
			JSONArray list = under == null ? Nodes(dialog) : NextOf(Node(under), true);
			if (list == null)
			{
				JSONNode found = Dialog(dialog);
				found["nodes"] = list = new JSONArray();
			}
			if (under != null && Node(under).HasKey("exit") && QuestLines.IsReply(Node(under)))
			{
				Node(under).Remove("exit");
			}
			list.Add(made);
			Done();
			return under == null ? new NodePlace(dialog, list.Count - 1) : under.Child(list.Count - 1);
		}

		/// <summary>Takes a node out with the nodes after it; whether it was there.</summary>
		public bool RemoveNode(NodePlace place)
		{
			JSONArray list = place == null ? null : ListOf(place);
			if (list == null || place.Index < 0 || place.Index >= list.Count)
			{
				return false;
			}
			Remember();
			list.Remove(place.Index);
			Done();
			return true;
		}

		/// <summary>Moves a node up (by -1) or down (by 1) among its siblings; its place then, or the same when it can't move.</summary>
		public NodePlace MoveNode(NodePlace place, int by)
		{
			JSONArray list = place == null ? null : ListOf(place);
			int to = place == null ? -1 : place.Index + by;
			if (list == null || to < 0 || to >= list.Count)
			{
				return place;
			}
			Remember();
			JSONNode moved = list[place.Index];
			list[place.Index] = list[to];
			list[to] = moved;
			Done();
			return place.Sibling(to);
		}

		/// <summary>Sets a field of a node (null takes it out); whether it changed.</summary>
		public bool SetNode(NodePlace place, string field, JSONNode value)
		{
			JSONNode node = Node(place);
			if (node == null)
			{
				return false;
			}
			JSONNode had = node.HasKey(field) ? node[field] : null;
			if (value == null ? had == null : had != null && GamePatch.Same(had, value))
			{
				return false;
			}
			Remember();
			if (value == null)
			{
				node.Remove(field);
			}
			else
			{
				Node(place)[field] = value.Clone();
			}
			Done();
			return true;
		}

		/// <summary>A line of a node (its text, narrator or map text) in a language: in English as the quest has it (a plain text, or a numbered line's "en"), in another as changed here, else the mod's strings by its key; null when it has none.</summary>
		public string Line(NodePlace place, string field, string language)
		{
			JSONNode value = Node(place) is JSONNode node && node.HasKey(field) ? node[field] : null;
			if (value == null)
			{
				return null;
			}
			if (language == TextLanguages.English)
			{
				return value.IsString ? value.Value : value.IsObject && value.HasKey("en") ? value["en"].Value : null;
			}
			string key = LineKey(value);
			return key == null ? null : TextOf(key, language);
		}

		/// <summary>The key a numbered line is translated by (&lt;quest&gt;.&lt;n&gt;, as the game looks it up), or null for a plain text or C#.</summary>
		public string LineKey(JSONNode value)
		{
			return value != null && value.IsObject && value.HasKey("loc") && value.HasKey("id") && value["id"].IsNumber ? TextId + "." + value["id"].AsInt : null;
		}

		/// <summary>Writes a line of a node in a language (English into the quest; another into the mod's strings by its key, the line numbered first when it is a plain text); a run of typing into one line is one step of Undo.</summary>
		public void SetLine(NodePlace place, string field, string language, string text)
		{
			JSONNode node = Node(place);
			if (node == null || (Line(place, field, language) ?? "") == (text ?? ""))
			{
				return;
			}
			string run = place + "|" + field + "|" + language;
			if (typing != run)
			{
				Remember();
				typing = run;
			}
			JSONNode value = node.HasKey(field) ? node[field] : null;
			if (value == null || value.IsString || value.IsObject && !value.HasKey("loc") && !value.HasKey("hook"))
			{
				string english = value != null && value.IsString ? value.Value : "";
				value = Numbered(QuestLines.LineKind(node, field), english);
				node[field] = value;
			}
			if (value.IsObject && value.HasKey("hook"))
			{
				return;
			}
			if (language == TextLanguages.English)
			{
				value["en"] = text ?? "";
			}
			else
			{
				texts[LineKey(value) + "\n" + TextLanguages.Code(language)] = text ?? "";
			}
			Changed?.Invoke();
		}

		/// <summary>A numbered line ({"loc": kind, "id": the next free number, "en": text}).</summary>
		public JSONObject Numbered(string kind, string english)
		{
			JSONObject line = new JSONObject();
			line["loc"] = kind;
			line["id"] = NextNumber();
			line["en"] = english ?? "";
			return line;
		}

		/// <summary>The next free line number of the quest (after the highest any numbered line has).</summary>
		public int NextNumber()
		{
			return Numbers(Quest).DefaultIfEmpty(0).Max() + 1;
		}

		/// <summary>The keys of its reward lists, in its file's order.</summary>
		public List<string> ResultNames => Part("results")?.Linq.Select(r => r.Key).ToList() ?? new List<string>();

		/// <summary>A reward list by name (its rewards; null when it is C# or there is none).</summary>
		public JSONArray Rewards(string name)
		{
			JSONNode results = Part("results");
			return results != null && name != null && results.HasKey(name) && results[name].IsArray ? (JSONArray)results[name] : null;
		}

		/// <summary>Adds a reward list (its name the first free of success, rewards2, ...) with no rewards; its name.</summary>
		public string AddResults(string wanted = null)
		{
			List<string> names = ResultNames;
			string name = !string.IsNullOrWhiteSpace(wanted) && !names.Contains(wanted.Trim()) ? wanted.Trim() : !names.Contains("success") ? "success" : Enumerable.Range(2, 999).Select(n => "rewards" + n).First(k => !names.Contains(k));
			Remember();
			MakePart("results")[name] = new JSONArray();
			Done();
			return name;
		}

		/// <summary>Takes a reward list out; whether it was there.</summary>
		public bool RemoveResults(string name)
		{
			JSONNode results = Part("results");
			if (results == null || !results.HasKey(name))
			{
				return false;
			}
			Remember();
			results.Remove(name);
			if (results.Count == 0)
			{
				Quest.Remove("results");
			}
			Done();
			return true;
		}

		/// <summary>Adds a reward to a list; whether it was added.</summary>
		public bool AddReward(string list, JSONNode reward)
		{
			JSONArray rewards = Rewards(list);
			if (rewards == null || reward == null)
			{
				return false;
			}
			Remember();
			rewards.Add(reward.Clone());
			Done();
			return true;
		}

		/// <summary>Sets a reward of a list (null takes it out); whether it changed.</summary>
		public bool SetReward(string list, int index, JSONNode reward)
		{
			JSONArray rewards = Rewards(list);
			if (rewards == null || index < 0 || index >= rewards.Count || reward != null && GamePatch.Same(rewards[index], reward))
			{
				return false;
			}
			Remember();
			if (reward == null)
			{
				Rewards(list).Remove(index);
			}
			else
			{
				Rewards(list)[index] = reward.Clone();
			}
			Done();
			return true;
		}

		/// <summary>The moments something happens at (the cinematics the game plays by name), in order.</summary>
		public static readonly string[] Moments = Ironhide.Legends.Model.Metagame.QuestRules.Cinematics;

		/// <summary>The steps of a moment (a cinematic), empty when it has none (the empty list isn't made in the quest until a step is added).</summary>
		public JSONArray Steps(string moment)
		{
			JSONNode cinematics = Part("cinematics");
			return cinematics != null && moment != null && cinematics.HasKey(moment) && cinematics[moment].IsArray ? (JSONArray)cinematics[moment] : new JSONArray();
		}

		/// <summary>The cinematics other than the game's four moments, in its file's order (kept as they are).</summary>
		public List<string> OtherCinematics => Part("cinematics")?.Linq.Select(c => c.Key).Where(k => !Moments.Contains(k)).ToList() ?? new List<string>();

		/// <summary>Whether the quest has a moment's cinematic (even with no steps).</summary>
		public bool HasMoment(string moment)
		{
			JSONNode cinematics = Part("cinematics");
			return cinematics != null && cinematics.HasKey(moment);
		}

		/// <summary>Adds a step at the end of a moment (at: its place, -1 the end); whether it was added.</summary>
		public bool AddStep(string moment, JSONNode step, int at = -1)
		{
			if (step == null || !Moments.Contains(moment))
			{
				return false;
			}
			Remember();
			JSONNode cinematics = MakePart("cinematics");
			if (!cinematics.HasKey(moment) || !cinematics[moment].IsArray)
			{
				cinematics[moment] = new JSONArray();
			}
			JSONArray steps = (JSONArray)cinematics[moment];
			if (at < 0 || at >= steps.Count)
			{
				steps.Add(step.Clone());
			}
			else
			{
				List<JSONNode> all = steps.Children.ToList();
				all.Insert(at, step.Clone());
				JSONArray made = new JSONArray();
				foreach (JSONNode one in all)
				{
					made.Add(one);
				}
				cinematics[moment] = made;
			}
			Done();
			return true;
		}

		/// <summary>Sets a step of a moment (null takes it out); whether it changed.</summary>
		public bool SetStep(string moment, int index, JSONNode step)
		{
			JSONArray steps = Steps(moment);
			if (index < 0 || index >= steps.Count || step != null && GamePatch.Same(steps[index], step))
			{
				return false;
			}
			Remember();
			if (step == null)
			{
				Steps(moment).Remove(index);
			}
			else
			{
				Steps(moment)[index] = step.Clone();
			}
			Done();
			return true;
		}

		/// <summary>Moves a step up (-1) or down (1); its place then.</summary>
		public int MoveStep(string moment, int index, int by)
		{
			JSONArray steps = Steps(moment);
			int to = index + by;
			if (index < 0 || index >= steps.Count || to < 0 || to >= steps.Count)
			{
				return index;
			}
			Remember();
			JSONNode moved = steps[index];
			steps[index] = steps[to];
			steps[to] = moved;
			Done();
			return to;
		}

		/// <summary>Gives a line a picture of the modder's own, still or animated (written into the mod on Save as the game reads pictures, named after the quest and the line's number); whether it was given.</summary>
		public bool SetPicture(NodePlace place, AtlasArt art)
		{
			JSONNode node = Node(place);
			if (node == null || art == null || art.Frames.Count == 0)
			{
				return false;
			}
			Remember();
			string name = PictureName(place);
			pictures[name] = art;
			Node(place)["icon"] = name;
			Done();
			return true;
		}

		/// <summary>The image name a line's own picture goes by (the quest's id and the line's place, made safe for a file), so it replaces none of the game's images.</summary>
		public string PictureName(NodePlace place)
		{
			string raw = "quest_" + Id + "_" + place.Dialog + "_" + string.Join("_", place.Path);
			return new string(raw.Select(c => char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-' ? c : '_').ToArray());
		}

		/// <summary>A picture read this session, not saved yet, or null.</summary>
		public AtlasArt PendingPicture(string name)
		{
			return name != null && pictures.TryGetValue(name, out AtlasArt art) ? art : null;
		}

		/// <summary>A text of the quest's in a language as changed here (null when emptied), else as the mod has it, else null.</summary>
		public string TextOf(string key, string language)
		{
			return texts.TryGetValue(key + "\n" + TextLanguages.Code(language), out string changed) ? changed.Length == 0 ? null : changed : modTexts.Get(key, language);
		}

		/// <summary>The quest as the game would read it once saved (its own JSON, or the game's with the patch laid over it).</summary>
		public JSONObject AsGameReads()
		{
			return ChangesGame ? Find(CharacterJson.Read(ReadText()), Id) ?? (JSONObject)Quest.Clone() : (JSONObject)Quest.Clone();
		}

		/// <summary>What the file it is saved into would hold now: the mod's file with the quest in (the file's other quests kept), or the patch of the game's file holding only what differs (null when nothing does).</summary>
		public string FileText()
		{
			if (ChangesGame)
			{
				JSONNode gameRoot = CharacterJson.Read(Game.FileText);
				JSONNode merged = MergedGameFile();
				if (!Game.InArray)
				{
					JSONObject single = GamePatch.Diff(gameRoot, Quest);
					return GamePatch.Empty(single) ? null : CharacterJson.Write(single);
				}
				JSONArray patch = new JSONArray();
				foreach (JSONNode entry in merged.Children)
				{
					string id = entry.IsObject && entry.HasKey("id") ? entry["id"].Value : null;
					JSONNode had = gameRoot.Children.FirstOrDefault(g => g.IsObject && g.HasKey("id") && g["id"].Value == id);
					if (had == null)
					{
						continue;
					}
					JSONObject diff = GamePatch.Diff(had, id == Id ? (JSONNode)Quest : entry);
					if (GamePatch.Empty(diff))
					{
						continue;
					}
					JSONObject keyed = new JSONObject();
					keyed["id"] = id;
					foreach (KeyValuePair<string, JSONNode> pair in diff.Linq)
					{
						keyed[pair.Key] = pair.Value;
					}
					patch.Add(keyed);
				}
				return patch.Count == 0 ? null : CharacterJson.Write(patch);
			}
			JSONNode root = File.Exists(FilePath) ? ReadFile(FilePath) : null;
			if (root != null && root.IsArray && root.Children.Any(q => q.IsObject && q.HasKey("id") && q["id"].Value == Id))
			{
				JSONArray file = (JSONArray)root.Clone();
				for (int i = 0; i < file.Count; i++)
				{
					if (file[i].IsObject && file[i].HasKey("id") && file[i]["id"].Value == Id)
					{
						file[i] = Quest.Clone();
					}
				}
				return CharacterJson.Write(file);
			}
			return CharacterJson.Write(Quest);
		}

		/// <summary>Its file as the game would read it once saved: its own file, or the game's file with the patch merged in.</summary>
		public string ReadText()
		{
			string text = FileText();
			return ChangesGame ? text == null ? Game.FileText : GamePatch.Apply(Game.FileText, text) : text;
		}

		/// <summary>The file as the program's content reads it while unsaved (full path to text; a patch that holds nothing as an empty one, so it changes nothing), for the game's checks and headless plays.</summary>
		public Dictionary<string, string> Edits()
		{
			return new Dictionary<string, string>(StringComparer.Ordinal) { [FilePath] = FileText() ?? (Game != null && Game.InArray ? "[]\n" : "{}\n") };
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

		/// <summary>Writes the quest into the mod, whole or not at all (ModChange): its file (one of the game's changed: the patch, or no patch when nothing differs), its lines' pictures read this session as the game reads pictures, and its texts; a quest with map steps raises the mod's gameApi to 3.31. The files written. Throws what ModChange throws.</summary>
		public List<string> Save()
		{
			string file = FilePath;
			string text = FileText();
			Dictionary<string, string> textFiles = TextFiles();
			List<(string path, byte[] bytes)> files = new List<(string, byte[])>();
			string folder = Path.GetFullPath(Path.Combine(ModRoot, ArtIcon.Folder, PicturesFolder, Safe(Id)));
			foreach (KeyValuePair<string, AtlasArt> picture in pictures.Where(p => UsesPicture(p.Key)))
			{
				files.AddRange(picture.Value.Files(folder, picture.Key, Effects.SharpPixels.ModDefault(ModRoot)).Select(f => (Path.GetFullPath(f.path), f.bytes)));
			}
			List<string> writes = files.Select(f => f.path).Concat(textFiles.Keys).ToList();
			List<string> deletes = new List<string>();
			if (text != null)
			{
				writes.Add(file);
			}
			else if (File.Exists(file))
			{
				deletes.Add(file);
			}
			ModChange.Run(writes, deletes, ModRoot, change =>
			{
				if (text != null)
				{
					change.Write(file, text);
				}
				foreach (string gone in deletes)
				{
					change.Delete(gone);
				}
				foreach ((string path, byte[] bytes) in files)
				{
					change.WriteBytes(path, bytes);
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
			IsNew = false;
			saved = State();
			if (QuestMapSteps.NeedsApi31(Quest))
			{
				Drafts.JsonDraft.NeedsApi31(ModRoot);
			}
			StudioEvents.Raise("quest.saved", ("quest", Id));
			Changed?.Invoke();
			return writes.Concat(deletes).ToList();
		}

		/// <summary>Whether a line of the quest names a picture.</summary>
		private bool UsesPicture(string name)
		{
			return Icons(Quest).Contains(name);
		}

		private static IEnumerable<string> Icons(JSONNode value)
		{
			if (value == null)
			{
				yield break;
			}
			if (value.IsObject && value.HasKey("icon") && value["icon"].IsString)
			{
				yield return value["icon"].Value;
			}
			if (value.IsObject || value.IsArray)
			{
				foreach (JSONNode child in value.Children)
				{
					foreach (string icon in Icons(child))
					{
						yield return icon;
					}
				}
			}
		}

		private static IEnumerable<int> Numbers(JSONNode value)
		{
			if (value == null)
			{
				yield break;
			}
			if (value.IsObject && value.HasKey("loc") && value.HasKey("id") && value["id"].IsNumber)
			{
				yield return value["id"].AsInt;
			}
			if (value.IsObject || value.IsArray)
			{
				foreach (JSONNode child in value.Children)
				{
					foreach (int number in Numbers(child))
					{
						yield return number;
					}
				}
			}
		}

		private JSONNode Part(string key)
		{
			return Quest.HasKey(key) && Quest[key].IsObject ? Quest[key] : null;
		}

		private JSONNode MakePart(string key)
		{
			if (!Quest.HasKey(key) || !Quest[key].IsObject)
			{
				Quest[key] = new JSONObject();
			}
			return Quest[key];
		}

		private JSONNode MergedGameFile()
		{
			string patch = QuestFiles.PatchPath(ModRoot, Game.File);
			string merged = Game.FileText;
			if (File.Exists(patch))
			{
				try
				{
					merged = GamePatch.Apply(Game.FileText, File.ReadAllText(patch));
				}
				catch (FormatException)
				{
					merged = Game.FileText;
				}
			}
			JSONNode root = CharacterJson.Read(merged);
			return CharacterJson.Missing(root) ? CharacterJson.Read(Game.FileText) : root;
		}

		private static JSONNode ReadFile(string path)
		{
			try
			{
				return CharacterJson.Read(File.ReadAllText(path));
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				return null;
			}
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

		private static string Safe(string name)
		{
			return new string((name ?? "").Select(c => char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-' ? c : '_').ToArray());
		}

		private string State()
		{
			return CharacterJson.Write(Quest) + "\n" + string.Join("\n", texts.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => t.Key + "=" + t.Value)) + "\n" + string.Join(",", pictures.Keys.OrderBy(k => k, StringComparer.Ordinal));
		}

		private Kept Keep()
		{
			return new Kept { quest = CharacterJson.Write(Quest), texts = new Dictionary<string, string>(texts, StringComparer.Ordinal), pictures = new Dictionary<string, AtlasArt>(pictures, StringComparer.Ordinal) };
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

		private void Done()
		{
			typing = null;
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
			Quest = CharacterJson.Read(back.quest) as JSONObject ?? Quest;
			texts = back.texts;
			pictures = back.pictures;
			Changed?.Invoke();
			return true;
		}
	}
}
