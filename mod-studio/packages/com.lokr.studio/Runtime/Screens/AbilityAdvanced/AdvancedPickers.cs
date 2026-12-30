using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The advanced view's popovers: adding an action (a search over every action the game's parser knows, the ones the game's abilities use most first, then by group, each with its plain name, the game's name and what it does), adding an event, the names a formula can read where it is (its values, the names the actions around it make, the game's own names there with what they stand for, and what the game's abilities write there), the points of the caster's body for a place, and help writing a formula (how, the expr() trap, its names, the bodies' points, a hit's tags and the game's functions, searchable).</summary>
	public static class AdvancedPickers
	{
		/// <summary>The action list's width.</summary>
		public const float PickerWidth = 600f;

		/// <summary>How many actions the most used group shows.</summary>
		public const int MostUsed = 8;

		/// <summary>Opens the action list under an anchor (the actions of a format: the session's, with its mods' C# ones; the content set in use's when null); picked is given the action's game name; with csharp, Add a C# action… first, which closes the list and calls it.</summary>
		public static Popover Actions(RectTransform layer, RectTransform anchor, Action<string> picked, AdvancedFormat format = null, Action csharp = null)
		{
			format = format ?? AdvancedFormat.Current;
			return Placed(Popover.Show(layer, anchor, StudioText.Get("ability_advanced.picker.title"), (pop, panel) =>
			{
				if (csharp != null)
				{
					CSharpRow(pop, panel, csharp);
				}
				RectTransform list = null;
				TMP_InputField search = AdvancedFields.Field(panel, "", StudioText.Get("ability_advanced.picker.search"), null, text => FillActions(pop, list, text, picked, format));
				ScrollRect scroll = Ui.List(panel, out list, 4f);
				Ui.Size(scroll, height: 430f);
				FillActions(pop, list, "", picked, format);
				Ui.Focus(search);
			}, PickerWidth));
		}

		/// <summary>A popover laid out and clipped where it was placed at once (its lists' masks would otherwise clip it where it first opened until the next frame is drawn).</summary>
		public static Popover Placed(Popover popover)
		{
			Canvas.ForceUpdateCanvases();
			return popover;
		}

		/// <summary>The actions of a format (the content set in use's when null) matching a search (in their plain name, the game's name or what they do), then by group; first: with nothing searched the most used, with a search those named by it (its plain name or the game's just what is typed, If for "if", then those starting with it), at most MostUsed.</summary>
		public static List<(ActionGroup group, List<ActionSpec> actions)> Matching(string search, out List<ActionSpec> first, AdvancedFormat format = null)
		{
			format = format ?? AdvancedFormat.Current;
			string wanted = (search ?? "").Trim().ToLowerInvariant();
			Func<ActionSpec, bool> matches = spec => wanted.Length == 0 || spec.Name.ToLowerInvariant().Contains(wanted) || AdvancedWords.Action(spec.Name).ToLowerInvariant().Contains(wanted) || (AdvancedNames.ActionText(spec.Name) ?? "").ToLowerInvariant().Contains(wanted);
			Dictionary<string, int> counts = GameAbilityUsage.Game.ActionCounts;
			first = wanted.Length > 0 ? Named(format, wanted) : format.Actions.Values.Where(a => counts.ContainsKey(a.Name)).OrderByDescending(a => counts[a.Name]).Take(MostUsed).ToList();
			return format.Actions.Values.Where(matches).GroupBy(a => a.Group).OrderBy(g => g.Key).Select(g => (g.Key, g.OrderBy(a => AdvancedWords.Action(a.Name), StringComparer.CurrentCulture).ToList())).ToList();
		}

		/// <summary>The actions a search (lower case) names: their plain name or the game's just what is typed first, then those starting with it, each by its plain name, at most MostUsed.</summary>
		private static List<ActionSpec> Named(AdvancedFormat format, string wanted)
		{
			Func<ActionSpec, int> rank = spec =>
			{
				string plain = AdvancedWords.Action(spec.Name).ToLowerInvariant();
				string game = spec.Name.ToLowerInvariant();
				return plain == wanted || game == wanted ? 0 : plain.StartsWith(wanted, StringComparison.Ordinal) || game.StartsWith(wanted, StringComparison.Ordinal) ? 1 : 2;
			};
			return format.Actions.Values.Select(a => (spec: a, rank: rank(a))).Where(r => r.rank < 2).OrderBy(r => r.rank).ThenBy(r => AdvancedWords.Action(r.spec.Name), StringComparer.CurrentCulture).Select(r => r.spec).Take(MostUsed).ToList();
		}

		private static void FillActions(Popover popover, RectTransform list, string search, Action<string> picked, AdvancedFormat format)
		{
			if (list == null)
			{
				return;
			}
			for (int i = list.childCount - 1; i >= 0; i--)
			{
				UnityEngine.Object.DestroyImmediate(list.GetChild(i).gameObject);
			}
			List<(ActionGroup group, List<ActionSpec> actions)> groups = Matching(search, out List<ActionSpec> first, format);
			if (first.Count > 0)
			{
				AdvancedFields.Heading(list, string.IsNullOrWhiteSpace(search) ? StudioText.Get("ability_advanced.picker.most_used") : StudioText.Get("ability_advanced.picker.named", ("search", search.Trim())), 17f);
				foreach (ActionSpec spec in first)
				{
					Row(popover, list, spec, picked);
				}
			}
			foreach ((ActionGroup group, List<ActionSpec> actions) in groups)
			{
				AdvancedFields.Heading(list, AdvancedNames.Group(group.ToString()) ?? group.ToString(), 17f);
				foreach (ActionSpec spec in actions)
				{
					Row(popover, list, spec, picked);
				}
			}
			if (groups.Count == 0)
			{
				AdvancedFields.Note(list, StudioText.Get("ability_advanced.picker.none", ("search", search)));
			}
		}

		private static void Row(Popover popover, RectTransform list, ActionSpec spec, Action<string> picked)
		{
			Image face = Ui.Image(list, "input", null, "Action " + spec.Name);
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
			words.padding = Ui.Pad(12, 12, 6, 8);
			words.spacing = 0f;
			words.childControlWidth = true;
			words.childControlHeight = true;
			words.childForceExpandWidth = true;
			words.childForceExpandHeight = false;
			AdvancedFields.Label(face.transform, AdvancedWords.Action(spec.Name), spec.Name);
			string text = AdvancedNames.ActionText(spec.Name);
			if (!string.IsNullOrEmpty(text))
			{
				AdvancedFields.Note(face.transform, text, 15f);
			}
			string name = spec.Name;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				popover.Close();
				picked(name);
			});
		}

		/// <summary>The row adding a C# action of the mod's own (its script written from a template and opened in the modder's code editor: CSharpActionDialog).</summary>
		private static void CSharpRow(Popover popover, Transform panel, Action csharp)
		{
			Image face = Ui.Image(panel, "input", null, "Add a C# action");
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
			words.padding = Ui.Pad(12, 12, 6, 8);
			words.spacing = 0f;
			words.childControlWidth = true;
			words.childControlHeight = true;
			words.childForceExpandWidth = true;
			words.childForceExpandHeight = false;
			Ui.Text(face.transform, StudioText.Get("csharp.add.row"), AdvancedFields.TextSize, true, "slotNumber");
			AdvancedFields.Note(face.transform, StudioText.Get("csharp.add.row_text"), 15f);
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				popover.Close();
				csharp();
			});
		}

		/// <summary>Opens the events an ability or a modifier can add (those it hasn't, the game's never-sent ones left out) under an anchor.</summary>
		public static Popover Events(RectTransform layer, RectTransform anchor, IEnumerable<string> events, bool modifier, Action<string> picked)
		{
			return Placed(Popover.Show(layer, anchor, StudioText.Get("ability_advanced.event.pick"), (pop, panel) =>
			{
				Popover.Choices(pop, panel, events.Select(e => (AdvancedWords.Event(e, modifier), StudioText.Get("ability_advanced.event.note", ("text", AdvancedWords.EventText(e, modifier) ?? ""), ("name", e)), false, (Action)(() => picked(e)))).ToList(), 470f);
			}, 520f));
		}

		/// <summary>Opens the names a formula at a path can read under an anchor; picked is given the text to put in (%name, expr(%name) for a formula value, or a value the game's abilities write there).</summary>
		public static Popover Names(RectTransform layer, RectTransform anchor, AdvancedSession session, JsonPath path, string action, string param, Action<string> picked)
		{
			return Placed(Popover.Show(layer, anchor, StudioText.Get("ability_advanced.targets.title"), (pop, panel) =>
			{
				ScrollRect scroll = Ui.List(panel, out RectTransform content, 4f);
				Ui.Size(scroll, height: 420f);
				NameRows(pop, content, session, path, action, param, picked);
			}, 520f));
		}

		/// <summary>The names a formula can read, as rows to click.</summary>
		private static void NameRows(Popover popover, RectTransform content, AdvancedSession session, JsonPath path, string action, string param, Action<string> picked)
		{
			(List<string> values, List<string> around, List<string> game) = session.NamesAt(path);
			Dictionary<string, string> types = AdvancedValues.All(session.Json).GroupBy(v => v.name).ToDictionary(g => g.Key, g => g.First().type);
			if (values.Count > 0)
			{
				AdvancedFields.Heading(content, StudioText.Get("ability_advanced.targets.values"), 16f);
				foreach (string value in values)
				{
					string text = types.TryGetValue(value, out string type) && type == "FIELD_EXPRESSION" ? "expr(%" + value + ")" : "%" + value;
					Choice(popover, content, text, AdvancedNames.ValueType(type ?? "") ?? "", picked);
				}
			}
			if (around.Count > 0)
			{
				AdvancedFields.Heading(content, StudioText.Get("ability_advanced.targets.iterators"), 16f);
				foreach (string name in around)
				{
					Choice(popover, content, "%" + name, AdvancedNames.Variable(name) ?? "", picked);
				}
			}
			if (param != null && AdvancedNamePickers.PlaceParams.Contains(param))
			{
				PointRows(popover, content, session, "", picked);
			}
			if (game.Count > 0)
			{
				AdvancedFields.Heading(content, StudioText.Get("ability_advanced.targets.game"), 16f);
				foreach (string name in game)
				{
					Choice(popover, content, "%" + name, AdvancedNames.Variable(name) ?? "", picked);
				}
			}
			IReadOnlyList<string> used = action != null && param != null ? GameAbilityUsage.Game.ValuesOf(action, param, 10) : Array.Empty<string>();
			if (used.Count > 0)
			{
				AdvancedFields.Heading(content, StudioText.Get("ability_advanced.targets.used"), 16f);
				foreach (string value in used)
				{
					Choice(popover, content, value, "", picked);
				}
			}
		}

		/// <summary>The points of the caster's body and the usual ones on the target as rows to click (AdvancedNamePickers.Points: unitPosition(%SOURCE, #CastPoint)), those matching a search when one is typed.</summary>
		private static void PointRows(Popover popover, RectTransform content, AdvancedSession session, string wanted, Action<string> picked)
		{
			List<(string text, string note)> points = AdvancedNamePickers.Points(session).Where(p => wanted.Length == 0 || p.text.ToLowerInvariant().Contains(wanted) || p.note.ToLowerInvariant().Contains(wanted)).ToList();
			if (points.Count == 0)
			{
				return;
			}
			AdvancedFields.Heading(content, StudioText.Get("ability_advanced.points.heading"), 16f);
			foreach ((string text, string note) in points)
			{
				Choice(popover, content, text, note, picked);
			}
		}

		/// <summary>A hit's tags as chips to put in a formula (#RAY: hasTags(hitTags(%HIT), #RAY)), the mod's own first, each in words, those matching a search when one is typed.</summary>
		private static void TagRows(Popover popover, RectTransform content, AdvancedSession session, string wanted, Action<string> insert)
		{
			List<string> tags = TypedNames.ModHitTags(session.Editor.ModRoot, session.Json).Concat(TypedNames.HitTags).Where(t => wanted.Length == 0 || t.ToLowerInvariant().Contains(wanted) || AdvancedNamePickers.TagWords(t).ToLowerInvariant().Contains(wanted)).ToList();
			if (tags.Count == 0)
			{
				return;
			}
			AdvancedFields.Heading(content, StudioText.Get("ability_advanced.help.tags"), 16f);
			AdvancedFields.Note(content, StudioText.Get("ability_advanced.help.tags_text"), 15f);
			FlowLayout flow = SentenceView.Flow(content, "Tags");
			flow.wordGap = 6f;
			foreach (string tag in tags)
			{
				string text = "#" + tag;
				ThemedButton chip = AdvancedFields.Small(flow.transform, AdvancedNamePickers.TagWords(tag), () =>
				{
					popover.Close();
					insert(text);
				}, "slotNumber", 15f);
				chip.name = "Tag " + tag;
			}
		}

		private static void Choice(Popover popover, Transform parent, string text, string note, Action<string> picked)
		{
			Image face = Ui.Image(parent, "input", null, "Name");
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			VerticalLayoutGroup row = face.gameObject.AddComponent<VerticalLayoutGroup>();
			row.padding = Ui.Pad(12, 12, 5, 7);
			row.spacing = 1f;
			row.childControlWidth = true;
			row.childControlHeight = true;
			row.childForceExpandWidth = true;
			row.childForceExpandHeight = false;
			TextMeshProUGUI shown = Ui.Text(face.transform, text, 16f, true, "slotNumber");
			shown.richText = false;
			if (!string.IsNullOrEmpty(note))
			{
				TextMeshProUGUI meaning = Ui.Text(face.transform, note, 15f, false, "muted");
				meaning.richText = false;
			}
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				popover.Close();
				picked(text);
			});
		}

		/// <summary>The formula help's usual width, in canvas units.</summary>
		public const float FormulaWidth = 560f;

		/// <summary>The narrowest the formula help gets to stay clear of what it opens beside, in canvas units.</summary>
		public const float FormulaLeast = 380f;

		/// <summary>Opens help writing a formula under an anchor (width: its width, FormulaWidth unless given): how formulas are written, the expr() trap, the names it can read here and the game's functions (searchable, those with words first); insert is given what was clicked.</summary>
		public static Popover Formula(RectTransform layer, RectTransform anchor, AdvancedSession session, JsonPath path, string action, string param, Action<string> insert, float width = FormulaWidth)
		{
			return Placed(Popover.Show(layer, anchor, StudioText.Get("ability_advanced.help.title"), (pop, panel) =>
			{
				AdvancedFields.Note(panel, StudioText.Get("ability_advanced.help.text"), 16f, "text");
				AdvancedFields.Note(panel, StudioText.Get("ability_advanced.help.expr"), 16f, "slotStatus");
				AdvancedFields.Note(panel, StudioText.Get("ability_advanced.help.insert"), 15f);
				RectTransform list = null;
				Ui.Focus(AdvancedFields.Field(panel, "", StudioText.Get("ability_advanced.help.search"), null, text => FillFormula(pop, list, session, path, action, param, text, insert)));
				ScrollRect scroll = Ui.List(panel, out list, 4f);
				Ui.Size(scroll, height: 330f);
				FillFormula(pop, list, session, path, action, param, "", insert);
			}, width));
		}

		private static void FillFormula(Popover popover, RectTransform list, AdvancedSession session, JsonPath path, string action, string param, string search, Action<string> insert)
		{
			if (list == null)
			{
				return;
			}
			for (int i = list.childCount - 1; i >= 0; i--)
			{
				UnityEngine.Object.DestroyImmediate(list.GetChild(i).gameObject);
			}
			string wanted = (search ?? "").Trim().ToLowerInvariant();
			if (wanted.Length == 0)
			{
				NameRows(popover, list, session, path, action, param, insert);
			}
			if (wanted.Length > 0 || param == null || !AdvancedNamePickers.PlaceParams.Contains(param))
			{
				PointRows(popover, list, session, wanted, insert);
			}
			TagRows(popover, list, session, wanted, insert);
			AdvancedFields.Heading(list, StudioText.Get("ability_advanced.help.functions"), 16f);
			List<string> functions = session.Format.Functions.Where(f => wanted.Length == 0 || f.ToLowerInvariant().Contains(wanted) || (AdvancedNames.Function(f) ?? "").ToLowerInvariant().Contains(wanted)).ToList();
			foreach (string function in functions.Where(f => AdvancedNames.Function(f) != null))
			{
				Choice(popover, list, function + "(", AdvancedNames.Function(function), insert);
			}
			List<string> plain = functions.Where(f => AdvancedNames.Function(f) == null).ToList();
			if (plain.Count > 0)
			{
				AdvancedFields.Note(list, StudioText.Get("ability_advanced.help.more"), 15f);
				FlowLayout flow = SentenceView.Flow(list, "Functions");
				flow.wordGap = 6f;
				foreach (string function in plain)
				{
					string text = function + "(";
					AdvancedFields.Small(flow.transform, function, () =>
					{
						popover.Close();
						insert(text);
					}, "slotNumber", 15f);
				}
			}
		}
	}
}
