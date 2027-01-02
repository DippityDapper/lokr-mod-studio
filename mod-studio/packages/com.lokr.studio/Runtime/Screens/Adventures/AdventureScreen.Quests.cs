using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Adventures;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The adventure screen's quest groups, nodes and Advanced sections, and its seed preview.</summary>
	public sealed partial class AdventureScreen
	{
		/// <summary>The seed preview's number box's width, narrow enough that its row keeps the word Seed on one line beside its two buttons in the side column.</summary>
		public const float SeedFieldWidth = 84f;

		private string newGroup = "";

		private int previewSeed = 1;

		private RectTransform previewLines;

		/// <summary>Picks a quest group in Quest groups (null: none), shown first.</summary>
		public void PickGroup(string group)
		{
			pickedGroup = group != null && draft.Groups.Contains(group) ? group : null;
			if (section == "groups")
			{
				FillBody();
			}
		}

		/// <summary>Picks a node in Nodes (null: none), shown first.</summary>
		public void PickNode(string node)
		{
			pickedNode = node != null && draft.Nodes.Contains(node) ? node : null;
			if (section == "nodes")
			{
				FillBody();
			}
		}

		/// <summary>Makes a quest group of a name and picks it; whether it was made.</summary>
		public bool MakeGroup(string name)
		{
			if (!draft.AddGroup(name))
			{
				Say(StudioText.Get("adventure.said.group_taken", ("group", (name ?? "").Trim())), true);
				return false;
			}
			newGroup = "";
			Say(StudioText.Get("adventure.said.group_made", ("group", name.Trim())));
			StudioEvents.Raise("adventure.group_made", ("group", name.Trim()));
			PickGroup(name.Trim());
			return true;
		}

		/// <summary>Adds a quest to a quest group (as the catalogue's Add does) and says so; whether it was added.</summary>
		public bool AddToGroup(string group, string quest)
		{
			if (draft.AddToGroup(group, new[] { quest }) == 0)
			{
				return false;
			}
			Say(StudioText.Get("adventure.said.quest_added", ("quest", AdventureWords.Named(quest, Catalogue)), ("group", group)));
			StudioEvents.Raise("adventure.group_quest_added", ("group", group), ("quest", quest));
			FillBody();
			return true;
		}

		/// <summary>Gives a node a quest it always gets and says so (null: none, it draws).</summary>
		public bool Force(string node, string quest)
		{
			if (!draft.SetNodeForced(node, quest))
			{
				return false;
			}
			Say(quest == null ? StudioText.Get("adventure.said.unforced", ("node", node)) : StudioText.Get("adventure.said.forced", ("node", node), ("quest", AdventureWords.Named(quest, Catalogue))));
			if (quest != null)
			{
				StudioEvents.Raise("adventure.node_forced", ("node", node), ("quest", quest));
			}
			FillBody();
			return true;
		}

		private void GroupsSection()
		{
			VerticalLayoutGroup make = WordsUi.Card(body, "New group");
			WordsUi.Heading(make.transform, StudioText.Get("adventure.groups.heading"));
			WordsUi.Note(make.transform, StudioText.Get("adventure.groups.note"));
			HorizontalLayoutGroup row = Ui.Row(make.transform, 8f, null, "New group row");
			row.childAlignment = TextAnchor.MiddleLeft;
			TMP_InputField name = RunSetupUi.Field(row.transform, StudioText.Get("adventure.groups.name_hint"), newGroup, -1f, typed => newGroup = typed ?? "");
			name.name = "New group name";
			UiAnchors.Register("adventure.group_name", name);
			UiAnchors.Register("adventure.group_make", RunSetupUi.Small(row.transform, StudioText.Get("adventure.groups.make"), () => MakeGroup(newGroup), ButtonKind.Primary, 120f)).name = "Make the group";
			if (pickedGroup != null && draft.Groups.Contains(pickedGroup))
			{
				GroupCard(pickedGroup);
			}
			VerticalLayoutGroup all = WordsUi.Card(body, "Groups");
			WordsUi.Heading(all.transform, StudioText.Plural("adventure.groups.count", draft.Groups.Count));
			WordsUi.Note(all.transform, StudioText.Get("adventure.groups.default", ("group", draft.DefaultGroup ?? ""), ("emergent", draft.EmergentGroup ?? "")));
			bool anchored = false;
			foreach (string group in draft.Groups)
			{
				string shown = group;
				int nodes = draft.Nodes.Count(n => (draft.Node(n).Group ?? draft.DefaultGroup) == group && draft.Node(n).Forced == null);
				HorizontalLayoutGroup groupRow = RunSetupUi.CardRow(all.transform, group, StudioText.Get("adventure.groups.line", ("quests", StudioText.Plural("adventure.groups.line_quests", draft.GroupQuests(group).Count)), ("nodes", StudioText.Plural("adventure.groups.line_nodes", nodes))), out VerticalLayoutGroup card);
				card.name = "Group " + group;
				RunSetupUi.Chosen(card, group == pickedGroup);
				ThemedButton open = RunSetupUi.Small(groupRow.transform, StudioText.Get("common.open"), () => PickGroup(shown), ButtonKind.Plain, 100f);
				open.name = "Open group " + group;
				if (!anchored)
				{
					UiAnchors.Register("adventure.group_open", open);
					anchored = true;
				}
			}
		}

		private void GroupCard(string group)
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Group " + group);
			UiAnchors.Register("adventure.group", card);
			WordsUi.Heading(card.transform, StudioText.Get("adventure.groups.picked", ("group", group)));
			HorizontalLayoutGroup rename = Ui.Row(card.transform, 8f, null, "Rename");
			rename.childAlignment = TextAnchor.MiddleLeft;
			TMP_InputField field = RunSetupUi.Field(rename.transform, StudioText.Get("adventure.groups.name_hint"), group, -1f);
			field.name = "Group name";
			field.onEndEdit.AddListener(text =>
			{
				string renamed = (text ?? "").Trim();
				if (renamed != group && draft.RenameGroup(group, renamed))
				{
					pickedGroup = renamed;
					FillBody();
				}
			});
			FlowLayout buttons = WordsUi.Chips(card.transform, "Group buttons");
			UiAnchors.Register("adventure.group_add", WorkbenchUi.Small(buttons.transform, StudioText.Get("adventure.groups.add"), () => PickQuests(StudioText.Get("adventure.groups.add_title", ("group", group)), StudioText.Get("adventure.groups.add_text"), draft.GroupQuests(group), picked => AddToGroup(group, picked), true), ButtonKind.Primary, 160f, 40f)).name = "Add quests";
			WorkbenchUi.Small(buttons.transform, StudioText.Get("adventure.groups.remove"), () =>
			{
				if (draft.RemoveGroup(group))
				{
					Say(StudioText.Get("adventure.said.group_removed", ("group", group)));
					pickedGroup = null;
					FillBody();
				}
			}, ButtonKind.Danger, 160f, 40f).name = "Take the group out";
			List<string> quests = draft.GroupQuests(group);
			if (quests.Count > 0)
			{
				WordsUi.Note(card.transform, StudioText.Plural("adventure.groups.quests", quests.Count));
			}
			QuestRows(card.transform, quests, gone =>
			{
				draft.RemoveFromGroup(group, gone);
				FillBody();
			});
		}

		/// <summary>A node's settings in words: the group it draws from, its extra quests, its forced quest.</summary>
		public string NodeWords(string node)
		{
			AdventureNode settings = draft.Node(node);
			if (settings == null)
			{
				return StudioText.Get("adventure.nodes.not_named");
			}
			if (settings.Forced != null)
			{
				return StudioText.Get("adventure.nodes.words_forced", ("quest", AdventureWords.Named(settings.Forced, Catalogue)));
			}
			string group = settings.Group ?? draft.DefaultGroup;
			return settings.Quests.Count == 0 ? StudioText.Get("adventure.nodes.words_group", ("group", group ?? "")) : StudioText.Plural("adventure.nodes.words_group_extra", settings.Quests.Count, ("group", group ?? ""));
		}

		private void NodesSection()
		{
			VerticalLayoutGroup head = WordsUi.Card(body, "Nodes heading");
			WordsUi.Heading(head.transform, StudioText.Plural("adventure.nodes.count", draft.Nodes.Count));
			WordsUi.Note(head.transform, StudioText.Get("adventure.nodes.note", ("map", draft.Map ?? "")));
			List<string> missing = MapNodes(true).Where(n => !draft.Nodes.Contains(n)).ToList();
			ThemedButton add = UiAnchors.Register("adventure.node_add", WorkbenchUi.Small(Buttons(head.transform, "Node buttons"), StudioText.Get("adventure.nodes.add"), () => PickMapNode(StudioText.Get("adventure.nodes.add_title"), true, picked =>
			{
				if (draft.AddNode(picked))
				{
					Say(StudioText.Get("adventure.said.node_added", ("node", picked)));
					PickNode(picked);
				}
			}, draft.Nodes), ButtonKind.Plain, 180f, 40f));
			add.name = "Add a node";
			add.interactable = missing.Count > 0;
			Ui.WhyDisabled(add, () => StudioText.Sentence(StudioText.Get("adventure.nodes.all_named")));
			if (pickedNode != null && draft.Nodes.Contains(pickedNode))
			{
				NodeCard(pickedNode);
			}
			VerticalLayoutGroup all = WordsUi.Card(body, "Nodes");
			HashSet<string> onMap = new HashSet<string>(MapNodes(true));
			bool anchored = false;
			foreach (string node in draft.Nodes)
			{
				string shown = node;
				string words = onMap.Count > 0 && !onMap.Contains(node) ? StudioText.Get("adventure.nodes.off_map", ("words", NodeWords(node))) : NodeWords(node);
				HorizontalLayoutGroup row = RunSetupUi.CardRow(all.transform, node, words, out VerticalLayoutGroup card);
				card.name = "Node " + node;
				RunSetupUi.Chosen(card, node == pickedNode);
				ThemedButton open = RunSetupUi.Small(row.transform, StudioText.Get("common.open"), () => PickNode(shown), ButtonKind.Plain, 100f);
				open.name = "Open node " + node;
				if (!anchored || node == draft.BossNode)
				{
					UiAnchors.Register("adventure.node_open", open);
					anchored = true;
				}
			}
		}

		private void NodeCard(string node)
		{
			AdventureNode settings = draft.Node(node);
			VerticalLayoutGroup card = WordsUi.Card(body, "Node " + node);
			UiAnchors.Register("adventure.node", card);
			WordsUi.Heading(card.transform, StudioText.Get("adventure.nodes.picked", ("node", node)));
			if (node == draft.StartNode || node == draft.BossNode)
			{
				WordsUi.Note(card.transform, node == draft.StartNode ? StudioText.Get("adventure.nodes.is_start") : StudioText.Get("adventure.nodes.is_boss"));
			}
			WordsUi.Note(card.transform, StudioText.Get("adventure.nodes.forced"));
			UiAnchors.Register("adventure.node_forced", NodeRow(card.transform, settings.Forced == null ? StudioText.Get("adventure.nodes.forced_none") : AdventureWords.Named(settings.Forced, Catalogue), () => PickQuests(StudioText.Get("adventure.nodes.forced_title", ("node", node)), StudioText.Get("adventure.nodes.forced_text"), new[] { settings.Forced }, picked => Force(node, picked), false), "Pick the forced quest"));
			if (settings.Forced != null)
			{
				WorkbenchUi.Small(Buttons(card.transform, "Forced buttons"), StudioText.Get("adventure.nodes.unforce"), () => Force(node, null), ButtonKind.Plain, 200f, 40f).name = "No forced quest";
				WordsUi.Note(card.transform, StudioText.Get("adventure.nodes.forced_note"));
			}
			WordsUi.Note(card.transform, StudioText.Get("adventure.nodes.group"));
			GroupChips(card.transform, settings.Group, true, picked =>
			{
				draft.SetNodeGroup(node, picked);
				FillBody();
			}, "Node group");
			WordsUi.Note(card.transform, StudioText.Get("adventure.nodes.extra"));
			QuestRows(card.transform, settings.Quests, gone =>
			{
				draft.SetNodeQuests(node, draft.Node(node).Quests.Where(q => q != gone));
				FillBody();
			});
			WorkbenchUi.Small(Buttons(card.transform, "Extra buttons"), StudioText.Get("adventure.nodes.add_extra"), () => PickQuests(StudioText.Get("adventure.nodes.extra_title", ("node", node)), StudioText.Get("adventure.nodes.extra_text"), draft.Node(node).Quests, picked =>
			{
				draft.SetNodeQuests(node, draft.Node(node).Quests.Concat(new[] { picked }));
				FillBody();
			}, true), ButtonKind.Plain, 200f, 40f).name = "Add extra quests";
			WordsUi.Note(card.transform, StudioText.Get("adventure.nodes.emergent"));
			GroupChips(card.transform, settings.EmergentGroup, true, picked =>
			{
				draft.SetNodeEmergentGroup(node, picked);
				FillBody();
			}, "Node emergent group");
			WordsUi.Note(card.transform, StudioText.Get("adventure.nodes.tags"));
			TMP_InputField tags = RunSetupUi.Field(card.transform, StudioText.Get("adventure.nodes.tags_hint"), string.Join(StudioText.Get("common.list_separator"), settings.Tags), -1f);
			tags.name = "Node tags";
			tags.onEndEdit.AddListener(text => draft.SetNodeTags(node, (text ?? "").Split(',').Select(t => t.Trim())));
			WorkbenchUi.Small(Buttons(card.transform, "Remove node"), StudioText.Get("adventure.nodes.remove"), () =>
			{
				if (draft.RemoveNode(node))
				{
					Say(StudioText.Get("adventure.said.node_removed", ("node", node)));
					pickedNode = null;
					FillBody();
				}
			}, ButtonKind.Danger, 200f, 40f).name = "Take the node out";
		}

		private void AdvancedSection()
		{
			VerticalLayoutGroup generation = WordsUi.Card(body, "Map generation");
			UiAnchors.Register("adventure.generation", generation);
			WordsUi.Heading(generation.transform, StudioText.Get("adventure.advanced.generation"));
			Ui.Text(generation.transform, AdventureWords.MapGeneration(draft.MapGeneration), WordsUi.TextSize, true, "text").name = "Map generation words";
			WordsUi.Note(generation.transform, StudioText.Get("adventure.advanced.generation_note"));
			string text = CharacterJson.Missing(draft.MapGeneration) ? "" : CharacterJson.Write(draft.MapGeneration);
			CodeBox.Make(generation.transform, new CodeBoxOptions
			{
				Language = CodeLanguage.Json,
				Text = text,
				Title = StudioText.Get("adventure.advanced.generation"),
				LeastLines = 4,
				MostHeight = 380f,
				Apply = typed =>
				{
					string why = draft.SetMapGeneration(typed);
					if (why == null)
					{
						FillBody();
					}
					return why;
				}
			}).name = "Map generation JSON";
			VerticalLayoutGroup entry = WordsUi.Card(body, "Entry file");
			WordsUi.Heading(entry.transform, StudioText.Get("adventure.advanced.entry", ("file", Relative(draft.EntryPath))));
			WordsUi.Note(entry.transform, draft.ChangesGame ? StudioText.Get("adventure.advanced.patch_note") : StudioText.Get("adventure.advanced.entry_note"));
			CodeBox.Make(entry.transform, new CodeBoxOptions
			{
				Language = CodeLanguage.Json,
				Text = CharacterJson.Write(draft.Entry),
				Title = StudioText.Get("adventure.advanced.entry", ("file", Relative(draft.EntryPath))),
				LeastLines = 4,
				MostHeight = 380f,
				Apply = typed =>
				{
					string why = draft.SetEntryJson(typed);
					if (why == null)
					{
						FillBody();
					}
					return why;
				}
			}).name = "Entry JSON";
			VerticalLayoutGroup assigner = WordsUi.Card(body, "Assigner file");
			UiAnchors.Register("adventure.assigner_json", assigner);
			WordsUi.Heading(assigner.transform, StudioText.Get("adventure.advanced.assigner", ("file", Relative(draft.AssignerPath))));
			WordsUi.Note(assigner.transform, StudioText.Get("adventure.advanced.assigner_note"));
			CodeBox.Make(assigner.transform, new CodeBoxOptions
			{
				Language = CodeLanguage.Json,
				Text = CharacterJson.Write(draft.AssignerFile),
				Title = StudioText.Get("adventure.advanced.assigner", ("file", Relative(draft.AssignerPath))),
				LeastLines = 6,
				MostHeight = 520f,
				Apply = typed =>
				{
					string why = draft.SetAssignerJson(typed);
					if (why == null)
					{
						FillBody();
					}
					return why;
				}
			}).name = "Assigner JSON";
			if (draft.ChangesGame)
			{
				VerticalLayoutGroup patch = WordsUi.Card(body, "Patches");
				WordsUi.Heading(patch.transform, StudioText.Get("adventure.advanced.patches"));
				Ui.Text(patch.transform, StudioText.Get("adventure.advanced.patch_entry", ("text", draft.EntryText() ?? StudioText.Get("adventure.advanced.patch_nothing"))), WordsUi.NoteSize, false, "text").name = "Entry patch";
				Ui.Text(patch.transform, StudioText.Get("adventure.advanced.patch_assigner", ("text", draft.AssignerText() ?? StudioText.Get("adventure.advanced.patch_nothing"))), WordsUi.NoteSize, false, "text").name = "Assigner patch";
			}
		}

		private void PreviewCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Preview a seed");
			UiAnchors.Register("adventure.preview_card", card);
			WordsUi.Heading(card.transform, StudioText.Get("adventure.side.preview"));
			WordsUi.Note(card.transform, StudioText.Get("adventure.side.preview_note"));
			HorizontalLayoutGroup row = Ui.Row(card.transform, 8f, null, "Seed row");
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI label = Ui.Text(row.transform, StudioText.Get("adventure.side.seed"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			label.name = "Seed label";
			label.enableWordWrapping = false;
			Ui.Size(label).minWidth = label.GetPreferredValues(label.text).x;
			TMP_InputField seed = RunSetupUi.NumberField(row.transform, StudioText.Get("adventure.side.seed_hint"), previewSeed.ToString(System.Globalization.CultureInfo.InvariantCulture), SeedFieldWidth);
			seed.name = "Seed";
			seed.onEndEdit.AddListener(text => previewSeed = RunSetupUi.Number(text) ?? previewSeed);
			ThemedButton preview = UiAnchors.Register("adventure.preview", WorkbenchUi.Small(row.transform, StudioText.Get("adventure.side.preview_button"), () => Preview(previewSeed), ButtonKind.Plain, 120f, 42f));
			preview.name = "Preview";
			PreviewInGameButton(row.transform);
			previewLines = (RectTransform)Ui.Column(card.transform, 4f, null, "Preview lines").transform;
			FillPreview();
			PreviewInGameLines(card.transform);
		}

		/// <summary>The seed previewed last and its layout (each node's quest and why), or null.</summary>
		public SeedLayout Previewed { get; private set; }

		/// <summary>Lays a seed's quests out by the game's own draw (SeedPreview) and shows each node's quest and why; the layout, or null when the game's draw can't run.</summary>
		public SeedLayout Preview(int seed)
		{
			previewSeed = seed;
			Previewed = SeedPreview.Of(this, seed);
			FillPreview();
			if (Previewed != null)
			{
				StudioEvents.Raise("adventure.previewed", ("adventure", draft.Id), ("seed", seed.ToString(System.Globalization.CultureInfo.InvariantCulture)));
			}
			return Previewed;
		}

		private void FillPreview()
		{
			if (previewLines == null)
			{
				return;
			}
			Clear(previewLines);
			if (Previewed == null)
			{
				return;
			}
			if (Previewed.Problem != null)
			{
				Ui.Text(previewLines, StudioText.Sentence(Previewed.Problem), WordsUi.TextSize, false, "error").name = "Preview problem";
				return;
			}
			WordsUi.Note(previewLines, StudioText.Get("adventure.preview.heading", ("seed", Previewed.Seed), ("nodes", Previewed.Lines.Count)));
			foreach (SeedLine line in Previewed.Lines)
			{
				Ui.Text(previewLines, StudioText.Get("adventure.preview.line", ("node", line.Node), ("quest", AdventureWords.Named(line.Quest, Catalogue)), ("why", line.Words)), WordsUi.NoteSize, false, line.Default ? "muted" : "text").name = "Preview " + line.Node;
			}
			if (Previewed.GlobalQuests.Count > 0)
			{
				WordsUi.Note(previewLines, StudioText.Get("adventure.preview.globals", ("quests", string.Join(StudioText.Get("common.list_separator"), Previewed.GlobalQuests.Select(q => AdventureWords.Named(q, Catalogue))))));
			}
		}
	}
}
