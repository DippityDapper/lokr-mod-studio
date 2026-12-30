using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Adds to the game (B10, reached from the mod page): what the mod adds to the game's menus, settings, screens and tooltips from its ui/*.json files (HookFiles; docs/modding/hooks.md), in one scrolling column: + Add to the game (a menu of the kinds in words: a button on the title screen, in the pause menu, on the atlas's or the map's bar, a setting in the Mods tab, a line on a screen, a tooltip line, a hero panel), then each thing as a card saying what it does in words, the game's problems with it (checked as the game reads it, ModUIFiles.Check) and the program's warnings, its fields (typed boxes, chips for places, types, actions and settings; E5: a command's words, where, save tag, cheat flag, parameters and run, a panel's sections and rows with their controls, a key's keys and what it opens or runs: HooksPage.Commands.cs), Show in the game (HookShow: the screen it is on opened in the running game; a panel, a command's row, a key's panel dropped down), Press it in the game (a button; a command run, its words said; a key pressed), its value in the game (a setting, setOption), Remove and its JSON in the code box under Advanced; then what only C# makes (a HUD widget drawn in C#, tooltip lines or a hero panel worked out in C#, windows), each from New script… with its template, and what the game says the mod's C# registered; then the credits, edited on the mod page's Mod settings card. Each change is written at once (refused with the reason under it when it gives the thing a new problem) and goes to a connected game, which reads the mod again (live changes: the files touched).</summary>
	public sealed partial class HooksPage : StudioPage, IModPage
	{
		/// <summary>The width of a field's label column, in canvas units.</summary>
		public const float LabelWidth = 190f;

		/// <summary>The width of a number's field, in canvas units.</summary>
		public const float NumberWidth = 220f;

		private readonly List<(HookEntry entry, ThemedButton show, TextMeshProUGUI note)> shows = new List<(HookEntry, ThemedButton, TextMeshProUGUI)>();

		private readonly List<ThemedButton> presses = new List<ThemedButton>();

		private TextMeshProUGUI liveLine;

		private GameLink followed;

		private StudioMod mod;

		private StudioApp app;

		private HookFiles files;

		private ScrollRect scroll;

		private RectTransform popLayer;

		private Popover popover;

		private float kept = 1f;

		private readonly HashSet<string> advancedOpen = new HashSet<string>(StringComparer.Ordinal);

		private readonly Dictionary<string, (string text, bool problem)> answers = new Dictionary<string, (string, bool)>(StringComparer.Ordinal);

		private string said;

		private bool saidProblem;

		private JSONNode registered;

		private bool asked;

		/// <summary>The page of a mod's hooks.</summary>
		public HooksPage(StudioMod mod)
		{
			this.mod = mod;
		}

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("hooks.title", ("mod", mod.Name));

		/// <summary>Its lines keep a width they read well at in a large window.</summary>
		public override float MostWidth => StudioApp.ReadingWidth;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => mod.Root;

		/// <summary>The mod's UI files as the page last read them.</summary>
		public HookFiles Files => files;

		/// <summary>What the page said last (a change refused, a thing added), or null.</summary>
		public string Said => said;

		/// <summary>Lays the page out from the mod's files as they are now.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			mod = StudioMods.Read(mod.Root) ?? mod;
			files = HookFiles.Read(mod.Root);
			shows.Clear();
			presses.Clear();
			Follow(app.Link);
			scroll = Ui.List(page, out RectTransform column, 18f);
			scroll.name = "Hooks page";
			Ui.Stretch((RectTransform)scroll.transform);
			Heading(column);
			Adders(column);
			foreach (HookFile file in files.Files)
			{
				List<string> problems = files.ProblemsOf(file);
				if (problems.Count > 0)
				{
					VerticalLayoutGroup card = Ui.Card(column, null, 6f);
					card.name = "File problems " + file.Path;
					Ui.Text(card.transform, StudioText.Get("hooks.file_problems", ("file", file.Path)), 22f, true, "error");
					foreach (string problem in problems)
					{
						Ui.Text(card.transform, StudioText.Sentence(problem), Ui.BodySize - 4f, false, "text");
					}
				}
			}
			if (files.Entries.Count == 0)
			{
				VerticalLayoutGroup empty = Ui.Card(column, null, 8f);
				empty.name = "No hooks";
				Ui.Text(empty.transform, StudioText.Get("hooks.none"), 26f, true);
				Ui.Text(empty.transform, StudioText.Get("hooks.none_text", ("add", StudioText.Get("hooks.add"))), Ui.BodySize, false, "muted");
			}
			foreach (HookEntry entry in files.Entries)
			{
				EntryCard(column, entry);
			}
			CSharp(column);
			Credits(column);
			popLayer = Ui.Stretch(Ui.Node("Popovers", page));
			scroll.verticalNormalizedPosition = kept;
			scroll.onValueChanged.AddListener(v => kept = v.y);
			if (!asked && app.Link != null && app.Link.Connected)
			{
				asked = true;
				app.Link.Hooks(reply =>
				{
					if (reply.Ok)
					{
						registered = reply["hooks"];
						Again();
					}
				});
			}
		}

		private void Heading(RectTransform column)
		{
			HorizontalLayoutGroup head = Ui.Row(column, 16f, null, "Heading");
			head.childAlignment = TextAnchor.UpperLeft;
			VerticalLayoutGroup words = Ui.Column(head.transform, 4f);
			Ui.Size(words, flexibleWidth: 1f);
			TextLines.Cap(Ui.Text(words.transform, StudioText.Get("hooks.heading"), 40f, true, "onBackground"), 2);
			Ui.Text(words.transform, StudioText.Get("hooks.subtitle", ("mod", mod.Name)), Ui.BodySize, false, "onBackgroundMuted");
			UiAnchors.Register("page.back", Ui.Button(head.transform, StudioText.Get("hooks.back"), Back, ButtonKind.Plain)).name = "Back to the mod";
		}

		/// <summary>Follows the link while the page is shown: each Show in the game and its note, and the line saying whether a game is connected, brought up to date in place as the game moves (nothing laid out again, so a field being typed in keeps its words).</summary>
		private void Follow(GameLink link)
		{
			if (link == null || followed == link)
			{
				return;
			}
			followed = link;
			link.ContextChanged += Moved;
			link.StateChanged += Moved;
			link.ConnectionChanged += Moved;
		}

		/// <summary>The game moved: the show buttons and notes say what they offer now, Press it works while a game is connected; once the page is no longer shown it stops following.</summary>
		public void Moved()
		{
			if (app == null || app.Page != this)
			{
				if (followed != null)
				{
					followed.ContextChanged -= Moved;
					followed.StateChanged -= Moved;
					followed.ConnectionChanged -= Moved;
					followed = null;
				}
				return;
			}
			foreach ((HookEntry entry, ThemedButton show, TextMeshProUGUI note) in shows)
			{
				if (show == null || note == null)
				{
					continue;
				}
				HookShowOffer offer = HookShow.For(entry, files.ModId, app.Link, files);
				show.interactable = offer.Can;
				note.text = offer.Note ?? "";
			}
			foreach (ThemedButton press in presses.Where(p => p != null))
			{
				press.interactable = app.Link != null && app.Link.Connected;
			}
			if (liveLine != null)
			{
				liveLine.text = app.Link != null && app.Link.Connected ? StudioText.Get("hooks.live_on") : StudioText.Get("hooks.live_off");
			}
		}

		/// <summary>Back to the mod's page.</summary>
		public void Back()
		{
			StudioMod read = StudioMods.Read(mod.Root);
			app.Show(read != null ? (StudioPage)new ModPage(read) : new ModsPage(Path.GetDirectoryName(mod.Root)));
		}

		private void Adders(RectTransform column)
		{
			HorizontalLayoutGroup row = Ui.Row(column, 12f, null, "Add row");
			row.childAlignment = TextAnchor.MiddleLeft;
			ThemedButton add = Ui.Button(row.transform, StudioText.Get("hooks.add"), null, ButtonKind.Primary);
			add.name = "Add to the game";
			add.onClick.AddListener(() => AddMenu((RectTransform)add.transform));
			UiAnchors.Register("hooks.add", add);
			Ui.Button(row.transform, StudioText.Get("hooks.new_script"), () => NewScript(null), ButtonKind.Plain).name = "New script";
			Ui.Space(row.transform);
			bool connected = app.Link != null && app.Link.Connected;
			TextMeshProUGUI live = Ui.Text(column, connected ? StudioText.Get("hooks.live_on") : StudioText.Get("hooks.live_off"), Ui.BodySize - 4f, false, "onBackgroundMuted");
			live.name = "Live line";
			liveLine = live;
			Ui.Text(column, said ?? "", Ui.BodySize - 2f, true, saidProblem ? "error" : "onBackground").name = "Hooks said";
		}

		/// <summary>The kinds + Add to the game offers: (what it is in words, what it does, its kind, its place).</summary>
		public static IReadOnlyList<(string label, string note, string kind, string place)> Offered()
		{
			return new List<(string, string, string, string)>
			{
				(StudioText.Get("hooks.offer.dev_section"), StudioText.Get("hooks.offer.dev_section_text"), HookKinds.Panel, HookKinds.DevMenu),
				(StudioText.Get("hooks.offer.command"), StudioText.Get("hooks.offer.command_text"), HookKinds.Command, null),
				(StudioText.Get("hooks.offer.key"), StudioText.Get("hooks.offer.key_text"), HookKinds.Key, null),
				(StudioText.Get("hooks.offer.own_panel"), StudioText.Get("hooks.offer.own_panel_text"), HookKinds.Panel, null),
				(StudioText.Get("hooks.offer.title_button"), StudioText.Get("hooks.offer.title_button_text"), HookKinds.Button, "mainMenu"),
				(StudioText.Get("hooks.offer.pause_button"), StudioText.Get("hooks.offer.pause_button_text"), HookKinds.Button, "pause"),
				(StudioText.Get("hooks.offer.atlas_button"), StudioText.Get("hooks.offer.atlas_button_text"), HookKinds.Button, "atlasBar"),
				(StudioText.Get("hooks.offer.map_button"), StudioText.Get("hooks.offer.map_button_text"), HookKinds.Button, "mapBar"),
				(StudioText.Get("hooks.offer.setting"), StudioText.Get("hooks.offer.setting_text"), HookKinds.Setting, null),
				(StudioText.Get("hooks.offer.line"), StudioText.Get("hooks.offer.line_text"), HookKinds.Indicator, "fight"),
				(StudioText.Get("hooks.offer.tooltip"), StudioText.Get("hooks.offer.tooltip_text"), HookKinds.Tooltip, null),
				(StudioText.Get("hooks.offer.panel"), StudioText.Get("hooks.offer.panel_text"), HookKinds.HeroPanel, null)
			};
		}

		private void AddMenu(RectTransform under)
		{
			popover?.Close();
			popover = Popover.Show(popLayer, under, StudioText.Get("hooks.add_title"), (pop, panel) => Popover.Choices(pop, panel, Offered().Select(o => (o.label, o.note, false, (Action)(() => Add(o.kind, o.place)))).ToList()), 520f);
		}

		/// <summary>Adds a new thing of a kind (at a place) to ui/hooks.json, as + Add to the game does; null when written, else why not. A panel or key added while the mod has no command gets one first (its row or key runs it), so a section in the developer menu works at once.</summary>
		public string Add(string kind, string place = null)
		{
			string first = AbilityFiles.List(mod.Root).Select(a => a.id).FirstOrDefault();
			HookEntry command = null;
			if ((kind == HookKinds.Panel || kind == HookKinds.Key) && files.CommandNames.Count == 0)
			{
				string none = files.Add(files.Template(HookKinds.Command), out command);
				if (none != null)
				{
					Written(none, none);
					return none;
				}
			}
			string why = files.Add(files.Template(kind, place, first), out HookEntry made);
			string words = why != null ? why : command != null ? StudioText.Get("hooks.added_with", ("what", KindWords(made)), ("command", KindWords(command))) : StudioText.Get("hooks.added", ("what", KindWords(made)));
			Written(why, words);
			return why;
		}

		private void EntryCard(RectTransform column, HookEntry entry)
		{
			string key = entry.Where;
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 8f);
			card.name = "Hook " + entry.Where;
			HorizontalLayoutGroup top = Ui.Row(card.transform, 10f, null, "Top");
			top.childAlignment = TextAnchor.UpperLeft;
			TextMeshProUGUI title = Ui.Text(top.transform, KindWords(entry), 24f, true, "text", TextAlignmentOptions.MidlineLeft);
			LayoutElement titleSize = Ui.Size(title, flexibleWidth: 1f);
			titleSize.minWidth = 0f;
			HookShowOffer offer = HookShow.For(entry, files.ModId, app.Link, files);
			ThemedButton show = WorkbenchUi.Small(top.transform, StudioText.Get("hooks.show"), () => Show(entry), ButtonKind.Go, 150f, 40f);
			show.name = "Show in the game";
			show.interactable = offer.Can;
			if (entry == files.Entries[0])
			{
				UiAnchors.Register("hooks.show", show);
			}
			bool firstOfKind = files.Entries.FirstOrDefault(e => e.Kind == entry.Kind) == entry;
			if (firstOfKind && entry.Kind == HookKinds.Panel)
			{
				UiAnchors.Register("hooks.section", card);
				UiAnchors.Register("hooks.section_show", show);
			}
			if (firstOfKind && entry.Kind == HookKinds.Command)
			{
				UiAnchors.Register("hooks.command", card);
			}
			if (firstOfKind && entry.Kind == HookKinds.Key)
			{
				UiAnchors.Register("hooks.key", card);
			}
			Ui.Tooltip(show.gameObject, () => HookShow.For(entry, files.ModId, app.Link, files).Note);
			if (entry.Kind == HookKinds.Button || entry.Kind == HookKinds.Command || entry.Kind == HookKinds.Key)
			{
				ThemedButton press = WorkbenchUi.Small(top.transform, StudioText.Get("hooks.press"), () => Press(entry), ButtonKind.Plain, 120f, 40f);
				press.name = "Press it";
				press.interactable = app.Link != null && app.Link.Connected;
				presses.Add(press);
				Ui.WhyDisabled(press, () => StudioText.Sentence(StudioText.Get("hooks.show.no_game")));
				if (firstOfKind && entry.Kind == HookKinds.Command)
				{
					UiAnchors.Register("hooks.press", press);
				}
			}
			WorkbenchUi.Small(top.transform, StudioText.Get("hooks.remove"), () => Written(files.Remove(entry), StudioText.Get("hooks.removed", ("what", KindWords(entry)))), ButtonKind.Danger, 100f, 40f).name = "Remove";
			Ui.Text(card.transform, Describe(entry), Ui.BodySize - 2f, false, "text").name = "What it does";
			TextMeshProUGUI note = Ui.Text(card.transform, offer.Note ?? "", Ui.BodySize - 6f, false, "muted");
			note.name = "Show note";
			shows.Add((entry, show, note));
			if (answers.TryGetValue(key, out (string text, bool problem) answer))
			{
				Ui.Text(card.transform, answer.text, Ui.BodySize - 4f, true, answer.problem ? "error" : "text").name = "Game answer";
			}
			foreach (string problem in files.ProblemsOf(entry))
			{
				Ui.Text(card.transform, StudioText.Get("hooks.problem", ("problem", StudioText.Sentence(problem))), Ui.BodySize - 4f, false, "error").name = "Problem";
			}
			foreach (string warning in files.Warnings(entry))
			{
				Ui.Text(card.transform, StudioText.Get("hooks.warning", ("warning", warning)), Ui.BodySize - 4f, false, "status").name = "Warning";
			}
			if (entry.Json != null && entry.Json.IsObject)
			{
				Fields(card.transform, entry);
			}
			bool open = advancedOpen.Contains(key);
			HorizontalLayoutGroup foldRow = Ui.Row(card.transform, 10f, null, "Advanced row");
			ThemedButton fold = WorkbenchUi.Small(foldRow.transform, open ? StudioText.Get("hooks.advanced_fold") : StudioText.Get("hooks.advanced"), () =>
			{
				if (!advancedOpen.Remove(key))
				{
					advancedOpen.Add(key);
				}
				Again();
			}, ButtonKind.Plain, 150f, 38f);
			fold.name = "Advanced";
			Ui.Space(foldRow.transform);
			if (open)
			{
				TextMeshProUGUI where = Ui.Text(card.transform, StudioText.Get("hooks.advanced_where", ("where", entry.Where)), Ui.BodySize - 6f, false, "muted");
				where.name = "Advanced where";
				CodeBox.Make(card.transform, new CodeBoxOptions
				{
					Language = CodeLanguage.Json,
					Text = HookFiles.Shown(entry),
					TextSize = 16f,
					LeastLines = 4,
					Title = KindWords(entry),
					Apply = typed =>
					{
						string why = files.Replace(entry, typed);
						if (why == null)
						{
							Written(null, StudioText.Get("hooks.changed", ("what", KindWords(entry))));
						}
						return why;
					}
				});
			}
		}

		private void Fields(Transform card, HookEntry entry)
		{
			switch (entry.Kind)
			{
				case HookKinds.Setting:
					SettingFields(card, entry);
					break;
				case HookKinds.Button:
					Typed(card, entry, "id", StudioText.Get("hooks.field.id"), StudioText.Get("hooks.field.id_hint"));
					Chips(card, entry, "place", StudioText.Get("hooks.field.place"), new[] { "mainMenu", "pause", "atlasBar", "mapBar" }, PlaceName);
					Typed(card, entry, "text", StudioText.Get("hooks.field.words"), StudioText.Get("hooks.field.words_hint"));
					ActionField(card, entry, false);
					if (entry.Text("place") == "pause")
					{
						WhereField(card, entry);
					}
					if (entry.Text("place") == "atlasBar" || entry.Text("place") == "mapBar")
					{
						Typed(card, entry, "icon", StudioText.Get("hooks.field.icon"), StudioText.Get("hooks.field.icon_hint"), true);
					}
					VisibleField(card, entry);
					NumberField(card, entry, "order", StudioText.Get("hooks.field.order"));
					break;
				case HookKinds.Indicator:
					Typed(card, entry, "id", StudioText.Get("hooks.field.id"), StudioText.Get("hooks.field.id_hint"));
					Chips(card, entry, "place", StudioText.Get("hooks.field.place"), new[] { "title", "atlas", "map", "fight", "overlay" }, PlaceName);
					Typed(card, entry, "text", StudioText.Get("hooks.field.words"), StudioText.Get("hooks.field.filled_hint", ("key", "{key}")));
					VisibleField(card, entry);
					ActionField(card, entry, true);
					NumberField(card, entry, "order", StudioText.Get("hooks.field.order"));
					break;
				case HookKinds.Tooltip:
				{
					Typed(card, entry, "id", StudioText.Get("hooks.field.id"), StudioText.Get("hooks.field.id_hint"));
					bool units = entry.Text("on") == "unit";
					Row(card, StudioText.Get("hooks.field.on"), "On", row => AdvancedFields.Chips(row, new[] { ("ability", StudioText.Get("hooks.on.ability")), ("unit", StudioText.Get("hooks.on.unit")) }.Select(c => (c.Item2, (entry.Text("on") == "unit") == (c.Item1 == "unit"), (Action)(() => Change(entry, n =>
					{
						n["on"] = c.Item1;
						n.Remove(c.Item1 == "unit" ? "abilities" : "units");
					})))), 17f));
					string list = units ? "units" : "abilities";
					ListField(card, entry, list, units ? StudioText.Get("hooks.field.units") : StudioText.Get("hooks.field.abilities"), units ? mod.Characters.ToList() : AbilityFiles.List(mod.Root).Select(a => a.id).ToList());
					Typed(card, entry, "text", StudioText.Get("hooks.field.words"), StudioText.Get("hooks.field.filled_hint", ("key", "{key}")));
					VisibleField(card, entry);
					break;
				}
				case HookKinds.HeroPanel:
					Typed(card, entry, "id", StudioText.Get("hooks.field.id"), StudioText.Get("hooks.field.id_hint"));
					Typed(card, entry, "text", StudioText.Get("hooks.field.tab"), StudioText.Get("hooks.field.words_hint"));
					ListField(card, entry, "heroes", StudioText.Get("hooks.field.heroes"), mod.Characters.ToList());
					LinesField(card, entry);
					VisibleField(card, entry);
					NumberField(card, entry, "order", StudioText.Get("hooks.field.order"));
					break;
				case HookKinds.Command:
					CommandFields(card, entry);
					break;
				case HookKinds.Panel:
					PanelFields(card, entry);
					break;
				case HookKinds.Key:
					KeyFields(card, entry);
					break;
			}
		}

		private void SettingFields(Transform card, HookEntry entry)
		{
			string type = entry.Text("type");
			Typed(card, entry, "key", StudioText.Get("hooks.field.key"), StudioText.Get("hooks.field.key_hint"));
			Chips(card, entry, "type", StudioText.Get("hooks.field.type"), new[] { "toggle", "slider", "choice", "key" }, TypeName, (n, picked) =>
			{
				n["type"] = picked;
				n.Remove("default");
				if (picked == "toggle")
				{
					n["default"] = true;
				}
				if (picked == "slider")
				{
					n["default"] = 1;
					if (!n.HasKey("min"))
					{
						n["min"] = 0;
					}
					if (!n.HasKey("max"))
					{
						n["max"] = 10;
					}
				}
				if (picked == "choice" && !n.HasKey("choices"))
				{
					JSONArray choices = new JSONArray();
					choices.Add(StudioText.Get("hooks.new.choice_one"));
					choices.Add(StudioText.Get("hooks.new.choice_two"));
					n["choices"] = choices;
					n["default"] = choices[0].Value;
				}
				if (picked == "key")
				{
					n["default"] = "Ctrl+Shift+F9";
				}
			});
			Typed(card, entry, "text", StudioText.Get("hooks.field.words"), StudioText.Get("hooks.field.words_hint"));
			switch (type)
			{
				case "toggle":
					Row(card, StudioText.Get("hooks.field.default"), "Default", row => AdvancedFields.Chips(row, new[] { (StudioText.Get("hooks.default.on"), true), (StudioText.Get("hooks.default.off"), false) }.Select(c => (c.Item1, entry.Json["default"].AsBool == c.Item2, (Action)(() => Change(entry, n => n["default"] = c.Item2)))), 17f));
					break;
				case "slider":
					NumberField(card, entry, "default", StudioText.Get("hooks.field.default"));
					NumberField(card, entry, "min", StudioText.Get("hooks.field.min"));
					NumberField(card, entry, "max", StudioText.Get("hooks.field.max"));
					NumberField(card, entry, "step", StudioText.Get("hooks.field.step"));
					break;
				case "choice":
					ListField(card, entry, "choices", StudioText.Get("hooks.field.choices"), null);
					Chips(card, entry, "default", StudioText.Get("hooks.field.default"), entry.Words("choices").ToArray(), word => word);
					break;
				case "key":
					Typed(card, entry, "default", StudioText.Get("hooks.field.keys"), StudioText.Get("hooks.field.keys_hint"));
					ActionField(card, entry, true);
					break;
			}
			Typed(card, entry, "tip", StudioText.Get("hooks.field.tip"), StudioText.Get("hooks.field.tip_hint"), true);
			string formula = "option(#" + files.ModId.Replace('-', '_').Replace('.', '_') + ", #" + entry.Text("key") + ")";
			HorizontalLayoutGroup read = Ui.Row(card, 10f, null, "Formula");
			read.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(read.transform, StudioText.Get("hooks.formula", ("formula", formula)), Ui.BodySize - 4f, false, "muted", TextAlignmentOptions.MidlineLeft);
			LayoutElement wordsSize = Ui.Size(words, flexibleWidth: 1f);
			wordsSize.minWidth = 0f;
			WorkbenchUi.Small(read.transform, StudioText.Get("hooks.copy_formula"), () =>
			{
				GUIUtility.systemCopyBuffer = formula;
				Say(StudioText.Get("hooks.copied", ("formula", formula)), false);
			}, ButtonKind.Plain, 110f, 38f).name = "Copy formula";
			if (app.Link != null && app.Link.Connected && type != "key")
			{
				Typed(card, null, null, StudioText.Get("hooks.field.in_game"), StudioText.Get("hooks.field.in_game_hint"), false, typed => SetInGame(entry, typed), InGame(entry));
			}
		}

		private void ActionField(Transform card, HookEntry entry, bool optional)
		{
			JSONNode action = entry.Json["action"];
			string kind = action is JSONObject held ? new[] { "toast", "popup", "openUrl", "openFolder", "settings", "toggle", "hook" }.FirstOrDefault(held.HasKey) : null;
			List<(string label, string id)> kinds = new List<(string, string)>
			{
				(StudioText.Get("hooks.action.toast"), "toast"),
				(StudioText.Get("hooks.action.popup"), "popup"),
				(StudioText.Get("hooks.action.url"), "openUrl"),
				(StudioText.Get("hooks.action.folder"), "openFolder"),
				(StudioText.Get("hooks.action.settings"), "settings"),
				(StudioText.Get("hooks.action.toggle"), "toggle"),
				(StudioText.Get("hooks.action.hook"), "hook")
			};
			if (optional)
			{
				kinds.Insert(0, (StudioText.Get("hooks.action.none"), null));
			}
			Row(card, StudioText.Get("hooks.field.action"), "Action", row => AdvancedFields.Chips(row, kinds.Select(k => (k.label, k.id == kind, (Action)(() => Change(entry, n =>
			{
				if (k.id == null)
				{
					n.Remove("action");
					return;
				}
				JSONObject made = new JSONObject();
				made[k.id] = k.id == "settings" ? (JSONNode)true : k.id == "toggle" ? (JSONNode)(files.SettingKeys("toggle").FirstOrDefault() ?? "") : k.id == "openUrl" ? (JSONNode)"https://" : k.id == "openFolder" ? (JSONNode)"" : k.id == "hook" ? (JSONNode)"" : (JSONNode)StudioText.Get("hooks.new.toast_words");
				if (k.id == "popup")
				{
					JSONArray buttons = new JSONArray();
					buttons.Add("BUTTON_OK");
					made["buttons"] = buttons;
				}
				n["action"] = made;
			})))), 16f));
			if (kind == null || kind == "settings")
			{
				return;
			}
			string label = kind == "toast" || kind == "popup" ? StudioText.Get("hooks.field.action_words") : kind == "openUrl" ? StudioText.Get("hooks.field.action_url") : kind == "openFolder" ? StudioText.Get("hooks.field.action_folder") : kind == "toggle" ? StudioText.Get("hooks.field.action_toggle") : StudioText.Get("hooks.field.action_hook");
			Typed(card, null, null, label, kind == "hook" ? StudioText.Get("hooks.field.action_hook_hint") : "", false, typed => files.Change(entry, n => n["action"][kind] = typed) is string why ? why : Done(entry), action[kind].Value);
		}

		private void WhereField(Transform card, HookEntry entry)
		{
			List<string> where = entry.Words("where");
			Row(card, StudioText.Get("hooks.field.where"), "Where", row => AdvancedFields.Chips(row, new[] { "title", "atlas", "map", "fight" }.Select(w => (HookShow.PlaceWords(w), where.Count == 0 || where.Contains(w), (Action)(() => Change(entry, n =>
			{
				List<string> now = where.Count == 0 ? new List<string> { "title", "atlas", "map", "fight" } : where.ToList();
				if (!now.Remove(w))
				{
					now.Add(w);
				}
				if (now.Count == 0 || now.Count == 4)
				{
					n.Remove("where");
					return;
				}
				n["where"] = GameLink.List(new[] { "title", "atlas", "map", "fight" }.Where(now.Contains));
			})))), 16f));
		}

		private void VisibleField(Transform card, HookEntry entry)
		{
			string when = entry.Text("visibleWhen");
			List<string> toggles = files.SettingKeys("toggle");
			if (toggles.Count == 0 && when.Length == 0)
			{
				return;
			}
			Row(card, StudioText.Get("hooks.field.visible"), "Shown when", row => AdvancedFields.Chips(row, new[] { (StudioText.Get("hooks.visible.always"), (string)null) }.Concat(toggles.Select(t => (StudioText.Get("hooks.visible.on", ("key", t)), t))).Select(c => (c.Item1, (c.Item2 ?? "") == when, (Action)(() => Change(entry, n =>
			{
				if (c.Item2 == null)
				{
					n.Remove("visibleWhen");
				}
				else
				{
					n["visibleWhen"] = c.Item2;
				}
			})))), 16f));
		}

		private void ListField(Transform card, HookEntry entry, string field, string label, List<string> offered)
		{
			List<string> now = entry.Words(field);
			Typed(card, null, null, label, StudioText.Get("hooks.field.list_hint"), false, typed => Take(entry, n =>
			{
				List<string> words = typed.Split(',').Select(w => w.Trim()).Where(w => w.Length > 0).ToList();
				if (words.Count == 0)
				{
					n.Remove(field);
				}
				else
				{
					n[field] = GameLink.List(words);
				}
			}), string.Join(", ", now));
			if (offered != null && offered.Count > 0)
			{
				Row(card, "", field + " picks", row => AdvancedFields.Chips(row, offered.Take(12).Select(o => (o, now.Contains(o), (Action)(() => Change(entry, n =>
				{
					List<string> changed = now.ToList();
					if (!changed.Remove(o))
					{
						changed.Add(o);
					}
					if (changed.Count == 0)
					{
						n.Remove(field);
					}
					else
					{
						n[field] = GameLink.List(changed);
					}
				})))), 15f));
			}
		}

		private void LinesField(Transform card, HookEntry entry)
		{
			List<string> lines = entry.Words("lines");
			for (int i = 0; i < lines.Count; i++)
			{
				int at = i;
				Typed(card, null, null, i == 0 ? StudioText.Get("hooks.field.lines") : "", StudioText.Get("hooks.field.line_hint", ("hero", "{hero}")), false, typed => Take(entry, n =>
				{
					List<string> changed = lines.ToList();
					if (typed.Length == 0)
					{
						changed.RemoveAt(at);
					}
					else
					{
						changed[at] = typed;
					}
					n["lines"] = GameLink.List(changed);
				}), lines[i]);
			}
			Row(card, lines.Count == 0 ? StudioText.Get("hooks.field.lines") : "", "Add line", row =>
			{
				HorizontalLayoutGroup add = Ui.Row(row, 10f, null, "Add line row");
				WorkbenchUi.Small(add.transform, StudioText.Get("hooks.add_line"), () => Change(entry, n => n["lines"] = GameLink.List(lines.Concat(new[] { StudioText.Get("hooks.new.panel_line", ("hero", "{hero}")) }))), ButtonKind.Plain, 150f, 38f);
				Ui.Space(add.transform);
			});
		}

		private void Typed(Transform card, HookEntry entry, string field, string label, string hint, bool optional = false, Func<string, string> use = null, string now = null, float width = -1f)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 10f, null, "Field " + (field ?? label));
			row.childAlignment = TextAnchor.UpperLeft;
			Label(row.transform, label);
			Func<string, string> taking = use ?? (typed => files.Change(entry, n =>
			{
				if (typed.Length == 0 && optional)
				{
					n.Remove(field);
				}
				else
				{
					n[field] = typed;
				}
			}) is string why ? why : Done(entry));
			TypedBox.Text(row.transform, field ?? label, null, now ?? entry?.Text(field) ?? "", taking, width, 19f, hint);
			if (width > 0f)
			{
				Ui.Space(row.transform);
			}
		}

		private void NumberField(Transform card, HookEntry entry, string field, string label)
		{
			Typed(card, null, null, label, StudioText.Get("hooks.field.number_hint"), false, typed =>
			{
				if (typed.Length == 0)
				{
					return files.Change(entry, n => n.Remove(field)) is string gone ? gone : Done(entry);
				}
				if (!double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
				{
					return StudioText.Get("hooks.why.number", ("typed", typed));
				}
				return files.Change(entry, n => n[field] = number) is string why ? why : Done(entry);
			}, entry.Json.HasKey(field) ? entry.Json[field].Value : "", NumberWidth);
		}

		private void Chips(Transform card, HookEntry entry, string field, string label, string[] values, Func<string, string> words, Action<JSONObject, string> set = null)
		{
			string now = entry.Text(field);
			Row(card, label, label, row => AdvancedFields.Chips(row, values.Select(v => (words(v), v == now, (Action)(() => Change(entry, n =>
			{
				if (set != null)
				{
					set(n, v);
				}
				else
				{
					n[field] = v;
				}
			})))), 16f));
		}

		private void Row(Transform card, string label, string name, Action<Transform> fill)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 10f, null, "Field " + name);
			row.childAlignment = TextAnchor.UpperLeft;
			Label(row.transform, label);
			VerticalLayoutGroup rest = Ui.Column(row.transform, 4f);
			Ui.Size(rest, flexibleWidth: 1f).minWidth = 0f;
			fill(rest.transform);
		}

		private static void Label(Transform row, string text)
		{
			TextMeshProUGUI label = Ui.Text(row, text, 19f, true, "text", TextAlignmentOptions.MidlineLeft);
			LayoutElement size = Ui.Size(label, LabelWidth, 42f);
			size.minWidth = LabelWidth;
		}

		/// <summary>Changes an entry by a click (chips), saying why when the change isn't taken.</summary>
		private void Change(HookEntry entry, Action<JSONObject> change)
		{
			string why = files.Change(entry, change);
			Written(why, why == null ? null : why);
		}

		/// <summary>Changes an entry from a typed box: null when written (the page laid out again), else why not (said under the box).</summary>
		private string Take(HookEntry entry, Action<JSONObject> change)
		{
			string why = files.Change(entry, change);
			return why ?? Done(entry);
		}

		private string Done(HookEntry entry)
		{
			Written(null, null);
			return null;
		}

		/// <summary>After a write (why null) the game reads the mod again (live changes) and the page is laid out again saying words (when any); a refusal is said instead.</summary>
		private void Written(string why, string words)
		{
			if (why == null && files.WrittenLast != null)
			{
				LiveSources.Touch(mod.Root, new[] { files.WrittenLast });
				StudioSound.Play("click");
			}
			Say(words, why != null);
		}

		private void Say(string words, bool problem)
		{
			said = words;
			saidProblem = problem;
			Again();
		}

		/// <summary>Lays the page out again (the next frame while playing, so a field's own event ends first).</summary>
		public void Again()
		{
			if (app == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				app.StartCoroutine(NextFrame());
			}
			else if (app.Page == this)
			{
				app.Show(this);
			}
		}

		private IEnumerator NextFrame()
		{
			yield return null;
			if (app != null && app.Page == this)
			{
				app.Show(this);
			}
		}

		/// <summary>Show in the game for an entry: what HookShow offers done, its answer said on the entry's card.</summary>
		public void Show(HookEntry entry)
		{
			HookShowOffer offer = HookShow.For(entry, files.ModId, app.Link, files);
			string key = entry.Where;
			if (!offer.Can)
			{
				Answer(key, offer.Note, true);
				return;
			}
			if (offer.Do == null)
			{
				Answer(key, offer.Note, false);
				return;
			}
			Answer(key, StudioText.Get("hooks.show.asking"), false);
			offer.Do(app.Link, (words, problem) => Answer(key, words, problem));
		}

		/// <summary>Press it in the game: a button's action run as if pressed (pressButton), a command run with its values' defaults (runCommand: its result's words said), a key pressed (pressKey: its panel opened, or its command run); the answer said on its card.</summary>
		public void Press(HookEntry entry)
		{
			string id = entry.GameId(files.ModId);
			string key = entry.Where;
			Answer(key, StudioText.Get("hooks.show.asking"), false);
			switch (entry.Kind)
			{
				case HookKinds.Command:
					app.Link.RunCommand(id, null, reply => Answer(key, reply.Ok ? StudioText.Get("hooks.ran", ("result", reply["result"].Value)) : reply.Why, !reply.Ok));
					break;
				case HookKinds.Key:
					app.Link.PressKey(id, reply => Answer(key, !reply.Ok ? reply.Why : reply.Json.HasKey("panel") ? StudioText.Get("hooks.key_opened", ("panel", PanelWords(reply["panel"].Value))) : StudioText.Get("hooks.ran", ("result", reply["result"].Value)), !reply.Ok));
					break;
				default:
					app.Link.PressButton(id, reply => Answer(key, reply.Ok ? StudioText.Get("hooks.pressed") : reply.Why, !reply.Ok));
					break;
			}
		}

		private void Answer(string key, string words, bool problem)
		{
			answers[key] = (words ?? "", problem);
			Again();
		}

		/// <summary>A setting's value in the running game, as hooks last told (null when not told).</summary>
		private string InGame(HookEntry entry)
		{
			string id = files.ModId + "." + entry.Text("key");
			JSONNode options = registered?["options"];
			JSONNode found = options != null && options.IsArray ? options.Children.FirstOrDefault(o => o["option"].Value == id) : null;
			return found == null ? "" : found["value"].Value;
		}

		private string SetInGame(HookEntry entry, string typed)
		{
			string id = files.ModId + "." + entry.Text("key");
			string type = entry.Text("type");
			JSONNode value = typed;
			if (type == "toggle" && bool.TryParse(typed, out bool on))
			{
				value = on;
			}
			else if (type == "slider" && double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
			{
				value = number;
			}
			string key = entry.Where;
			app.Link.SetOption(id, value, reply =>
			{
				if (reply.Ok)
				{
					asked = false;
				}
				Answer(key, reply.Ok ? StudioText.Get("hooks.set_in_game", ("value", reply["value"].Value)) : reply.Why, !reply.Ok);
			});
			return null;
		}

		/// <summary>What only C# makes, from New script… with its template, and what the game says the mod's C# registered beyond its files.</summary>
		private void CSharp(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 8f);
			card.name = "Made in C#";
			UiAnchors.Register("hooks.csharp", card);
			Ui.Text(card.transform, StudioText.Get("hooks.csharp.title"), 26f, true, "text");
			Ui.Text(card.transform, StudioText.Get("hooks.csharp.text"), Ui.BodySize - 2f, false, "muted");
			FlowLayout kinds = AdvancedFields.Chips(card.transform, new[] { ("widget", StudioText.Get("hooks.csharp.widget")), ("tooltip", StudioText.Get("hooks.csharp.tooltip")), ("heropanel", StudioText.Get("hooks.csharp.panel")), ("menu", StudioText.Get("hooks.csharp.window")) }.Select(k => (k.Item2, false, (Action)(() => NewScript(k.Item1)))), 17f);
			kinds.name = "C# kinds";
			List<string> theirs = Registered();
			if (theirs.Count > 0)
			{
				Ui.Text(card.transform, StudioText.Get("hooks.csharp.registered"), 20f, true, "text");
				foreach (string line in theirs)
				{
					Ui.Text(card.transform, line, Ui.BodySize - 4f, false, "text");
				}
			}
		}

		/// <summary>What the game told the mod registered that its files don't declare (its C#'s), as lines.</summary>
		private List<string> Registered()
		{
			List<string> lines = new List<string>();
			if (registered == null)
			{
				return lines;
			}
			HashSet<string> declared = new HashSet<string>(files.Entries.Select(e => e.Name.Contains(".") ? e.Name : files.ModId + "." + e.Name), StringComparer.Ordinal);
			string mine = files.ModId;
			foreach (KeyValuePair<string, JSONNode> place in registered["buttons"].Linq)
			{
				foreach (JSONNode button in place.Value.Children.Where(b => b["mod"].Value == mine && !declared.Contains(b["button"].Value)))
				{
					lines.Add(StudioText.Get("hooks.csharp.button", ("id", button["button"].Value), ("words", button["text"].Value), ("place", PlaceName(place.Key))));
				}
			}
			foreach (KeyValuePair<string, JSONNode> place in registered["widgets"].Linq)
			{
				foreach (JSONNode widget in place.Value.Children.Where(w => w["mod"].Value == mine && !declared.Contains(w["widget"].Value)))
				{
					lines.Add(StudioText.Get("hooks.csharp.widget_line", ("id", widget["widget"].Value), ("place", HookShow.PlaceWords(place.Key))));
				}
			}
			foreach (JSONNode panel in registered["heroPanels"].Children.Where(p => p["mod"].Value == mine && !declared.Contains(p["panel"].Value)))
			{
				lines.Add(StudioText.Get("hooks.csharp.panel_line", ("id", panel["panel"].Value), ("words", panel["text"].Value)));
			}
			foreach (JSONNode line in registered["tooltipLines"].Children.Where(l => l.Value.StartsWith(mine + ".", StringComparison.Ordinal) && !declared.Contains(l.Value)))
			{
				lines.Add(StudioText.Get("hooks.csharp.tooltip_line", ("id", line.Value)));
			}
			foreach (JSONNode option in registered["options"].Children.Where(o => o["mod"].Value == mine && !declared.Contains(o["option"].Value)))
			{
				lines.Add(StudioText.Get("hooks.csharp.setting_line", ("id", option["option"].Value), ("words", option["text"].Value)));
			}
			return lines;
		}

		private void NewScript(string kind)
		{
			StudioMod shown = mod;
			app.ShowDialog(new NewScriptDialog(shown.Root, shown.Id, () => { }, kind));
		}

		/// <summary>The credits: the mod first in the game's credits, its name, version, author and lines, edited on the mod page (Mod settings).</summary>
		private void Credits(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 8f);
			card.name = "Credits";
			UiAnchors.Register("hooks.credits", card);
			Ui.Text(card.transform, StudioText.Get("hooks.credits.title"), 26f, true, "text");
			ModManifestDraft draft = ModManifestDraft.Read(mod.Root, out string _);
			string author = draft?.Author ?? "";
			int lines = draft?.CreditLines.Count ?? 0;
			string own = StudioText.Plural("hooks.credits.lines", lines);
			Ui.Text(card.transform, author.Length > 0 ? StudioText.Get("hooks.credits.by", ("mod", mod.Name), ("version", mod.Version), ("author", author), ("lines", own)) : StudioText.Get("hooks.credits.no_author", ("mod", mod.Name), ("version", mod.Version), ("lines", own)), Ui.BodySize - 2f, false, "text");
			StudioMod shown = mod;
			WorkbenchUi.Small(card.transform, StudioText.Get("hooks.credits.edit"), () => app.Show(new ModPage(shown) { ShowSettings = true }), ButtonKind.Plain, 260f, 40f).name = "Edit credits";
		}

		/// <summary>A thing's kind and name in words ("Title screen button "news"").</summary>
		public static string KindWords(HookEntry entry)
		{
			if (entry == null)
			{
				return "";
			}
			string name = entry.Name;
			switch (entry.Kind)
			{
				case HookKinds.Setting:
					return StudioText.Get("hooks.kind.setting", ("name", name));
				case HookKinds.Button:
					return StudioText.Get("hooks.kind.button", ("place", PlaceName(entry.Text("place"))), ("name", name));
				case HookKinds.Indicator:
					return StudioText.Get("hooks.kind.line", ("name", name));
				case HookKinds.Tooltip:
					return StudioText.Get("hooks.kind.tooltip", ("name", name));
				case HookKinds.Command:
					return StudioText.Get("hooks.kind.command", ("name", name));
				case HookKinds.Key:
					return StudioText.Get("hooks.kind.key", ("name", name));
				case HookKinds.Panel:
					return entry.IntoPanel ? StudioText.Get("hooks.kind.sections", ("panel", PanelWords(name))) : StudioText.Get("hooks.kind.own_panel", ("name", name));
				default:
					return StudioText.Get("hooks.kind.panel", ("name", name));
			}
		}

		/// <summary>What a thing does, in words: where it shows, its words, what it does when pressed, and for a setting how formulas read it.</summary>
		public static string Describe(HookEntry entry)
		{
			if (entry.Json == null || !entry.Json.IsObject)
			{
				return StudioText.Get("hooks.does.unreadable");
			}
			string words = entry.Text("text");
			switch (entry.Kind)
			{
				case HookKinds.Setting:
					return StudioText.Get("hooks.does.setting", ("type", TypeName(entry.Text("type"))), ("words", words.Length > 0 ? words : entry.Text("key")), ("default", entry.Text("type") == "toggle" ? (entry.Json["default"].AsBool ? StudioText.Get("hooks.does.default_on") : StudioText.Get("hooks.does.default_off")) : entry.Json["default"].Value));
				case HookKinds.Button:
					return StudioText.Get("hooks.does.button", ("place", PlaceWhere(entry.Text("place"))), ("words", words), ("action", ActionWords(entry.Json["action"])));
				case HookKinds.Indicator:
					return StudioText.Get("hooks.does.line", ("place", HookShow.PlaceWords(entry.Text("place"))), ("words", words)) + (entry.Json["action"] is JSONObject pressed ? " " + StudioText.Get("hooks.does.line_pressed", ("action", ActionWords(pressed))) : "");
				case HookKinds.Tooltip:
				{
					bool units = entry.Text("on") == "unit";
					List<string> ids = entry.Words(units ? "units" : "abilities");
					string on = ids.Count == 0 ? (units ? StudioText.Get("hooks.does.every_unit") : StudioText.Get("hooks.does.every_ability")) : StudioText.List(ids);
					return units ? StudioText.Get("hooks.does.tooltip_unit", ("on", on), ("words", words)) : StudioText.Get("hooks.does.tooltip_ability", ("on", on), ("words", words));
				}
				case HookKinds.Command:
				case HookKinds.Panel:
				case HookKinds.Key:
					return DescribeCommandKinds(entry);
				default:
				{
					List<string> heroes = entry.Words("heroes");
					return StudioText.Get("hooks.does.panel", ("words", words), ("heroes", heroes.Count == 0 ? StudioText.Get("hooks.does.every_hero") : StudioText.List(heroes)), ("lines", StudioText.Plural("hooks.does.lines", entry.Words("lines").Count)));
				}
			}
		}

		/// <summary>An action in words ("shows a toast "Hi"").</summary>
		public static string ActionWords(JSONNode action)
		{
			if (!(action is JSONObject held))
			{
				return StudioText.Get("hooks.does.action_none");
			}
			if (held.HasKey("toast"))
			{
				return StudioText.Get("hooks.does.action_toast", ("words", held["toast"].Value));
			}
			if (held.HasKey("popup"))
			{
				return StudioText.Get("hooks.does.action_popup", ("words", held["popup"].Value));
			}
			if (held.HasKey("openUrl"))
			{
				return StudioText.Get("hooks.does.action_url", ("url", held["openUrl"].Value));
			}
			if (held.HasKey("openFolder"))
			{
				return StudioText.Get("hooks.does.action_folder", ("folder", held["openFolder"].Value));
			}
			if (held.HasKey("settings"))
			{
				return StudioText.Get("hooks.does.action_settings");
			}
			if (held.HasKey("toggle"))
			{
				return StudioText.Get("hooks.does.action_toggle", ("key", held["toggle"].Value));
			}
			if (held.HasKey("hook"))
			{
				return StudioText.Get("hooks.does.action_hook", ("method", held["hook"].Value));
			}
			return StudioText.Get("hooks.does.action_unknown");
		}

		/// <summary>A button's or line's place in words, short (Title screen, Pause menu, Atlas bar, Map bar, ...).</summary>
		public static string PlaceName(string place)
		{
			switch (place)
			{
				case "mainMenu":
					return StudioText.Get("hooks.placename.main_menu");
				case "pause":
					return StudioText.Get("hooks.placename.pause");
				case "atlasBar":
					return StudioText.Get("hooks.placename.atlas_bar");
				case "mapBar":
					return StudioText.Get("hooks.placename.map_bar");
				default:
					return HookShow.PlaceWords(place);
			}
		}

		private static string PlaceWhere(string place)
		{
			switch (place)
			{
				case "pause":
					return StudioText.Get("hooks.where.pause");
				case "atlasBar":
					return StudioText.Get("hooks.where.atlas_bar");
				case "mapBar":
					return StudioText.Get("hooks.where.map_bar");
				default:
					return StudioText.Get("hooks.where.main_menu");
			}
		}

		/// <summary>A setting's type in words (On or off, Slider, Choice, Keys).</summary>
		public static string TypeName(string type)
		{
			switch (type)
			{
				case "slider":
					return StudioText.Get("hooks.type.slider");
				case "choice":
					return StudioText.Get("hooks.type.choice");
				case "key":
					return StudioText.Get("hooks.type.key");
				default:
					return StudioText.Get("hooks.type.toggle");
			}
		}
	}
}
