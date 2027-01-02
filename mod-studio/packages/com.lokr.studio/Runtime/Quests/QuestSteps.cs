using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Quests
{
	/// <summary>One kind of step a quest's moment can hold, in a modder's words: its id, its name, whether a step is of it, a new step of it (as the game's quests most often have it) and the step in words.</summary>
	public sealed class QuestStepKind
	{
		/// <summary>Its id (the screen's editors are keyed by it).</summary>
		public string Id;

		/// <summary>Its name, as Add a step lists it.</summary>
		public Func<string> Name;

		/// <summary>Whether a step is of this kind.</summary>
		public Func<JSONNode, bool> Is;

		/// <summary>A new step of this kind for a quest.</summary>
		public Func<QuestDraft, JSONNode> Make;

		/// <summary>A step of this kind in words.</summary>
		public Func<QuestDraft, JSONNode, string> Words;

		/// <summary>A new step of this kind naming the first of what the quest's map and the mod offer (a piece, a picture), or null when Make is enough.</summary>
		public Func<QuestDraft, QuestStepNames, JSONNode> MakeOn;

		/// <summary>A new step of this kind, named from what the quest's map and the mod offer when it names something (names null: the mod's alone).</summary>
		public JSONNode Made(QuestDraft draft, QuestStepNames names)
		{
			return MakeOn != null ? MakeOn(draft, names ?? QuestStepNames.For(draft, null)) : Make?.Invoke(draft);
		}
	}

	/// <summary>The kinds of step the quest screen's What happens offers, each a step the game's quest JSON reads (JsonContext.Step): a dialog, rewards, the marker's state, the fight, a store of a loot table, a buff store, a comic, a wait, a shake, the next adventure, a C# step, counters, the map steps (the camera, scenery, a piece put on the map, an effect, a sound: QuestMapSteps) and an achievement; then any other map helper step and anything else, kept as the file has it. Wait, shake and comic are written in the game's map step forms ({"wait": 1}), their old helper forms still read.</summary>
	public static class QuestSteps
	{
		/// <summary>A step naming a map helper method (CinematicMapHelper) and its arguments.</summary>
		public static JSONObject Helper(string method, params object[] args)
		{
			JSONObject step = new JSONObject();
			step["helper"] = method;
			JSONArray list = new JSONArray();
			foreach (object arg in args)
			{
				switch (arg)
				{
					case string text:
						list.Add(text);
						break;
					case bool flag:
						list.Add(flag);
						break;
					case double number:
						list.Add(number);
						break;
					case float number:
						list.Add(number);
						break;
					case int number:
						list.Add(number);
						break;
				}
			}
			step["args"] = list;
			return step;
		}

		/// <summary>Whether a step is a map helper step of this method.</summary>
		public static bool IsHelper(JSONNode step, string method)
		{
			return Has(step, "helper") && step["helper"].Value == method;
		}

		/// <summary>A helper step's argument at a place, or null.</summary>
		public static JSONNode Arg(JSONNode step, int index)
		{
			return Has(step, "args") && step["args"].IsArray && index < step["args"].Count ? step["args"][index] : null;
		}

		/// <summary>The reward titles the game's quests show (their text keys).</summary>
		public static readonly string[] Titles = { "MAP_RESULT_TITLE_VICTORY", "MAP_RESULT_TITLE_LEAVE" };

		/// <summary>The buff stores the game has (ShowBuffStore's kinds).</summary>
		public static readonly string[] BuffStores = { "damage", "armor", "health" };

		/// <summary>The marker states the game's quests set (setNodeVisualState).</summary>
		public static readonly string[] MarkerStates = { "solved", "shown", "escaped", "default" };

		/// <summary>The kinds, in the order Add a step lists them; the last (Other) takes any step the others don't.</summary>
		public static readonly List<QuestStepKind> Kinds = new List<QuestStepKind>
		{
			new QuestStepKind
			{
				Id = "dialog",
				Name = () => StudioText.Get("quest.step.dialog"),
				Is = step => Has(step, "showDialog"),
				Make = draft =>
				{
					JSONObject step = new JSONObject();
					step["showDialog"] = draft.DialogKeys.FirstOrDefault() ?? "";
					return step;
				},
				Words = (draft, step) => StudioText.Get("quest.step.dialog.words", ("dialog", step["showDialog"].Value))
			},
			new QuestStepKind
			{
				Id = "rewards",
				Name = () => StudioText.Get("quest.step.rewards"),
				Is = step => Has(step, "showRewards"),
				Make = draft =>
				{
					JSONObject rewards = new JSONObject();
					rewards["title"] = Titles[0];
					rewards["results"] = draft.ResultNames.FirstOrDefault() ?? "success";
					JSONObject step = new JSONObject();
					step["showRewards"] = rewards;
					return step;
				},
				Words = (draft, step) => StudioText.Get("quest.step.rewards.words", ("results", Text(step["showRewards"], "results") ?? ""), ("title", TitleName(Text(step["showRewards"], "title"))))
			},
			new QuestStepKind
			{
				Id = "marker",
				Name = () => StudioText.Get("quest.step.marker"),
				Is = step => Has(step, "setNodeVisualState"),
				Make = draft =>
				{
					JSONObject step = new JSONObject();
					step["setNodeVisualState"] = "solved";
					return step;
				},
				Words = (draft, step) => StudioText.Get("quest.step.marker.words", ("state", step["setNodeVisualState"].Value))
			},
			new QuestStepKind
			{
				Id = "fight",
				Name = () => StudioText.Get("quest.step.fight"),
				Is = step => Has(step, "setEncounters"),
				Make = draft =>
				{
					JSONObject step = new JSONObject();
					step["setEncounters"] = "quest";
					return step;
				},
				Words = (draft, step) => step["setEncounters"].IsString ? StudioText.Get("quest.step.fight.words_quest", ("fights", StudioText.List(draft.Strings("encounters")))) : StudioText.Get("quest.step.fight.words_list", ("fights", StudioText.List(step["setEncounters"].Children.Select(e => e.Value).ToList())))
			},
			new QuestStepKind
			{
				Id = "store",
				Name = () => StudioText.Get("quest.step.store"),
				Is = step => IsHelper(step, "ShowStoreOfTable"),
				Make = draft => Helper("ShowStoreOfTable", "lowLoot", 10),
				Words = (draft, step) => (Arg(step, 1)?.AsInt ?? -1) < 0 ? StudioText.Get("quest.step.store.words_once", ("table", Arg(step, 0)?.Value ?? "")) : StudioText.Get("quest.step.store.words", ("table", Arg(step, 0)?.Value ?? ""), ("gold", Arg(step, 1).AsInt))
			},
			new QuestStepKind
			{
				Id = "buffStore",
				Name = () => StudioText.Get("quest.step.buff_store"),
				Is = step => IsHelper(step, "ShowBuffStore"),
				Make = draft => Helper("ShowBuffStore", BuffStores[0]),
				Words = (draft, step) => StudioText.Get("quest.step.buff_store.words", ("store", BuffStoreName(Arg(step, 0)?.Value)))
			},
			new QuestStepKind
			{
				Id = "comic",
				Name = () => StudioText.Get("quest.step.comic"),
				Is = step => QuestMapSteps.IsEither(step, "comic"),
				Make = draft => QuestMapSteps.Named("comic", ContentPickers.OwnComics(draft.ModRoot).FirstOrDefault() ?? ""),
				Words = (draft, step) => StudioText.Get("quest.step.comic.words", ("comic", QuestMapSteps.NameOf(step, "comic") ?? ""))
			},
			new QuestStepKind
			{
				Id = "wait",
				Name = () => StudioText.Get("quest.step.wait"),
				Is = step => QuestMapSteps.IsEither(step, "wait"),
				Make = draft => QuestMapSteps.Seconds("wait", 1),
				Words = (draft, step) => StudioText.Get("quest.step.wait.words", ("seconds", Seconds(QuestMapSteps.SecondsOf(step, "wait"))))
			},
			new QuestStepKind
			{
				Id = "shake",
				Name = () => StudioText.Get("quest.step.shake"),
				Is = step => QuestMapSteps.IsEither(step, "shake"),
				Make = draft => QuestMapSteps.Seconds("shake", 0.5),
				Words = (draft, step) => StudioText.Get("quest.step.shake.words", ("seconds", Seconds(QuestMapSteps.SecondsOf(step, "shake"))))
			},
			new QuestStepKind
			{
				Id = "nextAdventure",
				Name = () => StudioText.Get("quest.step.next_adventure"),
				Is = step => IsHelper(step, "GoToNextAdventure"),
				Make = draft => Helper("GoToNextAdventure"),
				Words = (draft, step) => StudioText.Get("quest.step.next_adventure.words")
			},
			new QuestStepKind
			{
				Id = "csharp",
				Name = () => StudioText.Get("quest.step.csharp"),
				Is = step => Has(step, "instant") || Has(step, "hook"),
				Make = draft =>
				{
					JSONObject step = new JSONObject();
					step["instant"] = "";
					return step;
				},
				Words = (draft, step) => Has(step, "instant") ? StudioText.Get("quest.step.csharp.words_instant", ("hook", step["instant"].Value)) : StudioText.Get("quest.step.csharp.words_hook", ("hook", step["hook"].Value))
			},
			new QuestStepKind
			{
				Id = "counters",
				Name = () => StudioText.Get("quest.step.counters"),
				Is = step => QuestMapSteps.GameKind(step) == "do",
				Make = draft =>
				{
					JSONObject step = new JSONObject();
					JSONArray actions = new JSONArray();
					actions.Add(QuestLines.Counter("solved", false, true, 1));
					step["do"] = actions;
					return step;
				},
				Words = (draft, step) => StudioText.Get("quest.step.counters.words", ("actions", ActionsWords(step)))
			},
			new QuestStepKind
			{
				Id = "camera",
				Name = () => StudioText.Get("quest.step.camera"),
				Is = step => QuestMapSteps.GameKind(step) == "camera",
				Make = draft => QuestMapSteps.Camera(null, new JSONString("in"), null),
				Words = (draft, step) => QuestMapSteps.CameraWords(step)
			},
			new QuestStepKind
			{
				Id = "scenery",
				Name = () => StudioText.Get("quest.step.scenery"),
				Is = step => QuestMapSteps.GameKind(step) == "scenery",
				Make = draft => QuestMapSteps.Scenery("", "show", null),
				MakeOn = (draft, names) => QuestMapSteps.Scenery(names.SceneryIds.FirstOrDefault() ?? "", "show", null),
				Words = (draft, step) => QuestMapSteps.SceneryWords(step)
			},
			new QuestStepKind
			{
				Id = "spawn",
				Name = () => StudioText.Get("quest.step.spawn"),
				Is = step => QuestMapSteps.GameKind(step) == "spawn",
				Make = draft => QuestMapSteps.Spawn("", null, null, null),
				MakeOn = (draft, names) => QuestMapSteps.Spawn(names.SpawnablePieces.FirstOrDefault() ?? names.Pictures.FirstOrDefault() ?? "", null, null, null),
				Words = (draft, step) => QuestMapSteps.SpawnWords(step)
			},
			new QuestStepKind
			{
				Id = "effect",
				Name = () => StudioText.Get("quest.step.effect"),
				Is = step => QuestMapSteps.GameKind(step) == "effect",
				Make = draft => QuestMapSteps.Effect("", null, null),
				Words = (draft, step) => QuestMapSteps.EffectWords(step)
			},
			new QuestStepKind
			{
				Id = "sound",
				Name = () => StudioText.Get("quest.step.sound"),
				Is = step => QuestMapSteps.GameKind(step) == "sound",
				Make = draft => QuestMapSteps.Named("sound", Sounds.ModSoundGroups.In(draft.ModRoot).Select(g => g.Name).FirstOrDefault() ?? ""),
				Words = (draft, step) => StudioText.Get("quest.step.sound.words", ("sound", QuestMapSteps.NameOf(step, "sound") ?? ""))
			},
			new QuestStepKind
			{
				Id = "achievement",
				Name = () => StudioText.Get("quest.step.achievement"),
				Is = step => IsHelper(step, QuestMapSteps.AchievementHelper),
				Make = draft => QuestMapSteps.Achievement(ContentPickers.OwnAchievements(draft.ModRoot).FirstOrDefault() ?? "", 1),
				Words = (draft, step) => QuestMapSteps.AchievementWords(step)
			},
			new QuestStepKind
			{
				Id = "helper",
				Name = () => StudioText.Get("quest.step.helper"),
				Is = step => Has(step, "helper"),
				Make = null,
				Words = (draft, step) => StudioText.Get("quest.step.helper.words", ("helper", step["helper"].Value), ("args", Has(step, "args") ? step["args"].ToString() : "[]"))
			},
			new QuestStepKind
			{
				Id = "other",
				Name = () => StudioText.Get("quest.step.other"),
				Is = step => true,
				Make = null,
				Words = (draft, step) => StudioText.Get("quest.step.other.words", ("json", CharacterJson.Missing(step) ? "" : step.ToString()))
			}
		};

		/// <summary>The kind a step is (the first that takes it).</summary>
		public static QuestStepKind KindOf(JSONNode step)
		{
			return Kinds.First(k => k.Is(step));
		}

		/// <summary>A kind by its id, or null.</summary>
		public static QuestStepKind Kind(string id)
		{
			return Kinds.FirstOrDefault(k => k.Id == id);
		}

		/// <summary>The kinds Add a step offers (those that make a step).</summary>
		public static IEnumerable<QuestStepKind> Offered => Kinds.Where(k => k.Make != null);

		/// <summary>A step in words, never throwing (a step the words can't read said as its JSON).</summary>
		public static string Words(QuestDraft draft, JSONNode step)
		{
			try
			{
				return KindOf(step).Words(draft, step);
			}
			catch (Exception exception) when (exception is InvalidCastException || exception is NullReferenceException || exception is FormatException)
			{
				return StudioText.Get("quest.step.other.words", ("json", step?.ToString() ?? ""));
			}
		}

		/// <summary>A moment's name in words.</summary>
		public static string MomentName(string moment)
		{
			switch (moment)
			{
				case "onReach": return StudioText.Get("quest.moment.reach");
				case "onWinCombat": return StudioText.Get("quest.moment.win");
				case "onLeaveCombat": return StudioText.Get("quest.moment.leave");
				case "onLoseCombat": return StudioText.Get("quest.moment.lose");
				default: return moment;
			}
		}

		/// <summary>A reward title's name in words (the game's two, else its key).</summary>
		public static string TitleName(string title)
		{
			switch (title)
			{
				case "MAP_RESULT_TITLE_VICTORY": return StudioText.Get("quest.title.victory");
				case "MAP_RESULT_TITLE_LEAVE": return StudioText.Get("quest.title.leave");
				default: return title ?? "";
			}
		}

		/// <summary>A buff store's name in words.</summary>
		public static string BuffStoreName(string kind)
		{
			switch (kind)
			{
				case "damage": return StudioText.Get("quest.buff_store.damage");
				case "armor": return StudioText.Get("quest.buff_store.armor");
				case "health": return StudioText.Get("quest.buff_store.health");
				default: return kind ?? "";
			}
		}

		/// <summary>A do step's or a reply's actions in words.</summary>
		public static string ActionsWords(JSONNode step)
		{
			List<string> said = new List<string>();
			foreach (JSONNode action in Has(step, "do") && step["do"].IsArray ? step["do"].Children : Enumerable.Empty<JSONNode>())
			{
				said.Add(ActionWords(action));
			}
			return StudioText.List(said);
		}

		/// <summary>One action in words.</summary>
		public static string ActionWords(JSONNode action)
		{
			foreach (string target in new[] { "questInt", "guildInt" })
			{
				if (Has(action, target))
				{
					string key = action[target].Value;
					bool guild = target == "guildInt";
					if (Has(action, "set"))
					{
						return guild ? StudioText.Get("quest.action.guild_set", ("counter", key), ("amount", action["set"].AsInt)) : StudioText.Get("quest.action.quest_set", ("counter", key), ("amount", action["set"].AsInt));
					}
					if (Has(action, "add"))
					{
						return guild ? StudioText.Get("quest.action.guild_add", ("counter", key), ("amount", action["add"].AsInt)) : StudioText.Get("quest.action.quest_add", ("counter", key), ("amount", action["add"].AsInt));
					}
				}
			}
			if (Has(action, "setEncounters"))
			{
				return StudioText.Get("quest.action.fight");
			}
			return action?.ToString() ?? "";
		}

		private static string Seconds(double? value)
		{
			return value.HasValue ? value.Value.ToString("0.##", CultureInfo.InvariantCulture) : "?";
		}

		private static string Text(JSONNode node, string key)
		{
			return Has(node, key) && node[key].IsString ? node[key].Value : null;
		}

		private static bool Has(JSONNode node, string key)
		{
			return node != null && node.IsObject && node.HasKey(key);
		}
	}
}
