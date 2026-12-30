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
	public sealed partial class HooksPage
	{
		/// <summary>The controls a panel's row is written with, in the game's order (docs/modding/hooks.md).</summary>
		public static readonly string[] Controls = { "button", "switch", "number", "slider", "picker", "pickerNumber", "twoPickers" };

		/// <summary>The kinds a command's value is written with, in the game's order.</summary>
		public static readonly string[] ParameterKinds = { "number", "text", "toggle", "choice" };

		/// <summary>The picker sources the page offers as chips for a choice (the game has more: typed in Advanced).</summary>
		public static readonly string[] OfferedSources = { "party", "fightUnits", "heroes", "units", "recruits", "abilities", "modifiers", "items", "quests", "nodes" };

		/// <summary>The game's own commands the page offers a command's run as chips (any of the game's is typed).</summary>
		public static readonly string[] OfferedGameCommands = { "game.healParty", "game.addGold", "game.winFight", "game.revealMap", "game.speed" };

		/// <summary>A command's fields: id, words, line, where it works, whether it changes the save and counts as a cheat, what it runs (one step's kind and its value; several steps are Advanced's), its result's words, and its values (each a parameter: name, kind, words, default, a number's range, a choice's words or source).</summary>
		private void CommandFields(Transform card, HookEntry entry)
		{
			Typed(card, entry, "id", StudioText.Get("hooks.field.id"), StudioText.Get("hooks.field.id_hint"));
			Typed(card, entry, "text", StudioText.Get("hooks.field.words"), StudioText.Get("hooks.field.words_hint"));
			Typed(card, entry, "description", StudioText.Get("hooks.field.line"), StudioText.Get("hooks.field.command_line_hint"), true);
			PlacesField(card, entry, n => n, StudioText.Get("hooks.field.works_on"));
			YesNo(card, entry, "changesSave", StudioText.Get("hooks.field.changes_save"));
			YesNo(card, entry, "cheat", StudioText.Get("hooks.field.cheat"));
			RunField(card, entry);
			Typed(card, entry, "result", StudioText.Get("hooks.field.result"), StudioText.Get("hooks.field.result_hint", ("name", "{name}")), true);
			List<JSONNode> parameters = HookFiles.Children(entry.Json["parameters"]).ToList();
			for (int i = 0; i < parameters.Count; i++)
			{
				ParameterFields(card, entry, i, parameters[i]);
			}
			Row(card, parameters.Count == 0 ? StudioText.Get("hooks.field.values") : "", "Add value", row =>
			{
				HorizontalLayoutGroup add = Ui.Row(row, 10f, null, "Add value row");
				WorkbenchUi.Small(add.transform, StudioText.Get("hooks.add_value"), () => Change(entry, n =>
				{
					if (!(n["parameters"] is JSONArray list))
					{
						list = new JSONArray();
						n["parameters"] = list;
					}
					JSONObject made = new JSONObject();
					made["name"] = FreeName(list);
					made["type"] = "number";
					made["default"] = 1;
					made["min"] = 0;
					made["max"] = 100;
					made["step"] = 1;
					list.Add(made);
				}), ButtonKind.Plain, 170f, 38f).name = "Add a value";
				Ui.Space(add.transform);
			});
		}

		/// <summary>A value's name none of a command's others has ("amount1", ...).</summary>
		private static string FreeName(JSONArray list)
		{
			HashSet<string> taken = new HashSet<string>(list.Children.Select(p => p["name"].Value), StringComparer.Ordinal);
			for (int n = 1; ; n++)
			{
				if (!taken.Contains("value" + n))
				{
					return "value" + n;
				}
			}
		}

		/// <summary>One of a command's values: its name, kind, words, default, a number's least, most and steps, a choice's words or the game's list it picks from; Remove takes it out.</summary>
		private void ParameterFields(Transform card, HookEntry entry, int index, JSONNode parameter)
		{
			VerticalLayoutGroup box = Ui.Card(card, Ui.Pad(14, 14, 10, 10), 4f, "panel");
			box.name = "Value " + index;
			HorizontalLayoutGroup head = Ui.Row(box.transform, 10f, null, "Value head");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI title = Ui.Text(head.transform, StudioText.Get("hooks.value_title", ("number", (index + 1).ToString(CultureInfo.InvariantCulture)), ("name", parameter["name"].Value)), 19f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(title, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(head.transform, StudioText.Get("hooks.remove"), () => Change(entry, n => ((JSONArray)n["parameters"]).Remove(index)), ButtonKind.Danger, 100f, 36f).name = "Remove value";
			string kind = parameter["type"].Value.Length > 0 ? parameter["type"].Value : "number";
			At(box.transform, entry, StudioText.Get("hooks.field.name"), StudioText.Get("hooks.field.name_hint", ("name", "{name}")), parameter["name"].Value, (n, typed) => n["parameters"][index]["name"] = typed);
			Row(box.transform, StudioText.Get("hooks.field.type"), "Value kind", row => AdvancedFields.Chips(row, ParameterKinds.Select(k => (ParameterKindName(k), k == kind, (Action)(() => Change(entry, n =>
			{
				JSONNode p = n["parameters"][index];
				p["type"] = k;
				foreach (string gone in new[] { "default", "min", "max", "step", "choices", "source" })
				{
					p.Remove(gone);
				}
				if (k == "number")
				{
					p["default"] = 1;
					p["min"] = 0;
					p["max"] = 100;
					p["step"] = 1;
				}
				if (k == "toggle")
				{
					p["default"] = false;
				}
				if (k == "choice")
				{
					JSONArray choices = new JSONArray();
					choices.Add(StudioText.Get("hooks.new.choice_one"));
					choices.Add(StudioText.Get("hooks.new.choice_two"));
					p["choices"] = choices;
				}
			})))), 16f));
			At(box.transform, entry, StudioText.Get("hooks.field.words"), StudioText.Get("hooks.field.value_words_hint"), parameter["text"].Value, (n, typed) =>
			{
				if (typed.Length == 0)
				{
					n["parameters"][index].Remove("text");
				}
				else
				{
					n["parameters"][index]["text"] = typed;
				}
			});
			switch (kind)
			{
				case "number":
					foreach ((string field, string label) in new[] { ("default", StudioText.Get("hooks.field.default")), ("min", StudioText.Get("hooks.field.min")), ("max", StudioText.Get("hooks.field.max")), ("step", StudioText.Get("hooks.field.step")) })
					{
						string named = field;
						At(box.transform, entry, label, StudioText.Get("hooks.field.number_hint"), parameter.HasKey(field) ? parameter[field].Value : "", (n, typed) =>
						{
							if (typed.Length == 0)
							{
								n["parameters"][index].Remove(named);
							}
							else if (double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
							{
								n["parameters"][index][named] = number;
							}
						}, NumberWidth);
					}
					break;
				case "toggle":
					Row(box.transform, StudioText.Get("hooks.field.default"), "Value default", row => AdvancedFields.Chips(row, new[] { (StudioText.Get("hooks.default.on"), true), (StudioText.Get("hooks.default.off"), false) }.Select(c => (c.Item1, parameter["default"].AsBool == c.Item2, (Action)(() => Change(entry, n => n["parameters"][index]["default"] = c.Item2)))), 16f));
					break;
				case "choice":
				{
					string source = parameter["source"].Value;
					Row(box.transform, StudioText.Get("hooks.field.picks_from"), "Value source", row => AdvancedFields.Chips(row, new[] { (StudioText.Get("hooks.source.own"), (string)null) }.Concat(OfferedSources.Select(o => (SourceName(o), o))).Select(c => (c.Item1, (c.Item2 ?? "") == source, (Action)(() => Change(entry, n =>
					{
						JSONNode p = n["parameters"][index];
						p.Remove("default");
						if (c.Item2 == null)
						{
							p.Remove("source");
							if (!p.HasKey("choices"))
							{
								JSONArray choices = new JSONArray();
								choices.Add(StudioText.Get("hooks.new.choice_one"));
								choices.Add(StudioText.Get("hooks.new.choice_two"));
								p["choices"] = choices;
							}
						}
						else
						{
							p.Remove("choices");
							p["source"] = c.Item2;
						}
					})))), 15f));
					if (source.Length == 0)
					{
						At(box.transform, entry, StudioText.Get("hooks.field.choices"), StudioText.Get("hooks.field.list_words_hint"), string.Join(", ", HookFiles.Children(parameter["choices"]).Select(c => c.Value)), (n, typed) =>
						{
							n["parameters"][index]["choices"] = GameLink.List(typed.Split(',').Select(w => w.Trim()).Where(w => w.Length > 0));
						});
					}
					break;
				}
				default:
					At(box.transform, entry, StudioText.Get("hooks.field.default"), StudioText.Get("hooks.field.value_words_hint"), parameter["default"].Value, (n, typed) =>
					{
						if (typed.Length == 0)
						{
							n["parameters"][index].Remove("default");
						}
						else
						{
							n["parameters"][index]["default"] = typed;
						}
					});
					break;
			}
		}

		/// <summary>What a command runs: a step's kind as chips (a note, a message, one of the game's or the mod's commands, a web page, a folder, the Mods tab, flipping a setting, your C#) and its value under it; a command of several steps says so (they are Advanced's).</summary>
		private void RunField(Transform card, HookEntry entry)
		{
			JSONNode run = entry.Json["run"];
			if (run != null && run.IsArray && run.Count > 1)
			{
				Row(card, StudioText.Get("hooks.field.runs"), "Runs", row => Ui.Text(row, StudioText.Get("hooks.command.steps", ("count", run.Count.ToString(CultureInfo.InvariantCulture))), Ui.BodySize - 4f, false, "muted"));
				return;
			}
			JSONNode step = run != null && run.IsArray ? run[0] : run;
			string[] kinds = { "toast", "popup", "command", "openUrl", "openFolder", "settings", "toggle", "hook" };
			string kind = step is JSONObject held ? kinds.FirstOrDefault(held.HasKey) : null;
			List<(string label, string id)> offered = new List<(string, string)>
			{
				(StudioText.Get("hooks.action.toast"), "toast"),
				(StudioText.Get("hooks.action.popup"), "popup"),
				(StudioText.Get("hooks.action.command"), "command"),
				(StudioText.Get("hooks.action.url"), "openUrl"),
				(StudioText.Get("hooks.action.folder"), "openFolder"),
				(StudioText.Get("hooks.action.settings"), "settings"),
				(StudioText.Get("hooks.action.toggle"), "toggle"),
				(StudioText.Get("hooks.action.hook"), "hook")
			};
			Row(card, StudioText.Get("hooks.field.runs"), "Runs", row => AdvancedFields.Chips(row, offered.Select(k => (k.label, k.id == kind, (Action)(() => Change(entry, n =>
			{
				JSONObject made = new JSONObject();
				made[k.id] = k.id == "settings" ? (JSONNode)true : k.id == "toggle" ? (JSONNode)(files.SettingKeys("toggle").FirstOrDefault() ?? "") : k.id == "openUrl" ? (JSONNode)"https://" : k.id == "command" ? (JSONNode)OfferedGameCommands[0] : k.id == "openFolder" || k.id == "hook" ? (JSONNode)"" : (JSONNode)StudioText.Get("hooks.new.toast_words");
				if (k.id == "popup")
				{
					JSONArray buttons = new JSONArray();
					buttons.Add("BUTTON_OK");
					made["buttons"] = buttons;
				}
				n["run"] = made;
			})))), 16f));
			if (kind == null || kind == "settings")
			{
				return;
			}
			string label = kind == "toast" || kind == "popup" ? StudioText.Get("hooks.field.action_words") : kind == "command" ? StudioText.Get("hooks.field.action_command") : kind == "openUrl" ? StudioText.Get("hooks.field.action_url") : kind == "openFolder" ? StudioText.Get("hooks.field.action_folder") : kind == "toggle" ? StudioText.Get("hooks.field.action_toggle") : StudioText.Get("hooks.field.action_hook");
			string hint = kind == "hook" ? StudioText.Get("hooks.field.action_hook_hint") : kind == "command" ? StudioText.Get("hooks.field.action_command_hint") : "";
			bool wrapped = run != null && run.IsArray;
			Typed(card, null, null, label, hint, false, typed => Take(entry, n => (wrapped ? n["run"][0] : n["run"])[kind] = typed), step[kind].Value);
			if (kind == "command")
			{
				string now = step[kind].Value;
				Row(card, "", "Run command picks", row => AdvancedFields.Chips(row, files.CommandNames.Where(c => c != entry.Name).Concat(OfferedGameCommands).Distinct().Take(10).Select(c => (c, c == now, (Action)(() => Change(entry, n => (wrapped ? n["run"][0] : n["run"])["command"] = c)))), 15f));
			}
		}

		/// <summary>A panel's fields: sections for another's panel (the developer menu, or a panel of the mod's: chips), or a panel of the mod's own (its id and title); then each section (its id, title and rows: each row's command, picked from the mod's commands or typed, its control and its button's words, Remove), + Add a row, + Add a section.</summary>
		private void PanelFields(Transform card, HookEntry entry)
		{
			if (entry.IntoPanel)
			{
				string into = entry.Text("panel");
				List<string> panels = new[] { HookKinds.DevMenu }.Concat(files.PanelNames).Distinct().ToList();
				if (!panels.Contains(into))
				{
					panels.Add(into);
				}
				Row(card, StudioText.Get("hooks.field.goes_in"), "Goes in", row => AdvancedFields.Chips(row, panels.Select(p => (PanelWords(p), p == into, (Action)(() => Change(entry, n => n["panel"] = p)))), 16f));
			}
			else
			{
				Typed(card, entry, "id", StudioText.Get("hooks.field.id"), StudioText.Get("hooks.field.id_hint"));
				Typed(card, entry, "title", StudioText.Get("hooks.field.title"), StudioText.Get("hooks.field.words_hint"));
			}
			List<JSONNode> sections = HookFiles.Children(entry.Json["sections"]).ToList();
			for (int i = 0; i < sections.Count; i++)
			{
				SectionFields(card, entry, i, sections[i], sections.Count);
			}
			HorizontalLayoutGroup more = Ui.Row(card, 10f, null, "Add section row");
			WorkbenchUi.Small(more.transform, StudioText.Get("hooks.add_section"), () => Change(entry, n =>
			{
				JSONArray list = (JSONArray)n["sections"];
				JSONObject section = new JSONObject();
				HashSet<string> taken = new HashSet<string>(list.Children.Select(s => s["id"].Value), StringComparer.Ordinal);
				int number = 1;
				while (taken.Contains("section" + number))
				{
					number++;
				}
				section["id"] = "section" + number;
				section["title"] = StudioText.Get("hooks.new.section_title");
				JSONArray rows = new JSONArray();
				JSONObject row = new JSONObject();
				row["command"] = files.CommandNames.FirstOrDefault() ?? "game.healParty";
				rows.Add(row);
				section["rows"] = rows;
				list.Add(section);
			}), ButtonKind.Plain, 190f, 38f).name = "Add a section";
			Ui.Space(more.transform);
		}

		/// <summary>One section of a panel: its id and title, each row (its command, picked from the mod's commands or typed, its control, its button's words, Remove), + Add a row, and Remove section when it isn't the panel's only one.</summary>
		private void SectionFields(Transform card, HookEntry entry, int index, JSONNode section, int count)
		{
			VerticalLayoutGroup box = Ui.Card(card, Ui.Pad(14, 14, 10, 10), 4f, "panel");
			box.name = "Section " + index;
			HorizontalLayoutGroup head = Ui.Row(box.transform, 10f, null, "Section head");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI title = Ui.Text(head.transform, StudioText.Get("hooks.section_title", ("title", section["title"].Value)), 19f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(title, flexibleWidth: 1f).minWidth = 0f;
			if (count > 1)
			{
				WorkbenchUi.Small(head.transform, StudioText.Get("hooks.remove"), () => Change(entry, n => ((JSONArray)n["sections"]).Remove(index)), ButtonKind.Danger, 100f, 36f).name = "Remove section";
			}
			At(box.transform, entry, StudioText.Get("hooks.field.id"), StudioText.Get("hooks.field.section_id_hint"), section["id"].Value, (n, typed) => n["sections"][index]["id"] = typed);
			At(box.transform, entry, StudioText.Get("hooks.field.title"), StudioText.Get("hooks.field.words_hint"), section["title"].Value, (n, typed) => n["sections"][index]["title"] = typed);
			List<JSONNode> rows = HookFiles.Children(section["rows"]).ToList();
			for (int j = 0; j < rows.Count; j++)
			{
				RowFields(box.transform, entry, index, j, rows[j], rows.Count);
			}
			HorizontalLayoutGroup more = Ui.Row(box.transform, 10f, null, "Add row row");
			WorkbenchUi.Small(more.transform, StudioText.Get("hooks.add_row"), () => Change(entry, n =>
			{
				JSONObject row = new JSONObject();
				row["command"] = files.CommandNames.FirstOrDefault() ?? "game.healParty";
				((JSONArray)n["sections"][index]["rows"]).Add(row);
			}), ButtonKind.Plain, 160f, 36f).name = "Add a row";
			Ui.Space(more.transform);
		}

		/// <summary>A row of a section: the command it runs (the mod's as chips, or typed: another's with a dot, game.addGold), its control as chips, where it shows (its command's places unless picked), its button's words, Remove when it isn't the section's only row.</summary>
		private void RowFields(Transform box, HookEntry entry, int section, int index, JSONNode row, int count)
		{
			string command = row["command"].Value;
			string control = row["control"].Value.Length > 0 ? row["control"].Value : "button";
			HorizontalLayoutGroup head = Ui.Row(box, 10f, null, "Row head " + index);
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(head.transform, StudioText.Get("hooks.row_title", ("number", (index + 1).ToString(CultureInfo.InvariantCulture)), ("command", command)), Ui.BodySize - 4f, true, "muted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			if (count > 1)
			{
				WorkbenchUi.Small(head.transform, StudioText.Get("hooks.remove"), () => Change(entry, n => ((JSONArray)n["sections"][section]["rows"]).Remove(index)), ButtonKind.Danger, 100f, 34f).name = "Remove row";
			}
			At(box, entry, StudioText.Get("hooks.field.row_command"), StudioText.Get("hooks.field.row_command_hint"), command, (n, typed) => n["sections"][section]["rows"][index]["command"] = typed);
			List<string> mine = files.CommandNames;
			if (mine.Count > 0)
			{
				Row(box, "", "Row command picks", row2 => AdvancedFields.Chips(row2, mine.Take(10).Select(c => (c, c == command, (Action)(() => Change(entry, n => n["sections"][section]["rows"][index]["command"] = c)))), 15f));
			}
			Row(box, StudioText.Get("hooks.field.control"), "Row control", row2 => AdvancedFields.Chips(row2, Controls.Select(c => (ControlName(c), c == control, (Action)(() => Change(entry, n =>
			{
				if (c == "button")
				{
					n["sections"][section]["rows"][index].Remove("control");
				}
				else
				{
					n["sections"][section]["rows"][index]["control"] = c;
				}
			})))), 15f));
			RowPlacesField(box, entry, section, index, row);
			At(box, entry, StudioText.Get("hooks.field.button"), StudioText.Get("hooks.field.button_hint"), row["button"].Value, (n, typed) =>
			{
				if (typed.Length == 0)
				{
					n["sections"][section]["rows"][index].Remove("button");
				}
				else
				{
					n["sections"][section]["rows"][index]["button"] = typed;
				}
			});
		}

		/// <summary>A key's fields: its key (the Mods-tab setting's), words, keys, what pressing it does (opens a panel: the developer menu or one of the mod's; runs a command: one of the mod's or typed), where it works and its tip.</summary>
		private void KeyFields(Transform card, HookEntry entry)
		{
			Typed(card, entry, "key", StudioText.Get("hooks.field.key"), StudioText.Get("hooks.field.key_hint_key"));
			Typed(card, entry, "text", StudioText.Get("hooks.field.words"), StudioText.Get("hooks.field.words_hint"));
			Typed(card, entry, "default", StudioText.Get("hooks.field.keys"), StudioText.Get("hooks.field.keys_hint_key"));
			bool panel = entry.Text("panel").Length > 0;
			Row(card, StudioText.Get("hooks.field.when_pressed"), "Key does", row => AdvancedFields.Chips(row, new[] { (StudioText.Get("hooks.key.opens_panel"), true), (StudioText.Get("hooks.key.runs_command"), false) }.Select(c => (c.Item1, c.Item2 == panel, (Action)(() => Change(entry, n =>
			{
				n.Remove(c.Item2 ? "command" : "panel");
				n.Remove("args");
				if (c.Item2)
				{
					n["panel"] = files.PanelNames.FirstOrDefault() ?? HookKinds.DevMenu;
				}
				else
				{
					n["command"] = files.CommandNames.FirstOrDefault() ?? OfferedGameCommands[0];
				}
			})))), 16f));
			if (panel)
			{
				string now = entry.Text("panel");
				List<string> panels = new[] { HookKinds.DevMenu }.Concat(files.PanelNames).Distinct().ToList();
				Row(card, StudioText.Get("hooks.field.opens"), "Key panel", row => AdvancedFields.Chips(row, panels.Select(p => (PanelWords(p), p == now, (Action)(() => Change(entry, n => n["panel"] = p)))), 16f));
			}
			else
			{
				string now = entry.Text("command");
				Typed(card, entry, "command", StudioText.Get("hooks.field.row_command"), StudioText.Get("hooks.field.row_command_hint"));
				Row(card, "", "Key command picks", row => AdvancedFields.Chips(row, files.CommandNames.Concat(OfferedGameCommands).Distinct().Take(10).Select(c => (c, c == now, (Action)(() => Change(entry, n => n["command"] = c)))), 15f));
			}
			PlacesField(card, entry, n => n, StudioText.Get("hooks.field.works_on"));
			Typed(card, entry, "tip", StudioText.Get("hooks.field.tip"), StudioText.Get("hooks.field.key_tip_hint"), true);
		}

		/// <summary>Where a command or key works, as chips of the places (the title screen, the atlas, the map, a tavern, a fight): none picked or all is any screen ("where" left out).</summary>
		private void PlacesField(Transform card, HookEntry entry, Func<JSONObject, JSONObject> at, string label)
		{
			List<string> where = entry.Words("where");
			bool any = where.Count == 0 || where.Contains("any");
			Row(card, label, "Works on", row => AdvancedFields.Chips(row, new[] { (CommandWords.Place("any"), "any") }.Concat(CommandWords.PlaceWords.Select(w => (CommandWords.Place(w), w))).Select(c => (c.Item1, c.Item2 == "any" ? any : !any && where.Contains(c.Item2), (Action)(() => Change(entry, n =>
			{
				JSONObject held = at(n);
				if (c.Item2 == "any")
				{
					held.Remove("where");
					return;
				}
				List<string> now = any ? new List<string>() : where.ToList();
				if (!now.Remove(c.Item2))
				{
					now.Add(c.Item2);
				}
				if (now.Count == 0 || now.Count == CommandWords.PlaceWords.Length)
				{
					held.Remove("where");
					return;
				}
				held["where"] = GameLink.List(CommandWords.PlaceWords.Where(now.Contains));
			})))), 15f));
		}

		/// <summary>Where a panel's row shows, as chips: as its command (its "where" left out), or the places picked (the title screen, the atlas, the map, a tavern, a fight).</summary>
		private void RowPlacesField(Transform box, HookEntry entry, int section, int index, JSONNode row)
		{
			List<string> where = HookFiles.Children(row["where"]).Select(w => w.Value).Concat(row["where"] != null && !row["where"].IsArray && row["where"].Value.Length > 0 ? new[] { row["where"].Value } : new string[0]).ToList();
			bool own = where.Count == 0;
			Row(box, StudioText.Get("hooks.field.shows_on"), "Row shows on", line => AdvancedFields.Chips(line, new[] { (StudioText.Get("hooks.row.as_command"), (string)null) }.Concat(CommandWords.PlaceWords.Select(w => (CommandWords.Place(w), w))).Select(c => (c.Item1, c.Item2 == null ? own : where.Contains(c.Item2), (Action)(() => Change(entry, n =>
			{
				JSONNode held = n["sections"][section]["rows"][index];
				if (c.Item2 == null)
				{
					held.Remove("where");
					return;
				}
				List<string> now = where.ToList();
				if (!now.Remove(c.Item2))
				{
					now.Add(c.Item2);
				}
				if (now.Count == 0)
				{
					held.Remove("where");
					return;
				}
				held["where"] = GameLink.List(CommandWords.PlaceWords.Where(now.Contains));
			})))), 15f));
		}

		/// <summary>A yes-or-no field as two chips (Yes, No), No leaving the field out.</summary>
		private void YesNo(Transform card, HookEntry entry, string field, string label)
		{
			bool on = entry.Json[field].AsBool;
			Row(card, label, label, row => AdvancedFields.Chips(row, new[] { (StudioText.Get("hooks.yes"), true), (StudioText.Get("hooks.no"), false) }.Select(c => (c.Item1, c.Item2 == on, (Action)(() => Change(entry, n =>
			{
				if (c.Item2)
				{
					n[field] = true;
				}
				else
				{
					n.Remove(field);
				}
			})))), 16f));
		}

		/// <summary>A typed field for a value inside an entry (a parameter's, a section's, a row's): set writes the words typed into a copy of its JSON, checked as the game reads it.</summary>
		private void At(Transform parent, HookEntry entry, string label, string hint, string now, Action<JSONObject, string> set, float width = -1f)
		{
			Typed(parent, null, null, label, hint, false, typed => Take(entry, n => set(n, typed)), now, width);
		}

		/// <summary>What a command, a panel's sections or a key does, in words.</summary>
		public static string DescribeCommandKinds(HookEntry entry)
		{
			switch (entry.Kind)
			{
				case HookKinds.Command:
				{
					string words = entry.Text("text").Length > 0 ? entry.Text("text") : entry.Name;
					string said = StudioText.Get("hooks.does.command", ("words", words), ("where", CommandWords.Where(entry.Words("where"))), ("action", RunWords(entry.Json["run"])));
					if (entry.Json["changesSave"].AsBool)
					{
						said += " " + StudioText.Get("hooks.does.command_save");
					}
					if (entry.Json["cheat"].AsBool)
					{
						said += " " + StudioText.Get("hooks.does.command_cheat");
					}
					return said;
				}
				case HookKinds.Key:
				{
					string does = entry.Text("panel").Length > 0 ? StudioText.Get("hooks.does.key_panel", ("panel", PanelWords(entry.Text("panel")))) : StudioText.Get("hooks.does.key_command", ("command", entry.Text("command")));
					return StudioText.Get("hooks.does.key", ("keys", entry.Text("default").Length > 0 ? entry.Text("default") : "BackQuote"), ("where", CommandWords.Where(entry.Words("where"))), ("does", does));
				}
				default:
				{
					List<JSONNode> sections = HookFiles.Children(entry.Json["sections"]).ToList();
					string count = StudioText.Plural("hooks.does.sections", sections.Count);
					string rows = StudioText.Plural("hooks.does.rows", sections.Sum(s => HookFiles.Children(s["rows"]).Count()));
					return entry.IntoPanel ? StudioText.Get("hooks.does.sections_in", ("sections", count), ("panel", PanelWords(entry.Text("panel"))), ("rows", rows)) : StudioText.Get("hooks.does.own_panel", ("title", entry.Text("title")), ("sections", count), ("rows", rows));
				}
			}
		}

		/// <summary>What a command's run does, in words: its one step's action (a game or mod command named), else how many steps.</summary>
		public static string RunWords(JSONNode run)
		{
			if (run != null && run.IsArray && run.Count > 1)
			{
				return StudioText.Get("hooks.does.action_steps", ("count", run.Count.ToString(CultureInfo.InvariantCulture)));
			}
			JSONNode step = run != null && run.IsArray ? run[0] : run;
			if (step is JSONObject held && held.HasKey("command"))
			{
				return StudioText.Get("hooks.does.action_command", ("command", held["command"].Value));
			}
			return ActionWords(step);
		}

		/// <summary>A panel in words: the developer menu (the key under Escape), else the panel's id.</summary>
		public static string PanelWords(string panel)
		{
			return panel == HookKinds.DevMenu ? StudioText.Get("hooks.panel.dev_menu") : StudioText.Get("hooks.panel.named", ("panel", panel ?? ""));
		}

		/// <summary>A row's control in words.</summary>
		public static string ControlName(string control)
		{
			switch (control)
			{
				case "switch":
					return StudioText.Get("hooks.control.switch");
				case "number":
					return StudioText.Get("hooks.control.number");
				case "slider":
					return StudioText.Get("hooks.control.slider");
				case "picker":
					return StudioText.Get("hooks.control.picker");
				case "pickerNumber":
					return StudioText.Get("hooks.control.picker_number");
				case "twoPickers":
					return StudioText.Get("hooks.control.two_pickers");
				default:
					return StudioText.Get("hooks.control.button");
			}
		}

		/// <summary>A value's kind in words.</summary>
		public static string ParameterKindName(string kind)
		{
			switch (kind)
			{
				case "text":
					return StudioText.Get("hooks.value.text");
				case "toggle":
					return StudioText.Get("hooks.value.toggle");
				case "choice":
					return StudioText.Get("hooks.value.choice");
				default:
					return StudioText.Get("hooks.value.number");
			}
		}

		/// <summary>A picker source in words.</summary>
		public static string SourceName(string source)
		{
			switch (source)
			{
				case "party":
					return StudioText.Get("hooks.source.party");
				case "fightUnits":
					return StudioText.Get("hooks.source.fight_units");
				case "heroes":
					return StudioText.Get("hooks.source.heroes");
				case "units":
					return StudioText.Get("hooks.source.units");
				case "recruits":
					return StudioText.Get("hooks.source.recruits");
				case "abilities":
					return StudioText.Get("hooks.source.abilities");
				case "modifiers":
					return StudioText.Get("hooks.source.modifiers");
				case "items":
					return StudioText.Get("hooks.source.items");
				case "quests":
					return StudioText.Get("hooks.source.quests");
				case "nodes":
					return StudioText.Get("hooks.source.nodes");
				default:
					return source;
			}
		}
	}
}
