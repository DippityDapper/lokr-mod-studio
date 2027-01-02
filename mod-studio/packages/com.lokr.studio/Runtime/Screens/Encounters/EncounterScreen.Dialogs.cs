using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Encounters;
using Lokr.Studio.Quests;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The encounter screen's Dialogs section: the fight's dialogs (a ShowDialog step shows one, the fight waiting until it closes), each drawn as K3's graph of lines and replies (DialogGraphView, QuestGraphLayout); a line picked says who says it (a unit's name for steps: the line shows in a balloon over it) and its text in the language written in, a reply its text, whether it closes the dialog and the line it jumps to; each has its next lines and replies, and its steps (when it shows, when it is chosen, after the dialog), edited as any steps are.</summary>
	public sealed partial class EncounterScreen
	{
		/// <summary>The most height the graph takes.</summary>
		public const float MostGraphHeight = 420f;

		private string dialogShown;

		private NodePlace pickedNode;

		/// <summary>The dialog shown (its name), or the first.</summary>
		public string DialogShown => dialogShown != null && draft.DialogNames.Contains(dialogShown) ? dialogShown : draft.DialogNames.FirstOrDefault();

		/// <summary>The node picked in the dialog shown, or null.</summary>
		public NodePlace PickedNode => pickedNode != null && pickedNode.Dialog == DialogShown && draft.At(NodePath(pickedNode)) != null ? pickedNode : null;

		private void DialogsSection()
		{
			VerticalLayoutGroup head = WordsUi.Card(body, "Dialogs");
			UiAnchors.Register("encounter.dialogs", head);
			WordsUi.Heading(head.transform, StudioText.Get("encounters.dialogs.heading"));
			WordsUi.Note(head.transform, StudioText.Get("encounters.dialogs.note"));
			FlowLayout chips = WordsUi.Chips(head.transform, "Dialog names");
			string shown = DialogShown;
			foreach (string name in draft.DialogNames)
			{
				string picked = name;
				ThemedButton chip = WordsUi.Choice(chips.transform, name, name == shown, () =>
				{
					dialogShown = picked;
					pickedNode = null;
					FillBody();
				});
				chip.name = "Dialog " + name;
				chip.label.richText = false;
			}
			UiAnchors.Register("encounter.add_dialog", WorkbenchUi.Small(chips.transform, StudioText.Get("encounters.dialogs.add"), () => AddDialog(), ButtonKind.Plain, 180f, 38f)).name = "New dialog";
			if (shown == null)
			{
				WordsUi.Note(head.transform, StudioText.Get("encounters.dialogs.none")).name = "No dialogs";
				return;
			}
			HorizontalLayoutGroup row = Ui.Row(head.transform, 10f, null, "Dialog row");
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI said = WordsUi.Note(row.transform, StudioText.Get("encounters.dialogs.shown_by", ("dialog", shown)));
			Ui.Size(said, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
			{
				draft.SetAt(new StepPath("dialogs", shown), null);
				if (draft.DialogNames.Count == 0)
				{
					draft.Set("dialogs", null);
				}
				pickedNode = null;
				FillBody();
			}, ButtonKind.Plain, 120f, 38f).name = "Take out dialog";
			JSONArray top = Nodes(shown);
			List<(NodePlace place, JSONNode node)> nodes = QuestLines.All(top, shown);
			if (nodes.Count == 0)
			{
				WordsUi.Note(head.transform, StudioText.Get("encounters.dialogs.empty")).name = "No lines";
			}
			else
			{
				UiAnchors.Register("encounter.graph", DialogGraphView.Draw(head.transform, QuestGraphLayout.Of(top, shown), nodes, PickedNode ?? nodes[0].place, PickNode, NodeTitle, NodeText, null, MostGraphHeight));
			}
			FlowLayout adds = WordsUi.Chips(head.transform, "Dialog adds");
			WorkbenchUi.Small(adds.transform, StudioText.Get("encounters.dialogs.add_line"), () => AddNode(shown, null, "Dialog"), ButtonKind.Plain, 200f, 38f).name = "Add a line";
			NodePlace place = PickedNode ?? (nodes.Count > 0 ? nodes[0].place : null);
			if (place != null)
			{
				NodeCard(place);
			}
		}

		/// <summary>Adds a dialog (dialog n) whose first line the legend says, and shows it; its name.</summary>
		public string AddDialog()
		{
			List<string> names = draft.DialogNames;
			string name = Enumerable.Range(1, 999).Select(n => n == 1 ? "parley" : "parley" + n).First(n => !names.Contains(n));
			JSONObject dialog = new JSONObject();
			JSONArray nodes = new JSONArray();
			nodes.Add(NewNode("Dialog"));
			dialog["nodes"] = nodes;
			if (!draft.SetAt(new StepPath("dialogs", name), dialog))
			{
				return null;
			}
			dialogShown = name;
			pickedNode = new NodePlace(name, 0);
			Say(StudioText.Get("encounters.said.dialog", ("dialog", name)));
			StudioEvents.Raise("encounter.dialog_added", ("dialog", name));
			FillBody();
			return name;
		}

		private JSONObject NewNode(string type)
		{
			JSONObject node = new JSONObject();
			node["type"] = type;
			if (type == "Dialog")
			{
				node["who"] = Ironhide.Legends.Model.Game.Fight.FightRoles.PartyLegend;
				node["text"] = draft.NewLine("D", StudioText.Get("encounters.dialogs.new_line"));
			}
			else
			{
				node["text"] = draft.NewLine("R", StudioText.Get("encounters.dialogs.new_reply"));
				node["exit"] = true;
			}
			return node;
		}

		/// <summary>Adds a node (a line, "Dialog", or a reply, "Response") to a dialog's top nodes or under a node, and picks it; where it is.</summary>
		public NodePlace AddNode(string dialog, NodePlace under, string type)
		{
			StepPath list = under == null ? new StepPath("dialogs", dialog, "nodes") : NodePath(under).Child("children");
			JSONNode now = draft.At(list);
			int at = now != null && now.IsArray ? now.Count : 0;
			if (!draft.SetAt(list.Child(at), NewNode(type)))
			{
				return null;
			}
			pickedNode = under == null ? new NodePlace(dialog, at) : under.Child(at);
			StudioEvents.Raise("encounter.dialog_node_added", ("type", type));
			FillBody();
			return pickedNode;
		}

		/// <summary>Picks a node of the dialog shown.</summary>
		public void PickNode(NodePlace place)
		{
			pickedNode = place;
			FillBody();
		}

		/// <summary>Where a dialog node is in the file (dialogs, name, nodes, i, children, j, ...).</summary>
		public static StepPath NodePath(NodePlace place)
		{
			StepPath path = new StepPath("dialogs", place.Dialog, "nodes");
			for (int i = 0; i < place.Path.Length; i++)
			{
				path = i == 0 ? path.Child(place.Path[i]) : path.Child("children").Child(place.Path[i]);
			}
			return path;
		}

		private JSONArray Nodes(string dialog)
		{
			JSONNode nodes = draft.At(new StepPath("dialogs", dialog, "nodes"));
			return nodes != null && nodes.IsArray ? (JSONArray)nodes : null;
		}

		/// <summary>What heads a node's box: a line and who says it, or a reply, and whether it closes the dialog or jumps.</summary>
		public string NodeTitle(JSONNode node)
		{
			bool reply = FightWords.Text(node, "type") == "Response";
			List<string> parts = new List<string> { reply ? StudioText.Get("encounters.dialogs.reply") : StudioText.Get("encounters.dialogs.line_by", ("who", FightWords.Text(node, "who") ?? StudioText.Get("encounters.dialogs.no_one"))) };
			if (FightWords.Flag(node, "exit"))
			{
				parts.Add(StudioText.Get("encounters.dialogs.closes"));
			}
			string jump = FightWords.Text(node, "jumpTo");
			if (jump != null)
			{
				parts.Add(StudioText.Get("quest.node.jump_short", ("id", jump)));
			}
			if (node.HasKey("onChoose") || node.HasKey("onEnter") || node.HasKey("onAfter"))
			{
				parts.Add(StudioText.Get("encounters.dialogs.has_steps"));
			}
			return string.Join(" · ", parts);
		}

		private string NodeText(NodePlace place, JSONNode node)
		{
			string text = draft.Line(node.HasKey("text") ? node["text"] : null, WritingLanguage.Current) ?? draft.Line(node.HasKey("text") ? node["text"] : null, TextLanguages.English);
			return string.IsNullOrWhiteSpace(text) ? StudioText.Get("quest.node.no_text") : text.Replace('\n', ' ');
		}

		private void NodeCard(NodePlace place)
		{
			StepPath path = NodePath(place);
			JSONNode node = draft.At(path);
			if (node == null)
			{
				return;
			}
			bool reply = FightWords.Text(node, "type") == "Response";
			VerticalLayoutGroup card = WordsUi.Card(body, "Dialog node");
			UiAnchors.Register("encounter.dialog_node", card);
			WordsUi.Heading(card.transform, reply ? StudioText.Get("encounters.dialogs.reply_heading") : StudioText.Get("encounters.dialogs.line_heading"));
			Action<string, JSONNode> set = (key, value) =>
			{
				draft.SetAt(path.Child(key), value);
				FillBody();
			};
			if (!reply)
			{
				WordsUi.Note(card.transform, StudioText.Get("encounters.dialogs.who"));
				RoleField(card.transform, FightWords.Text(node, "who"), who => set("who", new JSONString(who)));
			}
			WordsUi.Note(card.transform, StudioText.Get("encounters.dialogs.text"));
			JSONNode text = node.HasKey("text") ? node["text"] : null;
			string shown = draft.Line(text, WritingLanguage.Current) ?? "";
			TMP_InputField field = WordsUi.TextBox(card.transform, StudioText.Get("encounters.dialogs.text_hint"), shown, null);
			field.name = "Node text";
			field.onEndEdit.AddListener(typed =>
			{
				if ((typed ?? "") == shown)
				{
					return;
				}
				if (text != null && text.IsObject && text.HasKey("loc") && WritingLanguage.Current != TextLanguages.English && text.HasKey("id"))
				{
					draft.SetText(draft.LineKey(text["id"].AsInt), WritingLanguage.Current, typed);
					FillBody();
					return;
				}
				JSONObject line = text != null && text.IsObject && text.HasKey("loc") ? (JSONObject)text.Clone() : draft.NewLine(reply ? "R" : "D", "");
				line["en"] = typed ?? "";
				set("text", line);
			});
			bool exit = FightWords.Flag(node, "exit");
			FlowLayout closes = WordsUi.Chips(card.transform, "Node exit");
			WordsUi.Choice(closes.transform, StudioText.Get("encounters.dialogs.then_closes"), exit, () => set("exit", new JSONBool(true))).name = "Closes";
			WordsUi.Choice(closes.transform, StudioText.Get("encounters.dialogs.then_goes_on"), !exit, () => set("exit", null)).name = "Goes on";
			List<string> ids = QuestLines.All(Nodes(place.Dialog), place.Dialog).Select(n => FightWords.Text(n.node, "id")).Where(i => !string.IsNullOrEmpty(i)).Distinct().ToList();
			if (ids.Count > 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("encounters.dialogs.jump"));
				string jump = FightWords.Text(node, "jumpTo");
				FlowLayout jumps = WordsUi.Chips(card.transform, "Node jumps");
				WordsUi.Choice(jumps.transform, StudioText.Get("encounters.dialogs.no_jump"), jump == null, () => set("jumpTo", null)).name = "No jump";
				foreach (string id in ids)
				{
					string to = id;
					WordsUi.Choice(jumps.transform, id, id == jump, () => set("jumpTo", new JSONString(to))).name = "Jump " + id;
				}
			}
			TMP_InputField idField = Ui.TextField(card.transform, StudioText.Get("encounters.dialogs.id_hint"), FightWords.Text(node, "id") ?? "", null);
			idField.name = "Node id";
			idField.onEndEdit.AddListener(typed =>
			{
				string now = (typed ?? "").Trim();
				set("id", now.Length == 0 ? null : new JSONString(now));
			});
			FlowLayout adds = WordsUi.Chips(card.transform, "Node adds");
			if (!reply)
			{
				WorkbenchUi.Small(adds.transform, StudioText.Get("encounters.dialogs.add_reply"), () => AddNode(place.Dialog, place, "Response"), ButtonKind.Plain, 180f, 38f).name = "Add a reply";
			}
			WorkbenchUi.Small(adds.transform, StudioText.Get("encounters.dialogs.add_next"), () => AddNode(place.Dialog, place, "Dialog"), ButtonKind.Plain, 200f, 38f).name = "Add a next line";
			WorkbenchUi.Small(adds.transform, StudioText.Get("quest.take_out"), () =>
			{
				draft.SetAt(path, null);
				pickedNode = null;
				FillBody();
			}, ButtonKind.Plain, 120f, 38f).name = "Take out node";
			foreach (string moment in new[] { reply ? "onChoose" : "onEnter", "onAfter" })
			{
				WordsUi.Heading(card.transform, FightWords.NodeMomentName(moment));
				StepList(card.transform, path.Child(moment).Child("steps"), 0);
			}
		}
	}
}
