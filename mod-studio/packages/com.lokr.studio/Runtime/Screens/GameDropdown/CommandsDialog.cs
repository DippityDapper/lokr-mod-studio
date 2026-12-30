using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The game's commands (E5, the Game panel's Commands; docs/link.md, protocol 4): what the running game's developer menu and the mods' panels can do, asked of the game (commands) and listed by section (chips: every section, the developer menu's first, then the commands on no panel), searched by their words, each row its words and line with its tags (changes your save, a cheat) and, when it works elsewhere, where; a row picked shows its values (its pickers filled with the game's choices for the screen now, number boxes, on or off, words) and Run, which runs it in the game as the menu does (runCommand) and says its result's words or, in plain words, why not; the game's context line and whether the session is cheated above. Without a game, or with a game older than Mod Studio, it says so.</summary>
	public sealed class CommandsDialog : StudioPage
	{
		/// <summary>The dialog's width, in canvas units.</summary>
		public const float Width = 1180f;

		/// <summary>The commands list's height, in canvas units.</summary>
		public const float ListHeight = 400f;

		/// <summary>The width of the list's column, in canvas units.</summary>
		public const float ListWidth = 560f;

		/// <summary>The section chip that shows every row.</summary>
		public const string Every = "";

		/// <summary>The section of the commands on no panel.</summary>
		public const string Unlisted = "unlisted";

		private readonly Dictionary<string, JSONNode> values = new Dictionary<string, JSONNode>(StringComparer.Ordinal);

		private StudioApp app;

		private GameLink link;

		private GameCommands listing;

		private string why;

		private bool asking;

		private bool running;

		private string section = Every;

		private string search = "";

		private string chosen;

		private string said;

		private bool saidProblem;

		private string askedAt;

		private RectTransform detail;

		private TextMeshProUGUI gameLine;

		private RectTransform popLayer;

		private Popover popover;

		private Action follow;

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("commands.title");

		/// <summary>The game's commands as it last listed them, or null.</summary>
		public GameCommands Listing => listing;

		/// <summary>The row picked (its key in the list), or null.</summary>
		public string Chosen => chosen;

		/// <summary>What the dialog said last under Run (a result, or why not), or null.</summary>
		public string Said => said;

		/// <summary>Why the list couldn't be had (no game, an older game, a refusal), or null.</summary>
		public string Why => why;

		/// <summary>The rows the list shows now (the section picked, searched), as the list's items.</summary>
		public IReadOnlyList<PickerItem> Shown { get; private set; } = new PickerItem[0];

		/// <summary>Opens the dialog over the program's page.</summary>
		public static void Open(StudioApp app)
		{
			app.ShowDialog(new CommandsDialog());
		}

		/// <summary>Lays out the heading (Ask again, Close), what it does, the game's line (or why there are no commands: no game, an older game, the game being asked), then the sections' chips, the search and its rows beside the row picked; asks the game for its commands when it hasn't yet.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			link = app.Link;
			Follow();
			panel.sizeDelta = new Vector2(Width, panel.sizeDelta.y);
			HorizontalLayoutGroup head = Ui.Row(panel, 12f);
			TextMeshProUGUI heading = Ui.Text(head.transform, Title, 34f, true);
			Ui.Size(heading, flexibleWidth: 1f);
			ThemedButton again = Ui.Button(head.transform, StudioText.Get("commands.ask_again"), () => Ask(true), ButtonKind.Plain, 170f);
			again.name = "Ask again";
			again.interactable = link != null && link.Connected && !asking;
			Ui.Button(head.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 150f);
			RunSetupUi.Note(panel, StudioText.Get("commands.intro"));
			bool connected = link != null && link.Connected;
			if (!connected)
			{
				listing = null;
			}
			else if (listing == null && why == null && !asking)
			{
				Ask(false);
			}
			if (listing == null)
			{
				string notice = !connected ? StudioText.Sentence(FightDialog.NoGame(app)) : why ?? StudioText.Get("commands.asking");
				bool problem = !connected || why != null;
				Ui.Text(panel, notice, Ui.BodySize - 2f, problem, problem ? "error" : "muted").name = "Commands notice";
			}
			else
			{
				gameLine = Ui.Text(panel, GameLine(), Ui.BodySize - 4f, false, "muted");
				gameLine.name = "Commands game line";
			}
			FlowLayout chips = AdvancedFields.Chips(panel, Sections().Select(s => (s.title, s.key == section, (Action)(() =>
			{
				section = s.key;
				app.ShowDialog(this);
			}))), 16f);
			chips.name = "Commands sections";
			HorizontalLayoutGroup body = Ui.Row(panel, 20f, null, "Commands body");
			body.childAlignment = TextAnchor.UpperLeft;
			VerticalLayoutGroup left = Ui.Column(body.transform, 6f, null, "Commands list");
			LayoutElement leftSize = Ui.Size(left, ListWidth, -1f, 0f);
			leftSize.minWidth = ListWidth;
			List<PickerItem> items = Items(section);
			SearchList list = SearchList.Build(left.transform, StudioText.Get("commands.search"), items, ListHeight, Tags, picked =>
			{
				chosen = picked.Id;
				said = null;
				values.Clear();
				FillDetail();
			}, chosen);
			list.Field.text = search;
			list.Field.onValueChanged.AddListener(typed =>
			{
				search = typed;
				Shown = list.Shown;
			});
			Shown = list.Shown;
			LayoutElement listSize = left.GetComponentInChildren<ScrollRect>().GetComponent<LayoutElement>();
			listSize.minHeight = ListHeight;
			UiAnchors.Register("commands.list", list.Field);
			VerticalLayoutGroup right = Ui.Column(body.transform, 8f, null, "Commands chosen");
			Ui.Size(right, flexibleWidth: 1f).minWidth = 0f;
			detail = (RectTransform)right.transform;
			popLayer = Ui.Node("Popovers", panel);
			popLayer.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			Ui.Stretch(popLayer);
			FillDetail();
		}

		/// <summary>The game's line: where it is in the panels' words, and whether the session is cheated.</summary>
		private string GameLine()
		{
			if (listing == null)
			{
				return "";
			}
			string line = StudioText.Get("commands.game_line", ("context", listing.Context.Length > 0 ? listing.Context : CommandWords.Place(listing.Place)));
			return listing.Cheated ? StudioText.Get("common.two_sentences", ("first", line), ("second", StudioText.Get("commands.cheated"))) : line;
		}

		/// <summary>The sections' chips: every row, each section (the developer menu's first, another panel's with its title), the commands on no panel when there are any.</summary>
		public List<(string key, string title)> Sections()
		{
			List<(string, string)> chips = new List<(string, string)> { (Every, StudioText.Get("commands.section.every")) };
			if (listing == null)
			{
				return chips;
			}
			foreach (CommandSection one in listing.Sections.Where(s => s.Rows.Count > 0))
			{
				chips.Add((Key(one), one.Panel == GameCommands.DevMenu ? one.Title : StudioText.Get("commands.section.in_panel", ("panel", one.PanelTitle), ("section", one.Title))));
			}
			if (listing.Unlisted.Count > 0)
			{
				chips.Add((Unlisted, StudioText.Get("commands.section.unlisted")));
			}
			return chips;
		}

		/// <summary>The rows of a section (every section's, then the commands on no panel, for Every) as the list's items, those that work where the game is first: each its words, its line with where it works when that isn't here, its key the section's and the row's.</summary>
		public List<PickerItem> Items(string key)
		{
			List<PickerItem> items = new List<PickerItem>();
			if (listing == null)
			{
				return items;
			}
			foreach (CommandSection one in listing.Sections.Where(s => key == Every || Key(s) == key))
			{
				foreach (CommandRow row in one.Rows)
				{
					items.Add(Item(Key(one) + "|" + row.Key, row, one.Title));
				}
			}
			if (key == Every || key == Unlisted)
			{
				foreach (CommandInfo command in listing.Unlisted)
				{
					items.Add(Item(Unlisted + "|" + command.Id, RowOf(command), StudioText.Get("commands.section.unlisted")));
				}
			}
			return items.Select((item, index) => (item, index)).OrderBy(e => Find(e.item.Id).row?.Here == true ? 0 : 1).ThenBy(e => e.index).Select(e => e.item).ToList();
		}

		/// <summary>A row as an item of the list: its words, its line (and where it works, when not here).</summary>
		private PickerItem Item(string id, CommandRow row, string sectionTitle)
		{
			string detailWords = row.Description;
			if (!row.Here)
			{
				string where = CommandWords.Where(row.Where);
				detailWords = detailWords.Length > 0 ? StudioText.Get("commands.line_elsewhere", ("line", detailWords), ("where", where)) : StudioText.Get("commands.works_on", ("where", where));
			}
			return new PickerItem { Id = id, Name = row.Words.Length > 0 ? row.Words : row.Command, Detail = detailWords, Also = row.Command + " " + sectionTitle };
		}

		/// <summary>A row's tags beside its card in the list: changes your save, a cheat.</summary>
		private void Tags(HorizontalLayoutGroup row, PickerItem item)
		{
			(CommandRow picked, CommandInfo command) = Find(item.Id);
			string tags = CommandWords.Tags(command, picked != null && picked.ChangesSave);
			if (tags.Length == 0)
			{
				return;
			}
			TextMeshProUGUI tag = Ui.Text(row.transform, tags, Ui.BodySize - 7f, true, "slotStatus", TextAlignmentOptions.MidlineRight);
			tag.enableWordWrapping = false;
			tag.name = "Tags";
		}

		/// <summary>Lays out the row picked in the right column: its words, its line, its tags and where it works, each value it takes (a picker of the game's choices, a number box, on or off, words), Run and what the game said; that nothing is picked yet otherwise.</summary>
		public void FillDetail()
		{
			if (detail == null)
			{
				return;
			}
			RunSetupUi.Clear(detail);
			(CommandRow row, CommandInfo command) = Find(chosen);
			if (row == null)
			{
				Ui.Text(detail, listing == null ? "" : StudioText.Get("commands.pick_one"), Ui.BodySize - 2f, false, "muted");
				return;
			}
			Ui.Text(detail, row.Words.Length > 0 ? row.Words : row.Command, 26f, true, "text").name = "Command words";
			if (row.Description.Length > 0)
			{
				Ui.Text(detail, row.Description, Ui.BodySize - 4f, false, "muted");
			}
			string tags = CommandWords.Tags(command, row.ChangesSave);
			Ui.Text(detail, tags.Length > 0 ? StudioText.Get("commands.tags_where", ("tags", tags), ("where", CommandWords.Where(row.Where))) : StudioText.Get("commands.where", ("where", CommandWords.Where(row.Where))), Ui.BodySize - 6f, false, row.ChangesSave || command != null && command.Cheat ? "slotStatus" : "muted").name = "Command tags";
			if (row.Problem != null)
			{
				Ui.Text(detail, StudioText.Get("commands.problem", ("problem", row.Problem)), Ui.BodySize - 4f, false, "error");
			}
			foreach (CommandParameterInfo parameter in command?.Parameters.Where(p => !row.Args.ContainsKey(p.Name)) ?? Enumerable.Empty<CommandParameterInfo>())
			{
				ValueField(row, parameter);
			}
			HorizontalLayoutGroup buttons = Ui.Row(detail, 12f, null, "Run row");
			buttons.childAlignment = TextAnchor.MiddleLeft;
			string off = RunWhyNot(row, command);
			ThemedButton run = Ui.Button(buttons.transform, StudioText.Get("commands.run"), Run, ButtonKind.Go, 150f);
			run.name = "Run";
			run.interactable = off == null && !running;
			Ui.WhyDisabled(run, () => RunWhyNot(row, command));
			UiAnchors.Register("commands.run", run);
			TextMeshProUGUI note = Ui.Text(buttons.transform, off ?? "", Ui.BodySize - 6f, false, "muted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(note, flexibleWidth: 1f).minWidth = 0f;
			if (!string.IsNullOrEmpty(said))
			{
				Ui.Text(detail, said, Ui.BodySize - 2f, true, saidProblem ? "error" : "text").name = "Commands answer";
			}
		}

		/// <summary>Why Run can't be used for a row now (the game asked, a choice not picked, it works elsewhere), or null.</summary>
		private string RunWhyNot(CommandRow row, CommandInfo command)
		{
			if (running)
			{
				return StudioText.Get("commands.running");
			}
			if (!row.Here)
			{
				return StudioText.Get("commands.not_here", ("where", CommandWords.Where(row.Where)), ("place", CommandWords.Place(listing?.Place)));
			}
			CommandParameterInfo missing = command?.Parameters.FirstOrDefault(p => p.Kind == CommandParameterInfo.Choice && !row.Args.ContainsKey(p.Name) && p.Default == null && !values.ContainsKey(p.Name));
			return missing != null ? StudioText.Get("commands.pick_first", ("value", missing.Words.Length > 0 ? missing.Words : missing.Name)) : null;
		}

		/// <summary>A value's field: a choice's picker (its words now, a popover listing the game's choices with a search), a number box (its range said), on or off chips, or words.</summary>
		private void ValueField(CommandRow row, CommandParameterInfo parameter)
		{
			HorizontalLayoutGroup line = Ui.Row(detail, 10f, null, "Value " + parameter.Name);
			line.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI label = Ui.Text(line.transform, parameter.Words.Length > 0 ? parameter.Words : parameter.Name, 19f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(label, 140f, 42f).minWidth = 140f;
			JSONNode now = values.TryGetValue(parameter.Name, out JSONNode set) ? set : parameter.Default;
			switch (parameter.Kind)
			{
				case CommandParameterInfo.Choice:
				{
					List<CommandChoice> choices = listing.ChoicesFor(row, parameter);
					string value = now?.Value;
					string words = value == null ? StudioText.Get("commands.pick", ("value", parameter.Words.Length > 0 ? parameter.Words : parameter.Name)) : choices.FirstOrDefault(c => c.Value == value)?.Text ?? value;
					ThemedButton pick = WorkbenchUi.Small(line.transform, words, null, ButtonKind.Plain, 220f, 40f);
					pick.name = "Pick " + parameter.Name;
					pick.label.overflowMode = TextOverflowModes.Ellipsis;
					pick.label.enableWordWrapping = false;
					LayoutElement pickSize = pick.GetComponent<LayoutElement>();
					pickSize.preferredWidth = 220f;
					pickSize.minWidth = 220f;
					pickSize.flexibleWidth = 0f;
					pick.onClick.AddListener(() => OpenPicker((RectTransform)pick.transform, parameter, choices));
					pick.interactable = choices.Count > 0;
					Ui.WhyDisabled(pick, () => StudioText.Get("commands.no_choices"));
					Aside(line.transform, StudioText.Plural("commands.choices", choices.Count));
					break;
				}
				case CommandParameterInfo.Toggle:
				{
					bool on = now != null && now.AsBool;
					AdvancedFields.Chips(line.transform, new[] { (StudioText.Get("hooks.default.on"), true), (StudioText.Get("hooks.default.off"), false) }.Select(c => (c.Item1, c.Item2 == on, (Action)(() =>
					{
						values[parameter.Name] = c.Item2;
						FillDetail();
					}))), 16f);
					break;
				}
				case CommandParameterInfo.Number:
				{
					RunSetupUi.NumberField(line.transform, Range(parameter), now?.Value ?? "", 160f, typed =>
					{
						if (double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
						{
							values[parameter.Name] = number;
						}
						else
						{
							values.Remove(parameter.Name);
						}
					}).name = "Number " + parameter.Name;
					Aside(line.transform, Range(parameter));
					break;
				}
				default:
					RunSetupUi.Field(line.transform, "", now?.Value ?? "", 300f, typed => values[parameter.Name] = typed).name = "Words " + parameter.Name;
					break;
			}
			Ui.Space(line.transform);
		}

		/// <summary>A short note beside a value's field, on one line, never squeezed narrower than its words.</summary>
		private static void Aside(Transform line, string words)
		{
			TextMeshProUGUI note = Ui.Text(line, words, Ui.BodySize - 6f, false, "muted", TextAlignmentOptions.MidlineLeft);
			note.enableWordWrapping = false;
			Ui.Size(note).minWidth = note.preferredWidth;
		}

		/// <summary>A number's range in words ("1 to 999, steps of 1").</summary>
		private static string Range(CommandParameterInfo parameter)
		{
			string least = parameter.Min.HasValue ? parameter.Min.Value.ToString("0.##", CultureInfo.InvariantCulture) : "";
			string most = parameter.Max.HasValue ? parameter.Max.Value.ToString("0.##", CultureInfo.InvariantCulture) : "";
			string range = least.Length > 0 && most.Length > 0 ? StudioText.Get("commands.range", ("least", least), ("most", most)) : StudioText.Get("commands.any_number");
			return parameter.Step.HasValue && parameter.Step.Value > 0 ? StudioText.Get("commands.range_step", ("range", range), ("step", parameter.Step.Value.ToString("0.##", CultureInfo.InvariantCulture))) : range;
		}

		/// <summary>Opens a value's picker: a popover with a search over the game's choices; picking one sets it.</summary>
		public void OpenPicker(RectTransform under, CommandParameterInfo parameter, IReadOnlyList<CommandChoice> choices)
		{
			popover?.Close();
			List<PickerItem> items = choices.Select(c => new PickerItem { Id = c.Value, Name = c.Text, Detail = c.Text == c.Value ? "" : c.Value, Also = c.Value }).ToList();
			popover = Popover.Show(popLayer, under, parameter.Words.Length > 0 ? parameter.Words : parameter.Name, (pop, holder) =>
			{
				SearchList list = SearchList.Build(holder, StudioText.Get("commands.search_choices"), items, 300f, null, picked =>
				{
					Pick(parameter.Name, picked.Id);
					pop.Close();
				}, values.TryGetValue(parameter.Name, out JSONNode now) ? now.Value : null);
				Ui.Focus(list.Field);
			}, 520f);
		}

		/// <summary>Sets a value of the row picked (a choice by its value), as its picker does.</summary>
		public void Pick(string parameter, string value)
		{
			values[parameter] = value;
			FillDetail();
		}

		/// <summary>Sets a value of the row picked (a number, on or off, words) as its field does.</summary>
		public void Set(string parameter, JSONNode value)
		{
			values[parameter] = value;
		}

		/// <summary>Picks a row by its key in the list (as a click on its card does).</summary>
		public void Choose(string key)
		{
			chosen = key;
			said = null;
			values.Clear();
			FillDetail();
		}

		/// <summary>Run: the row picked run in the game with its own values and those set (runCommand); its result's words said, or why not in plain words; the list asked again after.</summary>
		public void Run()
		{
			(CommandRow row, CommandInfo command) = Find(chosen);
			if (row == null || link == null || RunWhyNot(row, command) != null)
			{
				return;
			}
			Dictionary<string, JSONNode> given = new Dictionary<string, JSONNode>(row.Args, StringComparer.Ordinal);
			foreach (KeyValuePair<string, JSONNode> value in values)
			{
				given[value.Key] = value.Value;
			}
			running = true;
			said = StudioText.Get("commands.running");
			saidProblem = false;
			FillDetail();
			string words = row.Words;
			link.RunCommand(row.Command, given, reply =>
			{
				running = false;
				said = reply.Ok ? StudioText.Get("commands.ran", ("result", reply["result"].Value)) : StudioText.Get("commands.refused", ("command", words), ("why", reply.Why));
				saidProblem = !reply.Ok;
				if (reply.Ok && listing != null)
				{
					listing.Cheated = reply["cheated"].AsBool;
				}
				FillDetail();
				Ask(false, quietly: true);
			});
		}

		/// <summary>Asks the game for its commands (again, when again); the dialog laid out when it answers (quietly: only the row picked, unless where the game is changed).</summary>
		public void Ask(bool again, bool quietly = false)
		{
			if (link == null || !link.Connected || asking)
			{
				return;
			}
			asking = true;
			if (again)
			{
				why = null;
			}
			string before = listing?.Place;
			link.Commands(reply =>
			{
				asking = false;
				if (reply.Ok)
				{
					listing = GameCommands.From(reply);
					why = null;
				}
				else
				{
					listing = null;
					why = StudioText.Sentence(reply.Why);
				}
				askedAt = link.Context?.Place;
				if (app == null || app.Dialog != this)
				{
					return;
				}
				if (quietly && listing != null && listing.Place == before)
				{
					if (gameLine != null)
					{
						gameLine.text = GameLine();
					}
					FillDetail();
					return;
				}
				app.ShowDialog(this);
			});
		}

		/// <summary>Follows the link while the dialog shows: when the game connects, goes or moves to another screen, its commands are asked again.</summary>
		private void Follow()
		{
			if (follow != null || link == null)
			{
				return;
			}
			GameLink followed = link;
			follow = () =>
			{
				if (app == null || app.Dialog != this)
				{
					followed.ContextChanged -= follow;
					followed.ConnectionChanged -= follow;
					return;
				}
				if (!followed.Connected)
				{
					listing = null;
					app.ShowDialog(this);
					return;
				}
				string place = followed.Context?.Place;
				if (listing == null && why == null || place != askedAt)
				{
					askedAt = place;
					Ask(true);
				}
			};
			followed.ContextChanged += follow;
			followed.ConnectionChanged += follow;
		}

		/// <summary>A row and its command by the list's key (a section's and a row's), or nulls.</summary>
		private (CommandRow row, CommandInfo command) Find(string key)
		{
			if (listing == null || string.IsNullOrEmpty(key))
			{
				return (null, null);
			}
			int bar = key.LastIndexOf('|');
			string where = bar > 0 ? key.Substring(0, bar) : "";
			string row = bar > 0 ? key.Substring(bar + 1) : key;
			if (where == Unlisted)
			{
				CommandInfo alone = listing.Command(row);
				return alone == null ? (null, null) : (RowOf(alone), alone);
			}
			CommandRow found = listing.Sections.Where(s => Key(s) == where).SelectMany(s => s.Rows).FirstOrDefault(r => r.Key == row);
			return found == null ? (null, null) : (found, listing.Command(found.Command));
		}

		/// <summary>A command on no panel as a row of its own.</summary>
		private static CommandRow RowOf(CommandInfo command)
		{
			return new CommandRow { Key = command.Id, Command = command.Id, Words = command.Words, Description = command.Description, ChangesSave = command.ChangesSave, Where = command.Where, Here = command.Here };
		}

		/// <summary>A section's key among the chips: its panel's and its own id.</summary>
		private static string Key(CommandSection one)
		{
			return one.Panel + "/" + one.Id;
		}
	}
}
