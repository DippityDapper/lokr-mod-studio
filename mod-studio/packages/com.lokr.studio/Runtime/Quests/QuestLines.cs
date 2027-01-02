using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Quests
{
	/// <summary>A quest's dialog nodes in a modder's words, as the game's dialog builder reads them: a line (type Dialog: who says it, a picture, its text and map text), a reply (type Response), and the replies the game's own builder makes (a dice challenge, one that needs an item, one that costs gold, one that gives rewards: type Custom and its subtype); what a reply does when taken (its onChoose actions: starting the quest's fight, changing a counter), the recruits a node lists and where it jumps.</summary>
	public static class QuestLines
	{
		/// <summary>A line.</summary>
		public const string Line = "line";

		/// <summary>A plain reply.</summary>
		public const string Reply = "reply";

		/// <summary>A dice challenge (Custom diceChallenge): the party rolls, a line after it for success and one for failure.</summary>
		public const string Dice = "dice";

		/// <summary>A reply that needs an item (Custom item).</summary>
		public const string Item = "item";

		/// <summary>A reply that costs gold (Custom loot).</summary>
		public const string Gold = "gold";

		/// <summary>A reply that gives rewards (Custom rewards): the rewards screen of one of the quest's reward lists.</summary>
		public const string Rewards = "rewards";

		/// <summary>A reply of a mod's own subtype, or anything else the game reads.</summary>
		public const string Other = "other";

		/// <summary>The kinds a node can be made as, lines first.</summary>
		public static readonly string[] Kinds = { Line, Reply, Dice, Item, Gold, Rewards };

		/// <summary>The speaker the game's lines name (the map's own cinematic object).</summary>
		public const string MapSpeaker = "mapCinematicId";

		/// <summary>A new node of a kind, its lines numbered in the quest (so they can be translated), as the game's quests most often have it; null for a kind there is none of.</summary>
		public static JSONNode Make(string kind, QuestDraft draft)
		{
			JSONObject node = new JSONObject();
			switch (kind)
			{
				case Line:
					node["type"] = "Dialog";
					node["text"] = draft.Numbered("D", "");
					node["who"] = MapSpeaker;
					node["children"] = new JSONArray();
					return node;
				case Reply:
					node["type"] = "Response";
					node["text"] = draft.Numbered("R", "");
					node["exit"] = true;
					return node;
				case Dice:
				{
					node["type"] = "Custom";
					node["subtype"] = "diceChallenge";
					node["text"] = draft.Numbered("R", "");
					JSONObject challenge = new JSONObject();
					challenge["requirements"] = true;
					node["challenge"] = challenge;
					JSONArray after = new JSONArray();
					foreach (string result in new[] { "success", "failure" })
					{
						JSONObject line = new JSONObject();
						line["type"] = "Dialog";
						JSONObject condition = new JSONObject();
						condition["challenge"] = result;
						line["condition"] = condition;
						JSONObject remember = new JSONObject();
						remember["rememberChallengeHero"] = result;
						line["onEnter"] = remember;
						line["text"] = draft.Numbered("D", "");
						line["who"] = MapSpeaker;
						JSONArray replies = new JSONArray();
						JSONObject leave = new JSONObject();
						leave["type"] = "Response";
						leave["text"] = draft.Numbered("R", "");
						leave["exit"] = true;
						replies.Add(leave);
						line["children"] = replies;
						after.Add(line);
					}
					node["children"] = after;
					return node;
				}
				case Item:
					node["type"] = "Custom";
					node["subtype"] = "item";
					node["item"] = "";
					node["text"] = draft.Numbered("R", "");
					node["exit"] = true;
					return node;
				case Gold:
					node["type"] = "Custom";
					node["subtype"] = "loot";
					node["amount"] = 10;
					node["text"] = draft.Numbered("R", "");
					node["exit"] = true;
					return node;
				case Rewards:
				{
					node["type"] = "Custom";
					node["subtype"] = "rewards";
					JSONObject rewards = new JSONObject();
					rewards["results"] = draft.ResultNames.FirstOrDefault() ?? "success";
					node["rewards"] = rewards;
					node["rewardsParams"] = new JSONObject();
					node["exit"] = true;
					return node;
				}
				default:
					return null;
			}
		}

		/// <summary>What a node is (one of Kinds, or Other).</summary>
		public static string KindOf(JSONNode node)
		{
			string type = Text(node, "type");
			if (string.Equals(type, "Dialog", StringComparison.OrdinalIgnoreCase))
			{
				return Line;
			}
			if (string.Equals(type, "Response", StringComparison.OrdinalIgnoreCase) || type == null)
			{
				return Reply;
			}
			switch (Text(node, "subtype"))
			{
				case "diceChallenge": return Dice;
				case "item": return Item;
				case "loot": return Gold;
				case "rewards": return Rewards;
				default: return Other;
			}
		}

		/// <summary>Whether a node is a reply of some kind (the player picks it), not a line.</summary>
		public static bool IsReply(JSONNode node)
		{
			return KindOf(node) != Line;
		}

		/// <summary>The kind of a line of a node, as the game's quests number them: a narrator's N, a line's D, a reply's R.</summary>
		public static string LineKind(JSONNode node, string field)
		{
			return field == "narrator" ? "N" : KindOf(node) == Line ? "D" : "R";
		}

		/// <summary>The English a text field shows (a plain text, a numbered line's "en"), or null; a text C# gives is null.</summary>
		public static string English(JSONNode node, string field)
		{
			JSONNode value = node != null && node.IsObject && node.HasKey(field) ? node[field] : null;
			return value == null ? null : value.IsString ? value.Value : value.IsObject && value.HasKey("en") ? value["en"].Value : null;
		}

		/// <summary>The C# hook a field is given by ({"hook": name}), or null.</summary>
		public static string Hook(JSONNode node, string field)
		{
			JSONNode value = node != null && node.IsObject && node.HasKey(field) ? node[field] : null;
			return value != null && value.IsObject && value.HasKey("hook") && value["hook"].IsString ? value["hook"].Value : null;
		}

		/// <summary>A node's actions of a field (onChoose, onEnter, onAfter) as a list, empty for none; null when it runs C# or something the list can't hold.</summary>
		public static List<JSONNode> Actions(JSONNode node, string field)
		{
			JSONNode value = node != null && node.IsObject && node.HasKey(field) ? node[field] : null;
			if (value == null)
			{
				return new List<JSONNode>();
			}
			if (!value.IsObject || value.HasKey("hook"))
			{
				return null;
			}
			return value.HasKey("do") && value["do"].IsArray ? value["do"].Children.Select(a => a.Clone()).ToList() : new List<JSONNode> { value.Clone() };
		}

		/// <summary>A field's value holding these actions ({"do": [...]}), or null for none.</summary>
		public static JSONNode ActionsValue(List<JSONNode> actions)
		{
			if (actions == null || actions.Count == 0)
			{
				return null;
			}
			JSONArray list = new JSONArray();
			foreach (JSONNode action in actions)
			{
				list.Add(action);
			}
			JSONObject value = new JSONObject();
			value["do"] = list;
			return value;
		}

		/// <summary>Whether a reply starts the quest's fight when taken (a setEncounters among its onChoose's actions).</summary>
		public static bool StartsFight(JSONNode node)
		{
			return Actions(node, "onChoose")?.Any(a => a.IsObject && a.HasKey("setEncounters")) ?? false;
		}

		/// <summary>The counters a node's onChoose changes: each counter's key, whether it is the guild's (kept for the whole run) or the quest's, and how (add or set) by how much.</summary>
		public static List<(string key, bool guild, bool set, int amount)> Counters(JSONNode node)
		{
			List<(string, bool, bool, int)> found = new List<(string, bool, bool, int)>();
			foreach (JSONNode action in Actions(node, "onChoose") ?? new List<JSONNode>())
			{
				foreach (string target in new[] { "questInt", "guildInt" })
				{
					if (action.IsObject && action.HasKey(target) && (action.HasKey("add") || action.HasKey("set")))
					{
						found.Add((action[target].Value, target == "guildInt", action.HasKey("set"), action.HasKey("set") ? action["set"].AsInt : action["add"].AsInt));
					}
				}
			}
			return found;
		}

		/// <summary>A counter change as an action ({"questInt"|"guildInt": key, "add"|"set": n}).</summary>
		public static JSONObject Counter(string key, bool guild, bool set, int amount)
		{
			JSONObject action = new JSONObject();
			action[guild ? "guildInt" : "questInt"] = key ?? "";
			action[set ? "set" : "add"] = amount;
			return action;
		}

		/// <summary>The recruits a node lists (how many it draws, the level they join at), or null for none or a listing that isn't {"draw", "level"}.</summary>
		public static (int draw, int level)? Recruits(JSONNode node)
		{
			JSONNode value = node != null && node.IsObject && node.HasKey("recruits") ? node["recruits"] : null;
			if (value == null || !value.IsObject)
			{
				return null;
			}
			int draw = value.HasKey("draw") && value["draw"].IsNumber ? value["draw"].AsInt : 1;
			int level = value.HasKey("level") && value["level"].IsNumber ? value["level"].AsInt : 1;
			return (draw, level);
		}

		/// <summary>The challenge a dice challenge asks for: true (any hero), a tag, or every tag or any of the tags listed; its tags and whether all are needed, or null for true (anyone).</summary>
		public static (List<string> tags, bool all)? Challenge(JSONNode node)
		{
			JSONNode challenge = node != null && node.IsObject && node.HasKey("challenge") ? node["challenge"] : null;
			JSONNode asks = challenge != null && challenge.IsObject && challenge.HasKey("requirements") ? challenge["requirements"] : null;
			if (asks == null || asks.IsBoolean)
			{
				return null;
			}
			if (asks.IsString)
			{
				return (new List<string> { asks.Value }, true);
			}
			if (asks.IsObject && asks.HasKey("any"))
			{
				return (asks["any"].Children.Select(t => t.Value).ToList(), false);
			}
			if (asks.IsObject && asks.HasKey("all"))
			{
				return (asks["all"].Children.Select(t => t.Value).ToList(), true);
			}
			return null;
		}

		/// <summary>A challenge's requirements from its tags (none: true, anyone; one: the tag; more: all or any of them).</summary>
		public static JSONNode Requirements(List<string> tags, bool all)
		{
			List<string> list = (tags ?? new List<string>()).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct().ToList();
			if (list.Count == 0)
			{
				return new JSONBool(true);
			}
			if (list.Count == 1)
			{
				return new JSONString(list[0]);
			}
			JSONArray array = new JSONArray();
			foreach (string tag in list)
			{
				array.Add(tag);
			}
			JSONObject value = new JSONObject();
			value[all ? "all" : "any"] = array;
			return value;
		}

		/// <summary>The condition a node shows by, when it is a dice challenge's result ("success" or "failure"), or null.</summary>
		public static string ResultOf(JSONNode node)
		{
			JSONNode condition = node != null && node.IsObject && node.HasKey("condition") ? node["condition"] : null;
			return condition != null && condition.IsObject && condition.HasKey("challenge") ? condition["challenge"].Value : null;
		}

		/// <summary>Every node of a dialog with its place, depth first, as the graph and the checks walk them.</summary>
		public static List<(NodePlace place, JSONNode node)> All(QuestDraft draft, string dialog)
		{
			return All(draft.Nodes(dialog), dialog);
		}

		/// <summary>Every node of a dialog's top nodes (a quest's, or a fight's dialog of the same shape) with its place, depth first.</summary>
		public static List<(NodePlace place, JSONNode node)> All(JSONArray top, string dialog)
		{
			List<(NodePlace, JSONNode)> found = new List<(NodePlace, JSONNode)>();
			if (top == null)
			{
				return found;
			}
			for (int i = 0; i < top.Count; i++)
			{
				Walk(new NodePlace(dialog, i), top[i], found);
			}
			return found;
		}

		/// <summary>The ids the nodes of a dialog have (what a jump names), in order.</summary>
		public static List<string> Ids(QuestDraft draft, string dialog)
		{
			return All(draft, dialog).Select(n => Text(n.node, "id")).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
		}

		/// <summary>An id for a node that has none (line or reply, then the first free number in its dialog).</summary>
		public static string FreeId(QuestDraft draft, string dialog, JSONNode node)
		{
			List<string> ids = Ids(draft, dialog);
			string stem = KindOf(node) == Line ? "line" : "reply";
			return Enumerable.Range(1, 9999).Select(n => stem + n).First(id => !ids.Contains(id));
		}

		/// <summary>A text field of a node, or null.</summary>
		public static string Text(JSONNode node, string key)
		{
			return node != null && node.IsObject && node.HasKey(key) && node[key].IsString ? node[key].Value : null;
		}

		private static void Walk(NodePlace place, JSONNode node, List<(NodePlace, JSONNode)> found)
		{
			found.Add((place, node));
			JSONArray next = QuestDraft.NextOf(node);
			if (next == null)
			{
				return;
			}
			for (int i = 0; i < next.Count; i++)
			{
				if (next[i].IsObject)
				{
					Walk(place.Child(i), next[i], found);
				}
			}
		}
	}
}
