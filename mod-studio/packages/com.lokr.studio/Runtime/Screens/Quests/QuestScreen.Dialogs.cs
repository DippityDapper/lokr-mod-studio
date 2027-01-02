using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Adventures;
using Lokr.Studio.Quests;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The quest screen's Dialogs section: the quest's dialogs (picked by chips, one added or taken out), the dialog picked as a graph of its lines and replies (QuestGraphLayout: a node's next nodes in the column to its right, jumps dashed), and the node picked in words: a line's speaker, picture (the game's, the modder's own still or animated, or none), text and map text in the language written in (English in the quest, others by the keys the game names them by); a reply's kind and what it needs (the tags a dice challenge asks for, an item, gold), the rewards it gives, whether it starts the quest's fight, the recruits it lists, where it jumps and the counters it changes; adding a line or reply after it, moving it and taking it out.</summary>
	public sealed partial class QuestScreen
	{
		/// <summary>The most a dialog's graph takes of the section's height, in canvas units (it scrolls inside beyond).</summary>
		public const float MostGraphHeight = 460f;

		private string dialog;

		private NodePlace picked;

		private readonly Dictionary<string, TextMeshProUGUI> boxTexts = new Dictionary<string, TextMeshProUGUI>(StringComparer.Ordinal);

		/// <summary>The dialog shown (its key), or null when the quest has none.</summary>
		public string DialogShown => dialog != null && draft.Dialog(dialog) != null ? dialog : draft.DialogKeys.FirstOrDefault();

		/// <summary>The node picked in the graph, or null.</summary>
		public NodePlace Picked => picked != null && draft.Node(picked) != null ? picked : null;

		/// <summary>Picks a node of the graph (its card shown under it).</summary>
		public void Pick(NodePlace place)
		{
			picked = place;
			if (place != null)
			{
				dialog = place.Dialog;
			}
			FillBody();
		}

		/// <summary>Shows a dialog of the quest.</summary>
		public void ShowDialog(string key)
		{
			dialog = key;
			picked = null;
			FillBody();
		}

		private void DialogsSection()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Dialogs");
			UiAnchors.Register("quest.dialogs", card);
			HorizontalLayoutGroup head = Ui.Row(card.transform, 10f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = WordsUi.Heading(head.transform, StudioText.Get("quest.dialogs.heading"));
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			WritingSwitch.Build(head.transform, app, draft.ModRoot, 38f, 220f);
			WritingFollower.On(card.gameObject, FillBody);
			WordsUi.Note(card.transform, StudioText.Get("quest.dialogs.note"));
			string shown = DialogShown;
			FlowLayout dialogs = WordsUi.Chips(card.transform, "Dialog chips");
			foreach (string key in draft.DialogKeys)
			{
				string pick = key;
				WordsUi.Choice(dialogs.transform, key, key == shown, () => ShowDialog(pick)).name = "Dialog " + key;
			}
			UiAnchors.Register("quest.add_dialog", WorkbenchUi.Small(dialogs.transform, StudioText.Get("quest.dialogs.add"), () => AddDialog(), ButtonKind.Plain, 170f, 40f)).name = "Add a dialog";
			if (shown == null)
			{
				WordsUi.Note(card.transform, StudioText.Get("quest.dialogs.none")).name = "No dialogs";
				return;
			}
			List<(NodePlace place, JSONNode node)> nodes = QuestLines.All(draft, shown);
			bool shownByStep = QuestDraft.Moments.Any(m => draft.Steps(m).Children.Any(s => s.IsObject && s.HasKey("showDialog") && s["showDialog"].Value == shown));
			WordsUi.Note(card.transform, shownByStep ? StudioText.Get("quest.dialogs.shown_by", ("dialog", shown)) : StudioText.Get("quest.dialogs.not_shown", ("dialog", shown))).name = "Shown by";
			if (nodes.Count == 0)
			{
				WorkbenchUi.Small(Buttons(card.transform, "First line"), StudioText.Get("quest.dialogs.first_line"), () => AddNode(shown, null, QuestLines.Line), ButtonKind.Primary, 200f, 40f).name = "Add a first line";
			}
			else
			{
				Graph(card.transform, shown, nodes);
			}
			FlowLayout dialogButtons = WordsUi.Chips(card.transform, "Dialog buttons");
			WorkbenchUi.Small(dialogButtons.transform, StudioText.Get("quest.dialogs.remove"), () =>
			{
				draft.RemoveDialog(shown);
				Say(StudioText.Get("quest.said.dialog_gone", ("dialog", shown)));
				ShowDialog(null);
			}, ButtonKind.Plain, 200f, 40f).name = "Take out this dialog";
			NodeCard(Picked ?? (nodes.Count > 0 ? nodes[0].place : null));
		}

		/// <summary>Adds a dialog with its first line, shown by the quest's arrival (onReach) when nothing shows a dialog there yet, and says so; its key.</summary>
		public string AddDialog()
		{
			string key = draft.AddDialog();
			NodePlace first = draft.AddNode(key, null, QuestLines.Line);
			if (!draft.Steps("onReach").Children.Any(s => s.IsObject && s.HasKey("showDialog")))
			{
				JSONObject step = new JSONObject();
				step["showDialog"] = key;
				draft.AddStep("onReach", step, 0);
			}
			Say(StudioText.Get("quest.said.dialog", ("dialog", key)));
			StudioEvents.Raise("quest.dialog_added", ("dialog", key));
			dialog = key;
			picked = first;
			FillBody();
			return key;
		}

		/// <summary>Adds a node of a kind after a node (under: null, at the end of the dialog's top nodes), picks it and says so; its place, or null.</summary>
		public NodePlace AddNode(string key, NodePlace under, string kind)
		{
			NodePlace made = draft.AddNode(key, under, kind);
			if (made != null)
			{
				Say(StudioText.Get("quest.said.node", ("kind", KindName(kind))));
				StudioEvents.Raise("quest.node_added", ("kind", kind));
				picked = made;
				dialog = key;
				FillBody();
			}
			return made;
		}

		/// <summary>A node kind's name in words.</summary>
		public static string KindName(string kind)
		{
			switch (kind)
			{
				case QuestLines.Line: return StudioText.Get("quest.kind.line");
				case QuestLines.Reply: return StudioText.Get("quest.kind.reply");
				case QuestLines.Dice: return StudioText.Get("quest.kind.dice");
				case QuestLines.Item: return StudioText.Get("quest.kind.item");
				case QuestLines.Gold: return StudioText.Get("quest.kind.gold");
				case QuestLines.Rewards: return StudioText.Get("quest.kind.rewards");
				default: return StudioText.Get("quest.kind.other");
			}
		}

		private void Graph(Transform parent, string key, List<(NodePlace place, JSONNode node)> nodes)
		{
			boxTexts.Clear();
			UiAnchors.Register("quest.graph", DialogGraphView.Draw(parent, QuestGraphLayout.Of(draft, key), nodes, Picked ?? nodes[0].place, Pick, BoxTitle, BoxText, boxTexts, MostGraphHeight));
		}

		/// <summary>What heads a node's box: its kind, then what it is shown by or needs, and whether it jumps or starts the fight.</summary>
		public string BoxTitle(JSONNode node)
		{
			string kind = QuestLines.KindOf(node);
			List<string> parts = new List<string> { KindName(kind) };
			string result = QuestLines.ResultOf(node);
			if (result != null)
			{
				parts.Add(result == "success" ? StudioText.Get("quest.node.on_success") : StudioText.Get("quest.node.on_failure"));
			}
			if (kind == QuestLines.Item)
			{
				parts.Add(QuestLines.Text(node, "item") ?? "");
			}
			if (kind == QuestLines.Gold)
			{
				parts.Add(StudioText.Get("quest.node.gold_short", ("gold", node.HasKey("amount") ? node["amount"].AsInt : 0)));
			}
			if (QuestLines.StartsFight(node))
			{
				parts.Add(StudioText.Get("quest.node.fight_short"));
			}
			if (QuestLines.Text(node, "jumpTo") != null)
			{
				parts.Add(StudioText.Get("quest.node.jump_short", ("id", QuestLines.Text(node, "jumpTo"))));
			}
			return string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));
		}

		private string BoxText(NodePlace place, JSONNode node)
		{
			if (QuestLines.KindOf(node) == QuestLines.Rewards)
			{
				JSONNode rewards = node.HasKey("rewards") ? node["rewards"] : null;
				return StudioText.Get("quest.node.rewards_short", ("results", rewards != null && rewards.IsObject && rewards.HasKey("results") ? rewards["results"].Value : ""));
			}
			string hook = QuestLines.Hook(node, "text");
			if (hook != null)
			{
				return StudioText.Get("quest.node.text_hook", ("hook", hook));
			}
			string text = draft.Line(place, "text", WritingLanguage.Current) ?? draft.Line(place, "text", TextLanguages.English);
			return string.IsNullOrWhiteSpace(text) ? StudioText.Get("quest.node.no_text") : text.Replace("##", " ").Replace('\n', ' ');
		}

		private void NodeCard(NodePlace place)
		{
			JSONNode node = draft.Node(place);
			if (node == null)
			{
				return;
			}
			string language = WritingLanguage.Current;
			string kind = QuestLines.KindOf(node);
			VerticalLayoutGroup card = WordsUi.Card(body, "Node");
			UiAnchors.Register("quest.node", card);
			WordsUi.Heading(card.transform, StudioText.Get("quest.node.heading", ("kind", KindName(kind)), ("where", Where(place))));
			string result = QuestLines.ResultOf(node);
			if (result != null)
			{
				WordsUi.Note(card.transform, result == "success" ? StudioText.Get("quest.node.shown_success") : StudioText.Get("quest.node.shown_failure"));
			}
			if (kind == QuestLines.Line)
			{
				LineFields(card.transform, place, node, language);
			}
			else
			{
				ReplyFields(card.transform, place, node, language, kind);
			}
			foreach (string field in new[] { "condition", "enabled", "onEnter", "onChoose", "onAfter", "text", "narrator", "icon" })
			{
				string hook = QuestLines.Hook(node, field);
				if (hook != null)
				{
					WordsUi.Note(card.transform, StudioText.Get("quest.node.csharp", ("field", field), ("hook", hook))).name = "C# " + field;
				}
			}
			NodeButtons(card.transform, place, node, kind);
		}

		private void LineFields(Transform card, NodePlace place, JSONNode node, string language)
		{
			WordsUi.Note(card, StudioText.Get("quest.node.narrator"));
			TMP_InputField narrator = Ui.TextField(card, StudioText.Get("quest.node.narrator_hint"), draft.Line(place, "narrator", language) ?? "", text =>
			{
				draft.SetLine(place, "narrator", language, text);
				if (title != null)
				{
					title.text = NameShown();
				}
			});
			narrator.name = "Who says it";
			UiAnchors.Register("quest.narrator", narrator);
			WordsUi.Note(card, StudioText.Get("quest.node.picture"));
			HorizontalLayoutGroup pictureRow = Ui.Row(card, 14f, null, "Picture row");
			pictureRow.childAlignment = TextAnchor.MiddleLeft;
			pictureRow.childForceExpandWidth = false;
			string icon = QuestLines.Text(node, "icon");
			(Texture texture, Rect part) drawn = LinePicture(icon);
			if (drawn.texture != null)
			{
				Preview(pictureRow.transform, drawn, "Line picture");
			}
			TextMeshProUGUI pictureWords = Ui.Text(pictureRow.transform, icon == null ? StudioText.Get("quest.node.picture_none") : draft.PendingPicture(icon) != null ? StudioText.Get("quest.node.picture_read") : StudioText.Get("quest.node.picture_named", ("picture", icon)), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			pictureWords.richText = false;
			pictureWords.name = "Picture words";
			Ui.Size(pictureWords, flexibleWidth: 1f).minWidth = 0f;
			FlowLayout pictureButtons = WordsUi.Chips(card, "Picture buttons");
			UiAnchors.Register("quest.game_picture", WorkbenchUi.Small(pictureButtons.transform, StudioText.Get("quest.node.picture_game"), () => PickLinePicture(place), ButtonKind.Plain, 190f, 40f)).name = "The game's pictures";
			UiAnchors.Register("quest.own_picture", WorkbenchUi.Small(pictureButtons.transform, StudioText.Get("quest.node.picture_own"), () => FilePicker.Pick(app, FileUse.ArtPicture(draft.ModRoot, null), path => UsePicture(place, path)), ButtonKind.Plain, 190f, 40f)).name = "My own picture";
			if (icon != null)
			{
				WorkbenchUi.Small(pictureButtons.transform, StudioText.Get("quest.node.picture_clear"), () =>
				{
					draft.SetNode(place, "icon", null);
					FillBody();
				}, ButtonKind.Plain, 150f, 40f).name = "No picture";
			}
			WordsUi.Note(card, StudioText.Get("quest.node.text"));
			TMP_InputField text = WordsUi.TextBox(card, StudioText.Get("quest.node.text_hint"), draft.Line(place, "text", language) ?? "", typed =>
			{
				draft.SetLine(place, "text", language, typed);
				RefreshBox(place);
			});
			text.name = "Its text";
			UiAnchors.Register("quest.text", text);
			WordsUi.Note(card, StudioText.Get("quest.node.map_text"));
			TMP_InputField mapText = Ui.TextField(card, StudioText.Get("quest.node.map_text_hint"), draft.Line(place, "mapText", language) ?? "", typed => draft.SetLine(place, "mapText", language, typed));
			mapText.name = "Its map text";
			KeyNote(card, place, node);
		}

		private void ReplyFields(Transform card, NodePlace place, JSONNode node, string language, string kind)
		{
			if (kind != QuestLines.Rewards)
			{
				WordsUi.Note(card, StudioText.Get("quest.node.reply_text"));
				TMP_InputField text = Ui.TextField(card, StudioText.Get("quest.node.reply_hint"), draft.Line(place, "text", language) ?? "", typed =>
				{
					draft.SetLine(place, "text", language, typed);
					RefreshBox(place);
				});
				text.name = "Its text";
				UiAnchors.Register("quest.reply_text", text);
				KeyNote(card, place, node);
			}
			switch (kind)
			{
				case QuestLines.Dice:
				{
					WordsUi.Note(card, StudioText.Get("quest.node.asks"));
					(List<string> tags, bool all)? asks = QuestLines.Challenge(node);
					TMP_InputField tags = Ui.TextField(card, StudioText.Get("quest.node.asks_hint"), asks == null ? "" : string.Join(", ", asks.Value.tags), null);
					tags.name = "Asks for";
					bool every = asks?.all ?? true;
					tags.onEndEdit.AddListener(typed =>
					{
						SetChallenge(place, (typed ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList(), every);
					});
					FlowLayout how = WordsUi.Chips(card, "Asks how");
					WordsUi.Choice(how.transform, StudioText.Get("quest.node.asks_all"), every, () => SetChallenge(place, asks?.tags, true)).name = "Every tag";
					WordsUi.Choice(how.transform, StudioText.Get("quest.node.asks_any"), !every, () => SetChallenge(place, asks?.tags, false)).name = "Any tag";
					WordsUi.Note(card, StudioText.Get("quest.node.asks_note"));
					break;
				}
				case QuestLines.Item:
				{
					WordsUi.Note(card, StudioText.Get("quest.node.item"));
					TMP_InputField item = Ui.TextField(card, StudioText.Get("quest.node.item_hint"), QuestLines.Text(node, "item") ?? "", null);
					item.name = "Needs item";
					WorkbenchUi.Small(Buttons(card, "Needs item buttons"), StudioText.Get("quest.node.pick_item"), () => ContentPickers.Item(app, draft.ModRoot, picked =>
					{
						if (picked != null)
						{
							draft.SetNode(place, "item", new JSONString(picked));
							FillBody();
						}
					}), ButtonKind.Plain, 190f, 38f).name = "Pick the item";
					item.onEndEdit.AddListener(typed =>
					{
						draft.SetNode(place, "item", new JSONString((typed ?? "").Trim()));
						FillBody();
					});
					break;
				}
				case QuestLines.Gold:
				{
					HorizontalLayoutGroup row = Ui.Row(card, 12f, null, "Gold row");
					row.childAlignment = TextAnchor.MiddleLeft;
					row.childForceExpandWidth = false;
					Ui.Text(row.transform, StudioText.Get("quest.node.gold"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
					int gold = node.HasKey("amount") && node["amount"].IsNumber ? node["amount"].AsInt : 0;
					WordsUi.Stepper(row.transform, gold.ToString(CultureInfo.InvariantCulture), step =>
					{
						draft.SetNode(place, "amount", new JSONNumber(Math.Max(0, gold + step * 5)));
						FillBody();
					}).name = "Costs gold";
					break;
				}
				case QuestLines.Rewards:
				{
					WordsUi.Note(card, StudioText.Get("quest.node.rewards"));
					string results = node.HasKey("rewards") && node["rewards"].IsObject && node["rewards"].HasKey("results") ? node["rewards"]["results"].Value : null;
					FlowLayout lists = WordsUi.Chips(card, "Reward lists");
					foreach (string name in draft.ResultNames)
					{
						string pick = name;
						WordsUi.Choice(lists.transform, name, name == results, () =>
						{
							JSONObject rewards = new JSONObject();
							rewards["results"] = pick;
							draft.SetNode(place, "rewards", rewards);
							FillBody();
						}).name = "Rewards " + name;
					}
					WorkbenchUi.Small(lists.transform, StudioText.Get("quest.rewards.add_list"), () =>
					{
						string made = draft.AddResults();
						JSONObject rewards = new JSONObject();
						rewards["results"] = made;
						draft.SetNode(place, "rewards", rewards);
						FillBody();
					}, ButtonKind.Plain, 190f, 38f).name = "Make a reward list";
					break;
				}
			}
			FightRow(card, place, node);
			RecruitsRow(card, place, node);
			JumpRow(card, place, node);
			CountersRows(card, place, node);
		}

		private void SetChallenge(NodePlace place, List<string> tags, bool all)
		{
			JSONNode node = draft.Node(place);
			JSONObject challenge = node.HasKey("challenge") && node["challenge"].IsObject ? (JSONObject)node["challenge"].Clone() : new JSONObject();
			challenge["requirements"] = QuestLines.Requirements(tags, all);
			draft.SetNode(place, "challenge", challenge);
			FillBody();
		}

		private void FightRow(Transform card, NodePlace place, JSONNode node)
		{
			List<JSONNode> actions = QuestLines.Actions(node, "onChoose");
			if (actions == null)
			{
				return;
			}
			HorizontalLayoutGroup row = Ui.Row(card, 12f, null, "Fight row");
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("quest.node.fight"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			bool starts = QuestLines.StartsFight(node);
			FlowLayout chips = WordsUi.Chips(row.transform, "Fight choices");
			Ui.Size(chips, ChoicesWidth).minWidth = ChoicesWidth;
			UiAnchors.Register("quest.starts_fight", WordsUi.Choice(chips.transform, StudioText.Get("quest.yes"), starts, () => SetFight(place, true))).name = "Starts the fight";
			WordsUi.Choice(chips.transform, StudioText.Get("quest.no"), !starts, () => SetFight(place, false)).name = "Starts no fight";
			if (starts && draft.Strings("encounters").Count == 0)
			{
				WordsUi.Note(card, StudioText.Get("quest.node.fight_none")).name = "Fight with none";
			}
		}

		/// <summary>Makes a reply start the quest's own fight when taken (setEncounters "quest" among its onChoose's actions), or start none.</summary>
		public void SetFight(NodePlace place, bool starts)
		{
			List<JSONNode> actions = QuestLines.Actions(draft.Node(place), "onChoose");
			if (actions == null)
			{
				return;
			}
			actions.RemoveAll(a => a.IsObject && a.HasKey("setEncounters"));
			if (starts)
			{
				JSONObject fight = new JSONObject();
				fight["setEncounters"] = "quest";
				actions.Add(fight);
			}
			draft.SetNode(place, "onChoose", QuestLines.ActionsValue(actions));
			StudioEvents.Raise("quest.changed", ("part", "fight"));
			FillBody();
		}

		private void RecruitsRow(Transform card, NodePlace place, JSONNode node)
		{
			(int draw, int level)? recruits = QuestLines.Recruits(node);
			HorizontalLayoutGroup row = Ui.Row(card, 12f, null, "Recruits row");
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("quest.node.recruits"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			FlowLayout chips = WordsUi.Chips(row.transform, "Recruit choices");
			Ui.Size(chips, ChoicesWidth).minWidth = ChoicesWidth;
			WordsUi.Choice(chips.transform, StudioText.Get("quest.yes"), recruits != null, () =>
			{
				JSONObject listing = new JSONObject();
				listing["draw"] = 1;
				listing["level"] = 1;
				draft.SetNode(place, "recruits", listing);
				FillBody();
			}).name = "Lists recruits";
			WordsUi.Choice(chips.transform, StudioText.Get("quest.no"), recruits == null, () =>
			{
				draft.SetNode(place, "recruits", null);
				FillBody();
			}).name = "Lists no recruits";
			if (recruits == null)
			{
				return;
			}
			HorizontalLayoutGroup numbers = Ui.Row(card, 12f, null, "Recruit numbers");
			numbers.childAlignment = TextAnchor.MiddleLeft;
			numbers.childForceExpandWidth = false;
			Ui.Text(numbers.transform, StudioText.Get("quest.node.recruits_draw"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			WordsUi.Stepper(numbers.transform, recruits.Value.draw.ToString(CultureInfo.InvariantCulture), step => SetRecruits(place, Math.Max(1, recruits.Value.draw + step), recruits.Value.level)).name = "Draws";
			Ui.Text(numbers.transform, StudioText.Get("quest.node.recruits_level"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			WordsUi.Stepper(numbers.transform, recruits.Value.level.ToString(CultureInfo.InvariantCulture), step => SetRecruits(place, recruits.Value.draw, Math.Max(1, recruits.Value.level + step))).name = "Join at level";
			WordsUi.Note(card, StudioText.Get("quest.node.recruits_note"));
		}

		private void SetRecruits(NodePlace place, int draw, int level)
		{
			JSONObject listing = new JSONObject();
			listing["draw"] = draw;
			listing["level"] = level;
			draft.SetNode(place, "recruits", listing);
			FillBody();
		}

		private void JumpRow(Transform card, NodePlace place, JSONNode node)
		{
			WordsUi.Note(card, StudioText.Get("quest.node.jump"));
			string target = QuestLines.Text(node, "jumpTo");
			FlowLayout chips = WordsUi.Chips(card, "Jump choices");
			WordsUi.Choice(chips.transform, StudioText.Get("quest.node.jump_none"), target == null, () =>
			{
				draft.SetNode(place, "jumpTo", null);
				FillBody();
			}).name = "No jump";
			foreach ((NodePlace other, JSONNode line) in QuestLines.All(draft, place.Dialog).Where(n => QuestLines.KindOf(n.node) == QuestLines.Line && !n.place.Same(place)))
			{
				NodePlace to = other;
				string id = QuestLines.Text(line, "id");
				string shown = BoxText(other, line);
				ThemedButton choice = WordsUi.Choice(chips.transform, StudioText.Get("quest.node.jump_to", ("where", Where(other)), ("text", shown.Length > 28 ? shown.Substring(0, 28) + "…" : shown)), id != null && id == target, () => JumpTo(place, to));
				choice.name = "Jump to " + other;
				choice.label.richText = false;
			}
		}

		/// <summary>Makes a node jump to a line of its dialog (its jumpTo naming the line's id, the line given one when it has none) and says so.</summary>
		public void JumpTo(NodePlace place, NodePlace target)
		{
			JSONNode line = draft.Node(target);
			if (line == null)
			{
				return;
			}
			string id = QuestLines.Text(line, "id");
			if (id == null)
			{
				id = QuestLines.FreeId(draft, target.Dialog, line);
				draft.SetNode(target, "id", new JSONString(id));
			}
			draft.SetNode(place, "jumpTo", new JSONString(id));
			Say(StudioText.Get("quest.said.jump", ("where", Where(target))));
			FillBody();
		}

		private void CountersRows(Transform card, NodePlace place, JSONNode node)
		{
			List<JSONNode> actions = QuestLines.Actions(node, "onChoose");
			if (actions == null)
			{
				return;
			}
			WordsUi.Note(card, StudioText.Get("quest.node.counters"));
			for (int i = 0; i < actions.Count; i++)
			{
				JSONNode action = actions[i];
				int at = i;
				if (!action.IsObject || !(action.HasKey("questInt") || action.HasKey("guildInt")))
				{
					continue;
				}
				HorizontalLayoutGroup row = Ui.Row(card, 10f, null, "Counter " + i);
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI words = Ui.Text(row.transform, QuestSteps.ActionWords(action), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
				{
					List<JSONNode> now = QuestLines.Actions(draft.Node(place), "onChoose");
					now.RemoveAt(at);
					draft.SetNode(place, "onChoose", QuestLines.ActionsValue(now));
					FillBody();
				}, ButtonKind.Plain, 120f, 38f).name = "Take out counter " + i;
			}
			TMP_InputField add = Ui.TextField(card, StudioText.Get("quest.node.counter_hint"), "", null);
			add.name = "Add a counter";
			add.onEndEdit.AddListener(typed => AddCounter(place, typed, false, false, 1));
		}

		/// <summary>Makes a reply change a counter when taken (add or set, the quest's own or the guild's kept for the run); whether it was added.</summary>
		public bool AddCounter(NodePlace place, string key, bool guild, bool set, int amount)
		{
			string counter = (key ?? "").Trim();
			List<JSONNode> actions = QuestLines.Actions(draft.Node(place), "onChoose");
			if (counter.Length == 0 || actions == null)
			{
				return false;
			}
			actions.Insert(actions.Count(a => !a.IsObject || !a.HasKey("setEncounters")), QuestLines.Counter(counter, guild, set, amount));
			draft.SetNode(place, "onChoose", QuestLines.ActionsValue(actions));
			FillBody();
			return true;
		}

		private void KeyNote(Transform card, NodePlace place, JSONNode node)
		{
			string key = draft.LineKey(node.HasKey("text") ? node["text"] : null);
			if (key != null)
			{
				WordsUi.Note(card, StudioText.Get("quest.node.key", ("key", key))).name = "Text key";
			}
		}

		private void NodeButtons(Transform card, NodePlace place, JSONNode node, string kind)
		{
			WordsUi.Note(card, kind == QuestLines.Line ? StudioText.Get("quest.node.add_after_line") : StudioText.Get("quest.node.add_after_reply"));
			FlowLayout adds = WordsUi.Chips(card, "Add after it");
			foreach (string made in kind == QuestLines.Line ? QuestLines.Kinds.Where(k => k != QuestLines.Line) : new[] { QuestLines.Line })
			{
				string adding = made;
				ThemedButton add = WorkbenchUi.Small(adds.transform, KindName(made), () => AddNode(place.Dialog, place, adding), ButtonKind.Plain, 170f, 38f);
				add.name = "Add " + made;
				if (made == QuestLines.Reply)
				{
					UiAnchors.Register("quest.add_reply", add);
				}
				if (made == QuestLines.Line)
				{
					UiAnchors.Register("quest.add_line", add);
				}
			}
			FlowLayout moves = WordsUi.Chips(card, "Node buttons");
			WorkbenchUi.Small(moves.transform, StudioText.Get("quest.node.up"), () => Pick(draft.MoveNode(place, -1)), ButtonKind.Plain, 120f, 38f).name = "Move up";
			WorkbenchUi.Small(moves.transform, StudioText.Get("quest.node.down"), () => Pick(draft.MoveNode(place, 1)), ButtonKind.Plain, 120f, 38f).name = "Move down";
			WorkbenchUi.Small(moves.transform, StudioText.Get("quest.node.remove"), () =>
			{
				draft.RemoveNode(place);
				Say(StudioText.Get("quest.said.node_gone"));
				Pick(place.Parent);
			}, ButtonKind.Plain, 150f, 38f).name = "Take it out";
		}

		/// <summary>Where a node is, in words (its kind and place down to it, as the game's checks name it).</summary>
		public string Where(NodePlace place)
		{
			List<string> path = new List<string>();
			for (int depth = 1; depth <= place.Path.Length; depth++)
			{
				NodePlace at = new NodePlace(place.Dialog, place.Path.Take(depth).ToArray());
				path.Add(Ironhide.Legends.Model.Metagame.QuestRules.KindOf(draft.Node(at)) + " " + (at.Index + 1));
			}
			return string.Join(" > ", path);
		}

		private void RefreshBox(NodePlace place)
		{
			if (boxTexts.TryGetValue(place.ToString(), out TextMeshProUGUI text) && text != null)
			{
				text.text = BoxText(place, draft.Node(place));
			}
		}

		/// <summary>Opens the pictures the game's quests' lines show to pick one from for a line.</summary>
		public void PickLinePicture(NodePlace place)
		{
			app?.ShowDialog(new QuestPickDialog(StudioText.Get("quest.pick.picture_title"), StudioText.Get("quest.pick.picture_text"), QuestMarkers.LinePictures.ToList(), PictureTextures.Game, name =>
			{
				draft.SetNode(place, "icon", name == null ? null : new JSONString(name));
				FillBody();
			}));
		}

		/// <summary>Gives a line a picture of the modder's own from their file (a PNG, an Aseprite file or its first tag, a Krita or Photoshop file, a folder of PNG frames: still or animated), or says why the file can't be one; whether it was given.</summary>
		public bool UsePicture(NodePlace place, string path)
		{
			AtlasArt art = AtlasArt.Read(path, out string why);
			if (art == null)
			{
				Say(StudioText.Get("quest.said.picture_unread", ("file", Path.GetFileName(path ?? "")), ("why", why ?? "")), true);
				return false;
			}
			draft.SetPicture(place, art);
			Say(StudioText.Get("quest.said.picture", ("file", Path.GetFileName(path ?? ""))));
			StudioEvents.Raise("quest.picture_given", ("quest", draft.Id));
			FillBody();
			return true;
		}

		/// <summary>A line's picture as the screen draws it: read this session (its first frame), the mod's own, else one of the game's images.</summary>
		public (Texture texture, Rect part) LinePicture(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return (null, new Rect(0f, 0f, 1f, 1f));
			}
			AtlasArt read = draft.PendingPicture(name);
			if (read != null && read.First != null)
			{
				return (PictureTextures.Of(read.First, name, read.Sharp), new Rect(0f, 0f, 1f, 1f));
			}
			Ironhide.Legends.Model.Content.ModPictureFrames.Picture saved = Ironhide.Legends.Model.Content.ModPictureFrames.Resolve(draft.ModRoot, name);
			if (saved != null && saved.files.Count > 0)
			{
				Texture2D texture = PictureTextures.File(saved.files[0]);
				if (texture != null)
				{
					return (texture, new Rect(0f, 0f, 1f, 1f));
				}
			}
			return PictureTextures.Game(name);
		}
	}

	/// <summary>The dialog graph's scrolling: the wheel scrolls the graph while it has more of its height to show that way, else the section around it (so the node's card under the graph is reached), and sideways when the wheel goes sideways.</summary>
	public sealed class QuestGraphScroll : ScrollRect
	{
		/// <summary>Scrolls the graph, or hands the wheel to the list it is in.</summary>
		public override void OnScroll(PointerEventData data)
		{
			float room = content == null || viewport == null ? 0f : content.rect.height - viewport.rect.height;
			bool down = data.scrollDelta.y < 0f;
			bool moves = room > 1f && (down ? verticalNormalizedPosition > 0.001f : verticalNormalizedPosition < 0.999f);
			if (!moves && Mathf.Abs(data.scrollDelta.x) < 0.01f)
			{
				ScrollRect outer = transform.parent == null ? null : transform.parent.GetComponentInParent<ScrollRect>();
				if (outer != null)
				{
					outer.OnScroll(data);
					return;
				}
			}
			base.OnScroll(data);
		}
	}

	/// <summary>A dialog's graph laid out in canvas units, as the kit's quest graph was (made from the quest as it is and saved nowhere): each node a box, a node's next nodes in the column to its right, siblings stacked down, a node beside the middle of its next ones; a link from each node to each next one, and a dashed one from a node to the line its jumpTo names.</summary>
	public sealed class QuestGraphLayout
	{
		/// <summary>A box's size.</summary>
		public static readonly Vector2 BoxSize = new Vector2(250f, 88f);

		/// <summary>How far apart the columns and the rows are.</summary>
		public static readonly Vector2 Step = new Vector2(290f, 102f);

		/// <summary>A link between two boxes (by their places' words): a node to a next one, or a jump.</summary>
		public sealed class Link
		{
			public string From;

			public string To;

			public bool Jump;
		}

		/// <summary>Each node's box by its place (NodePlace.ToString), from the top left, y down.</summary>
		public Dictionary<string, Rect> Boxes { get; } = new Dictionary<string, Rect>(StringComparer.Ordinal);

		/// <summary>The links.</summary>
		public List<Link> Links { get; } = new List<Link>();

		/// <summary>The size every box takes.</summary>
		public Vector2 Size { get; private set; }

		/// <summary>The layout of a dialog of a quest.</summary>
		public static QuestGraphLayout Of(QuestDraft draft, string dialog)
		{
			return Of(draft.Nodes(dialog), dialog);
		}

		/// <summary>The layout of a dialog's top nodes (a quest's, or a fight's dialog of the same shape).</summary>
		public static QuestGraphLayout Of(JSONArray top, string dialog)
		{
			QuestGraphLayout layout = new QuestGraphLayout();
			float row = 0f;
			for (int i = 0; top != null && i < top.Count; i++)
			{
				layout.Place(top[i], new NodePlace(dialog, i), 0, ref row);
			}
			Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach ((NodePlace place, JSONNode node) in QuestLines.All(top, dialog))
			{
				string id = QuestLines.Text(node, "id");
				if (id != null && !ids.ContainsKey(id))
				{
					ids[id] = place.ToString();
				}
			}
			foreach ((NodePlace place, JSONNode node) in QuestLines.All(top, dialog))
			{
				JSONArray next = QuestDraft.NextOf(node);
				for (int i = 0; next != null && i < next.Count; i++)
				{
					if (layout.Boxes.ContainsKey(place.Child(i).ToString()))
					{
						layout.Links.Add(new Link { From = place.ToString(), To = place.Child(i).ToString() });
					}
				}
				string jump = QuestLines.Text(node, "jumpTo");
				if (jump != null && ids.TryGetValue(jump, out string to))
				{
					layout.Links.Add(new Link { From = place.ToString(), To = to, Jump = true });
				}
			}
			layout.Size = layout.Boxes.Count == 0 ? BoxSize : new Vector2(layout.Boxes.Values.Max(b => b.xMax) + 12f, layout.Boxes.Values.Max(b => b.yMax) + 12f);
			return layout;
		}

		private float Place(JSONNode node, NodePlace place, int depth, ref float row)
		{
			JSONArray next = QuestDraft.NextOf(node);
			List<float> rows = new List<float>();
			for (int i = 0; next != null && i < next.Count; i++)
			{
				if (next[i].IsObject)
				{
					rows.Add(Place(next[i], place.Child(i), depth + 1, ref row));
				}
			}
			float at;
			if (rows.Count == 0)
			{
				at = row;
				row += 1f;
			}
			else
			{
				at = (rows.Min() + rows.Max()) / 2f;
			}
			Boxes[place.ToString()] = new Rect(12f + depth * Step.x, 12f + at * Step.y, BoxSize.x, BoxSize.y);
			return at;
		}
	}

	/// <summary>A dialog's graph drawn in a scrolling box (the quest screen's, and a fight's dialogs on the encounter screen): each node a box by its layout (QuestGraphLayout) with its title and text, picked by a click, a line from each node to each next one and a dashed one for each jump.</summary>
	public static class DialogGraphView
	{
		/// <summary>Draws a dialog's nodes by their layout under a parent, the chosen node marked, a click on a box picking its node; the box texts kept by their places' words in boxTexts; the box no taller than mostHeight.</summary>
		public static RectTransform Draw(Transform parent, QuestGraphLayout layout, List<(NodePlace place, JSONNode node)> nodes, NodePlace chosen, Action<NodePlace> pick, Func<JSONNode, string> title, Func<NodePlace, JSONNode, string> text, Dictionary<string, TextMeshProUGUI> boxTexts, float mostHeight)
		{
			RectTransform holder = Ui.Node("Graph", parent);
			Ui.Size(holder, -1f, Mathf.Min(mostHeight, layout.Size.y + 24f), flexibleWidth: 1f);
			Image back = holder.gameObject.AddComponent<Image>();
			back.color = StudioTheme.Current.ColorOf("shade") * new Color(1f, 1f, 1f, 0.35f);
			ScrollRect scroll = holder.gameObject.AddComponent<QuestGraphScroll>();
			scroll.horizontal = true;
			scroll.vertical = true;
			scroll.movementType = ScrollRect.MovementType.Clamped;
			scroll.scrollSensitivity = 30f;
			RectTransform viewport = Ui.Stretch(Ui.Node("Viewport", holder));
			Image catcher = viewport.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			viewport.gameObject.AddComponent<RectMask2D>();
			RectTransform content = Ui.Node("Boxes", viewport);
			content.anchorMin = content.anchorMax = new Vector2(0f, 1f);
			content.pivot = new Vector2(0f, 1f);
			content.sizeDelta = layout.Size + new Vector2(24f, 24f);
			content.anchoredPosition = Vector2.zero;
			scroll.viewport = viewport;
			scroll.content = content;
			RectTransform linesRect = Ui.Node("Links", content);
			linesRect.anchorMin = linesRect.anchorMax = new Vector2(0f, 1f);
			linesRect.pivot = new Vector2(0f, 1f);
			linesRect.sizeDelta = content.sizeDelta;
			MapLines lines = linesRect.gameObject.AddComponent<MapLines>();
			lines.raycastTarget = false;
			Color solid = StudioTheme.Current.ColorOf("muted");
			Color jump = StudioTheme.Current.ColorOf("accent");
			foreach (QuestGraphLayout.Link link in layout.Links)
			{
				Vector2 from = layout.Boxes[link.From].center + new Vector2(QuestGraphLayout.BoxSize.x / 2f, 0f);
				Vector2 to = layout.Boxes[link.To].center - new Vector2(QuestGraphLayout.BoxSize.x / 2f, 0f);
				if (link.Jump)
				{
					to = layout.Boxes[link.To].center + new Vector2(0f, QuestGraphLayout.BoxSize.y / 2f);
					from = layout.Boxes[link.From].center + new Vector2(0f, QuestGraphLayout.BoxSize.y / 2f);
				}
				List<Vector2> points = link.Jump ? new List<Vector2> { Flip(from), Flip(from + new Vector2(0f, -14f)), Flip(new Vector2(to.x, from.y - 14f)), Flip(to) } : new List<Vector2> { Flip(from), Flip(new Vector2((from.x + to.x) / 2f, from.y)), Flip(new Vector2((from.x + to.x) / 2f, to.y)), Flip(to) };
				lines.Strokes.Add(new MapLines.Stroke { Points = points, Thick = link.Jump ? 3f : 2f, Color = link.Jump ? jump : solid, Dashed = link.Jump });
			}
			lines.SetVerticesDirty();
			foreach ((NodePlace place, JSONNode node) in nodes)
			{
				if (!layout.Boxes.TryGetValue(place.ToString(), out Rect rect))
				{
					continue;
				}
				NodePlace at = place;
				RectTransform boxHolder = Ui.Node("Box " + place, content);
				boxHolder.anchorMin = boxHolder.anchorMax = new Vector2(0f, 1f);
				boxHolder.pivot = new Vector2(0f, 1f);
				boxHolder.sizeDelta = rect.size;
				boxHolder.anchoredPosition = new Vector2(rect.xMin, -rect.yMin);
				VerticalLayoutGroup box = Ui.Card(boxHolder, Ui.Pad(10, 10, 6, 6), 2f, "card");
				Ui.Stretch((RectTransform)box.transform);
				Image face = box.GetComponent<Image>();
				Ui.Picked(face, chosen != null && at.Same(chosen), 0.45f);
				Button click = box.gameObject.AddComponent<Button>();
				click.targetGraphic = face;
				click.onClick.AddListener(() => pick(at));
				TextMeshProUGUI kind = Ui.Text(box.transform, title(node), WordsUi.NoteSize - 1f, true, "muted");
				kind.richText = false;
				kind.enableWordWrapping = false;
				kind.overflowMode = TextOverflowModes.Ellipsis;
				Ui.Size(kind, -1f, 22f).minHeight = 22f;
				TextMeshProUGUI words = Ui.Text(box.transform, text(at, node), WordsUi.NoteSize, false, "text");
				words.richText = false;
				words.overflowMode = TextOverflowModes.Ellipsis;
				TextLines.Cap(words, 2);
				if (boxTexts != null)
				{
					boxTexts[place.ToString()] = words;
				}
			}
			return holder;
		}

		private static Vector2 Flip(Vector2 point)
		{
			return new Vector2(point.x, -point.y);
		}
	}
}
