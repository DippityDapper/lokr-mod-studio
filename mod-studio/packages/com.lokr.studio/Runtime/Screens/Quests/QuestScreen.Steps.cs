using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The quest screen's Rewards and What happens sections: its reward lists, each reward in words with its amount (a number or one of the game's tiers), who it goes to and what it gives, one added of a kind or taken out; and each moment's steps in words (reached, after a won fight, after leaving the fight, after a lost fight), each with its own editor by kind (StepEditors, which K7 extends with the map steps), moved, taken out, one added of a kind (QuestSteps.Kinds).</summary>
	public sealed partial class QuestScreen
	{
		/// <summary>What a step's editor is given: the screen, the card to lay out in, the moment and the step's place in it, and the step.</summary>
		public sealed class StepContext
		{
			public QuestScreen Screen;

			public Transform Card;

			public string Moment;

			public int Index;

			public JSONNode Step;

			/// <summary>Sets the step (the screen laid out again).</summary>
			public void Set(JSONNode step)
			{
				Screen.pickedMoment = Moment;
				Screen.pickedIndex = Index;
				if (Screen.draft.SetStep(Moment, Index, step))
				{
					StudioEvents.Raise("quest.step_changed", ("kind", QuestSteps.KindOf(step).Id), ("part", "editor"));
				}
				Screen.FillBody();
			}
		}

		/// <summary>The editors of the step kinds by their id (QuestSteps.Kinds); a kind without one shows only its words.</summary>
		public static readonly Dictionary<string, Action<StepContext>> StepEditors = new Dictionary<string, Action<StepContext>>(StringComparer.Ordinal)
		{
			["dialog"] = c => Chips(c, c.Screen.draft.DialogKeys, c.Step["showDialog"].Value, key => Made("showDialog", new JSONString(key))),
			["rewards"] = c =>
			{
				JSONNode shown = c.Step["showRewards"];
				string results = shown.IsObject && shown.HasKey("results") ? shown["results"].Value : null;
				string titleKey = shown.IsObject && shown.HasKey("title") ? shown["title"].Value : null;
				Chips(c, c.Screen.draft.ResultNames, results, name =>
				{
					JSONObject rewards = shown.IsObject ? (JSONObject)shown.Clone() : new JSONObject();
					rewards["results"] = name;
					return Made("showRewards", rewards);
				});
				FlowLayout titles = WordsUi.Chips(c.Card, "Titles");
				foreach (string title in QuestSteps.Titles)
				{
					string picked = title;
					WordsUi.Choice(titles.transform, QuestSteps.TitleName(title), title == titleKey, () =>
					{
						JSONObject rewards = shown.IsObject ? (JSONObject)shown.Clone() : new JSONObject();
						rewards["title"] = picked;
						c.Set(Made("showRewards", rewards));
					}).name = "Title " + title;
				}
			},
			["marker"] = MarkerEditor,
			["fight"] = c =>
			{
				FlowLayout chips = WordsUi.Chips(c.Card, "Fight choices");
				bool own = c.Step["setEncounters"].IsString;
				WordsUi.Choice(chips.transform, StudioText.Get("quest.step.fight.own"), own, () => c.Set(Made("setEncounters", new JSONString("quest")))).name = "The quest's own fights";
				TMP_InputField list = Ui.TextField(c.Card, StudioText.Get("quest.step.fight.list_hint"), own ? "" : string.Join(", ", c.Step["setEncounters"].Children.Select(e => e.Value)), null);
				list.name = "Fight list";
				list.onEndEdit.AddListener(typed =>
				{
					List<string> ids = (typed ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
					if (ids.Count == 0)
					{
						return;
					}
					JSONArray array = new JSONArray();
					foreach (string id in ids)
					{
						array.Add(id);
					}
					c.Set(Made("setEncounters", array));
				});
			},
			["store"] = StoreEditor,
			["buffStore"] = c => Chips(c, QuestSteps.BuffStores, QuestSteps.Arg(c.Step, 0)?.Value, kind => QuestSteps.Helper("ShowBuffStore", kind), QuestSteps.BuffStoreName),
			["comic"] = ComicEditor,
			["wait"] = c => SecondsEditor(c, "wait"),
			["shake"] = c => SecondsEditor(c, "shake"),
			["camera"] = CameraEditor,
			["scenery"] = SceneryEditor,
			["spawn"] = SpawnEditor,
			["effect"] = EffectEditor,
			["sound"] = SoundEditor,
			["achievement"] = AchievementEditor,
			["csharp"] = c =>
			{
				bool instant = c.Step.HasKey("instant");
				TMP_InputField hook = Ui.TextField(c.Card, StudioText.Get("quest.step.csharp.hint"), instant ? c.Step["instant"].Value : c.Step["hook"].Value, null);
				hook.name = "C# step";
				hook.onEndEdit.AddListener(typed => c.Set(Made(instant ? "instant" : "hook", new JSONString((typed ?? "").Trim()))));
				WordsUi.Note(c.Card, instant ? StudioText.Get("quest.step.csharp.note_instant") : StudioText.Get("quest.step.csharp.note_hook"));
				WorkbenchUi.Small(Buttons(c.Card, "C# buttons"), StudioText.Get("quest.advanced.csharp"), c.Screen.OpenCSharp, ButtonKind.Plain, 200f, 38f).name = "The mod's C#";
			}
		};

		private void RewardsSection()
		{
			VerticalLayoutGroup head = WordsUi.Card(body, "Rewards");
			UiAnchors.Register("quest.rewards", head);
			WordsUi.Heading(head.transform, StudioText.Get("quest.rewards.heading"));
			WordsUi.Note(head.transform, StudioText.Get("quest.rewards.note"));
			UiAnchors.Register("quest.add_list", WorkbenchUi.Small(Buttons(head.transform, "Reward list buttons"), StudioText.Get("quest.rewards.add_list"), () =>
			{
				string made = draft.AddResults();
				Say(StudioText.Get("quest.said.list", ("list", made)));
				FillBody();
			}, ButtonKind.Plain, 190f, 40f)).name = "Add a reward list";
			foreach (string name in draft.ResultNames)
			{
				RewardList(name);
			}
		}

		private void RewardList(string name)
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Reward list " + name);
			HorizontalLayoutGroup top = Ui.Row(card.transform, 10f, null, "List heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = WordsUi.Heading(top.transform, StudioText.Get("quest.rewards.list", ("list", name)));
			heading.richText = false;
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(top.transform, StudioText.Get("quest.take_out"), () =>
			{
				draft.RemoveResults(name);
				FillBody();
			}, ButtonKind.Plain, 120f, 38f).name = "Take out list " + name;
			JSONArray rewards = draft.Rewards(name);
			if (rewards == null)
			{
				string hook = draft.Field("results")[name].IsObject && draft.Field("results")[name].HasKey("hook") ? draft.Field("results")[name]["hook"].Value : null;
				WordsUi.Note(card.transform, hook != null ? StudioText.Get("quest.rewards.by_csharp", ("hook", hook)) : StudioText.Get("quest.rewards.unread")).name = "Rewards by C#";
				return;
			}
			if (rewards.Count == 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("quest.rewards.empty")).name = "No rewards";
			}
			for (int i = 0; i < rewards.Count; i++)
			{
				Reward(card.transform, name, i, rewards[i]);
			}
			WordsUi.Note(card.transform, StudioText.Get("quest.rewards.add"));
			FlowLayout adds = WordsUi.Chips(card.transform, "Add a reward");
			foreach (string kind in QuestRewards.Kinds)
			{
				string adding = kind;
				ThemedButton add = WorkbenchUi.Small(adds.transform, QuestRewards.KindName(kind), () => AddReward(name, adding), ButtonKind.Plain, 150f, 38f);
				add.name = "Add reward " + kind;
				if (kind == QuestRewards.Gold)
				{
					UiAnchors.Register("quest.add_gold", add);
				}
			}
		}

		/// <summary>Adds a reward of a kind (QuestRewards.Kinds) to a list and says so; whether it was added.</summary>
		public bool AddReward(string list, string kind)
		{
			JSONObject reward = QuestRewards.Make(kind);
			if (reward == null || !draft.AddReward(list, reward))
			{
				return false;
			}
			Say(StudioText.Get("quest.said.reward", ("reward", QuestRewards.Words(reward))));
			StudioEvents.Raise("quest.reward_added", ("kind", kind));
			FillBody();
			return true;
		}

		private void Reward(Transform parent, string list, int index, JSONNode reward)
		{
			VerticalLayoutGroup box = WordsUi.Card(parent, "Reward " + index);
			HorizontalLayoutGroup row = Ui.Row(box.transform, 10f, null, "Reward row");
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(QuestRewards.Words(reward)), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			words.richText = false;
			words.name = "Reward words";
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
			{
				draft.SetReward(list, index, null);
				FillBody();
			}, ButtonKind.Plain, 120f, 38f).name = "Take out reward " + index;
			string kind = QuestRewards.KindOf(reward);
			Action<JSONNode> set = changed =>
			{
				draft.SetReward(list, index, changed);
				FillBody();
			};
			if (kind == QuestRewards.Item)
			{
				TMP_InputField item = Ui.TextField(box.transform, StudioText.Get("quest.reward.item_hint"), reward.HasKey("itemId") ? reward["itemId"].Value : "", null);
				item.name = "Reward item";
				WorkbenchUi.Small(Buttons(box.transform, "Reward item buttons"), StudioText.Get("quest.reward.pick_item"), () => ContentPickers.Item(app, draft.ModRoot, picked =>
				{
					if (picked != null)
					{
						JSONObject copy = (JSONObject)reward.Clone();
						copy["itemId"] = picked;
						set(copy);
					}
				}), ButtonKind.Plain, 190f, 38f).name = "Pick the item";
				item.onEndEdit.AddListener(typed =>
				{
					JSONObject copy = (JSONObject)reward.Clone();
					copy["itemId"] = (typed ?? "").Trim();
					set(copy);
				});
			}
			if (kind == QuestRewards.Loot)
			{
				TMP_InputField table = Ui.TextField(box.transform, StudioText.Get("quest.reward.loot_hint"), QuestRewards.LootTable(reward) ?? "", null);
				table.name = "Reward table";
				WorkbenchUi.Small(Buttons(box.transform, "Reward table buttons"), StudioText.Get("quest.reward.pick_table"), () => ContentPickers.LootTable(app, draft.ModRoot, picked =>
				{
					if (picked != null)
					{
						set(QuestRewards.WithTable(reward, picked));
					}
				}), ButtonKind.Plain, 220f, 38f).name = "Pick the loot table";
				table.onEndEdit.AddListener(typed => set(QuestRewards.WithTable(reward, (typed ?? "").Trim())));
			}
			if (kind == QuestRewards.Buff)
			{
				TMP_InputField buff = Ui.TextField(box.transform, StudioText.Get("quest.reward.buff_hint"), reward.HasKey("archetype") ? reward["archetype"].Value : "", null);
				buff.name = "Reward buff";
				buff.onEndEdit.AddListener(typed =>
				{
					JSONObject copy = (JSONObject)reward.Clone();
					if (string.IsNullOrWhiteSpace(typed))
					{
						copy.Remove("archetype");
					}
					else
					{
						copy["archetype"] = typed.Trim();
					}
					set(copy);
				});
				Amount(box.transform, reward, "duration", QuestRewards.TierGroup(kind), set);
			}
			if (reward.HasKey("amount") || kind == QuestRewards.Gold || kind == QuestRewards.Xp || kind == QuestRewards.Star || kind == QuestRewards.Heal || kind == QuestRewards.Damage)
			{
				Amount(box.transform, reward, "amount", QuestRewards.TierGroup(kind), set);
			}
			if (reward.HasKey("targets"))
			{
				FlowLayout targets = WordsUi.Chips(box.transform, "Targets");
				bool party = reward["targets"].IsObject && reward["targets"].HasKey("party");
				WordsUi.Choice(targets.transform, StudioText.Get("quest.targets.party"), party, () =>
				{
					JSONObject copy = (JSONObject)reward.Clone();
					copy["targets"] = QuestRewards.Party();
					set(copy);
				}).name = "Targets party";
				int random = reward["targets"].IsObject && reward["targets"].HasKey("randomHeroes") ? reward["targets"]["randomHeroes"].AsInt : 0;
				foreach (int count in new[] { 1, 2 })
				{
					int chosen = count;
					WordsUi.Choice(targets.transform, StudioText.Plural("quest.targets.random", count), random == count, () =>
					{
						JSONObject copy = (JSONObject)reward.Clone();
						copy["targets"] = QuestRewards.Random(chosen);
						set(copy);
					}).name = "Targets random " + count;
				}
			}
		}

		private void Amount(Transform parent, JSONNode reward, string field, string group, Action<JSONNode> set)
		{
			JSONNode amount = reward.HasKey(field) ? reward[field] : null;
			HorizontalLayoutGroup row = Ui.Row(parent, 12f, null, "Amount " + field);
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			bool steps = field == "duration";
			string label = steps ? StudioText.Get("quest.reward.steps") : StudioText.Get("quest.reward.amount");
			Ui.Text(row.transform, label, WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			double number = amount != null && amount.IsNumber ? amount.AsDouble : 0;
			WordsUi.Stepper(row.transform, amount != null && amount.IsNumber ? number.ToString("0.##", CultureInfo.InvariantCulture) : "–", step =>
			{
				JSONObject copy = (JSONObject)reward.Clone();
				copy[field] = new JSONNumber(number + step);
				set(copy);
			}).name = "Amount number " + field;
			List<string> tiers = QuestRewards.TiersOf(group);
			if (tiers.Count == 0)
			{
				return;
			}
			FlowLayout chips = WordsUi.Chips(parent, "Tiers " + field);
			string tierNow = amount != null && amount.IsObject && amount.HasKey("config") ? amount["config"].Value : null;
			foreach (string tier in tiers)
			{
				string picked = tier;
				ThemedButton chip = WordsUi.Choice(chips.transform, QuestRewards.TierName(tier.Substring(tier.LastIndexOf('.') + 1)), tier == tierNow, () =>
				{
					JSONObject copy = (JSONObject)reward.Clone();
					copy[field] = QuestRewards.Tier(picked);
					set(copy);
				});
				chip.name = "Tier " + tier;
				Ui.Tooltip(chip, QuestRewards.TierTip(tier));
			}
		}

		private void StepsSection()
		{
			VerticalLayoutGroup head = WordsUi.Card(body, "What happens");
			UiAnchors.Register("quest.steps", head);
			WordsUi.Heading(head.transform, StudioText.Get("quest.steps.heading"));
			WordsUi.Note(head.transform, StudioText.Get("quest.steps.note"));
			foreach (string moment in QuestDraft.Moments)
			{
				Moment(moment);
			}
		}

		private void Moment(string moment)
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Moment " + moment);
			if (moment == "onReach")
			{
				UiAnchors.Register("quest.moment.reach", card);
			}
			WordsUi.Heading(card.transform, QuestSteps.MomentName(moment));
			JSONArray steps = draft.Steps(moment);
			if (steps.Count == 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("quest.steps.none")).name = "No steps";
			}
			for (int i = 0; i < steps.Count; i++)
			{
				Step(card.transform, moment, i, steps[i]);
			}
			WordsUi.Note(card.transform, StudioText.Get("quest.steps.add"));
			FlowLayout adds = WordsUi.Chips(card.transform, "Add a step");
			foreach (QuestStepKind kind in QuestSteps.Offered)
			{
				QuestStepKind adding = kind;
				ThemedButton add = WorkbenchUi.Small(adds.transform, kind.Name(), () => AddStep(moment, adding.Id), ButtonKind.Plain, 150f, 38f);
				add.name = "Add step " + kind.Id;
				if (moment == "onReach" && kind.Id == "dialog")
				{
					UiAnchors.Register("quest.add_dialog_step", add);
				}
				if (moment == "onReach" && kind.Id == "rewards")
				{
					UiAnchors.Register("quest.add_rewards_step", add);
				}
				if (moment == "onReach" && kind.Id == "camera")
				{
					UiAnchors.Register("quest.add_camera_step", add);
				}
				if (moment == "onReach" && kind.Id == "spawn")
				{
					UiAnchors.Register("quest.add_spawn_step", add);
				}
				if (moment == "onWinCombat" && kind.Id == "scenery")
				{
					UiAnchors.Register("quest.add_scenery_step", add);
				}
			}
		}

		/// <summary>Adds a step of a kind (QuestSteps.Kinds' id) at the end of a moment and says so; whether it was added.</summary>
		public bool AddStep(string moment, string kind)
		{
			QuestStepKind found = QuestSteps.Kind(kind);
			JSONNode step = found?.Made(draft, StepNames);
			if (step == null || !draft.AddStep(moment, step))
			{
				return false;
			}
			pickedMoment = moment;
			pickedIndex = draft.Steps(moment).Count - 1;
			Say(StudioText.Get("quest.said.step", ("step", QuestSteps.Words(draft, step)), ("moment", QuestSteps.MomentName(moment))));
			StudioEvents.Raise("quest.step_added", ("kind", kind), ("moment", moment));
			FillBody();
			return true;
		}

		private void Step(Transform parent, string moment, int index, JSONNode step)
		{
			VerticalLayoutGroup box = WordsUi.Card(parent, "Step " + index);
			bool picked = pickedMoment == moment && pickedIndex == index;
			Ui.Picked(box.GetComponent<Image>(), picked);
			HorizontalLayoutGroup row = Ui.Row(box.transform, 10f, null, "Step row");
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("quest.steps.numbered", ("number", index + 1), ("step", StudioText.Sentence(QuestSteps.Words(draft, step)))), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			words.richText = false;
			words.name = "Step words";
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			words.raycastTarget = true;
			words.gameObject.AddComponent<Button>().onClick.AddListener(() => PickStep(moment, index));
			WorkbenchUi.Small(row.transform, StudioText.Get("quest.node.up"), () =>
			{
				draft.MoveStep(moment, index, -1);
				FillBody();
			}, ButtonKind.Plain, 90f, 38f).name = "Step up " + index;
			WorkbenchUi.Small(row.transform, StudioText.Get("quest.node.down"), () =>
			{
				draft.MoveStep(moment, index, 1);
				FillBody();
			}, ButtonKind.Plain, 90f, 38f).name = "Step down " + index;
			WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
			{
				draft.SetStep(moment, index, null);
				FillBody();
			}, ButtonKind.Plain, 120f, 38f).name = "Take out step " + index;
			QuestStepKind kind = QuestSteps.KindOf(step);
			if (StepEditors.TryGetValue(kind.Id, out Action<StepContext> edit))
			{
				try
				{
					edit(new StepContext { Screen = this, Card = box.transform, Moment = moment, Index = index, Step = step });
				}
				catch (Exception exception) when (exception is InvalidCastException || exception is NullReferenceException)
				{
					Debug.LogWarning("STUDIO_QUEST a " + kind.Id + " step couldn't be laid out: " + exception.Message);
				}
			}
			StepFoot(box.transform, moment, index, step, picked);
		}

		private static JSONObject Made(string key, JSONNode value)
		{
			JSONObject made = new JSONObject();
			made[key] = value;
			return made;
		}

		private static void Chips(StepContext context, IEnumerable<string> choices, string now, Func<string, JSONNode> make, Func<string, string> words = null)
		{
			FlowLayout chips = WordsUi.Chips(context.Card, "Step choices");
			foreach (string choice in choices)
			{
				string picked = choice;
				ThemedButton chip = WordsUi.Choice(chips.transform, words == null ? choice : words(choice), choice == now, () => context.Set(make(picked)));
				chip.name = "Choice " + choice;
				chip.label.richText = false;
			}
		}

		private static void Number(StepContext context, string label, int value, int by, int least, Func<int, JSONNode> make)
		{
			HorizontalLayoutGroup row = Ui.Row(context.Card, 12f, null, "Number row");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Ui.Text(row.transform, label, WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			WordsUi.Stepper(row.transform, value.ToString(CultureInfo.InvariantCulture), step => context.Set(make(Math.Max(least, value + step * by)))).name = "Step number";
		}
	}
}
