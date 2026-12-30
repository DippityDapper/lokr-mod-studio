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
	/// <summary>The advanced view's panel for the part picked in its tree: the settings (by section, each field with its plain name, the game's name small, its value's editor of its kind and its problems beside it; a parent's fields shown), the values, an event, an action (moved, copied, switched off, deleted; each parameter as the game reads it, needed or left out with its default, lists to add to, a target helper, values passed, CallFunction's own parameters, the game's other parameters, its JSON), a list in an action, the modifiers and a modifier (its fields, stats, states, its players' texts, the actions giving it and their turns, its events), the AI and the named brains (what each goes for, Change in the AI editor; a named brain renamed, deleted, the actions naming it) with their JSON. Every change goes through the session (AdvancedSession) and the screen lays itself out again.</summary>
	public sealed class AdvancedDetail
	{
		private readonly AdvancedSession session;

		private readonly RectTransform layer;

		private readonly Action refresh;

		private readonly AdvancedFormat format;

		private AdvancedDetail(AdvancedSession session, RectTransform layer, Action refresh)
		{
			this.session = session;
			this.layer = layer;
			this.refresh = refresh;
			format = session.Format;
		}

		/// <summary>Lays the panel of a part out in content; layer is where its popovers open, refresh lays the view out again (after a pick that changes no JSON).</summary>
		public static void Build(Transform content, AdvancedSession session, OutlineNode node, RectTransform layer, Action refresh)
		{
			AdvancedDetail detail = new AdvancedDetail(session, layer, refresh);
			switch (node.Kind)
			{
				case OutlineKind.Settings:
					detail.Settings(content);
					break;
				case OutlineKind.Values:
					detail.Values(content);
					break;
				case OutlineKind.Event:
					detail.Event(content, node);
					break;
				case OutlineKind.Action:
					detail.Action(content, node);
					break;
				case OutlineKind.List:
				case OutlineKind.Handler:
					detail.List(content, node);
					break;
				case OutlineKind.Modifiers:
					detail.Modifiers(content);
					break;
				case OutlineKind.Modifier:
					detail.Modifier(content, node);
					break;
				default:
					detail.Ai(content, node);
					break;
			}
		}

		private OrderedJson Json => session.Json;

		private HashSet<string> neededSettings = new HashSet<string>();

		private void Settings(Transform content)
		{
			AdvancedFields.Note(content, StudioText.Get("ability_advanced.view.advanced_hint"), 16f);
			WholeJson(content);
			OrderedJson ability = Json;
			OrderedJson resolved = GameAbilityUsage.Game.Resolved(ability, session.Others);
			string parent = ability[AdvancedFormat.ParentField]?.Text;
			HashSet<string> flags = AdvancedChecks.FlagSet(resolved["AbilityBehavior"]?.Text);
			neededSettings = new HashSet<string>(AdvancedChecks.NeededFields(resolved));
			foreach (FieldSection section in Enum.GetValues(typeof(FieldSection)))
			{
				AdvancedFields.Heading(content, SectionName(section));
				if (section == FieldSection.Area && !flags.Contains("AOE") && !format.AbilityFields.Any(f => f.section == FieldSection.Area && ability[f.field.Name] != null))
				{
					AdvancedFields.Note(content, StudioText.Get("ability_advanced.detail.ignored"));
					AdvancedFields.Divider(content);
					continue;
				}
				foreach ((ParamSpec field, FieldSection fieldSection) in format.AbilityFields.Where(f => f.section == section))
				{
					OrderedJson inherited = ability[field.Name] == null && parent != null ? resolved[field.Name] : null;
					Row(content, field, JsonPath.Root.Key(field.Name), null, false, inherited, parent);
				}
				if (section == FieldSection.Text)
				{
					Description(content);
				}
				AdvancedFields.Divider(content);
			}
			List<KeyValuePair<string, OrderedJson>> other = ability.Members.Where(m => !AdvancedFormat.IsEventName(m.Key) && format.AbilityField(m.Key) == null && m.Key != AdvancedFormat.ValuesField && m.Key != AdvancedFormat.ModifiersField && m.Key != AdvancedFormat.AiField && !m.Key.StartsWith(AdvancedFormat.BrainPrefix, StringComparison.Ordinal)).ToList();
			if (other.Count > 0)
			{
				AdvancedFields.Heading(content, StudioText.Get("ability_advanced.settings.other"));
				foreach (KeyValuePair<string, OrderedJson> member in other)
				{
					JsonEditor(content, JsonPath.Root.Key(member.Key), member.Key, member.Value);
				}
			}
		}

		private static string SectionName(FieldSection section)
		{
			switch (section)
			{
				case FieldSection.Use:
					return StudioText.Get("ability_advanced.settings.use");
				case FieldSection.Reach:
					return StudioText.Get("ability_advanced.settings.reach");
				case FieldSection.Area:
					return StudioText.Get("ability_advanced.settings.area");
				case FieldSection.Timing:
					return StudioText.Get("ability_advanced.settings.timing");
				case FieldSection.Look:
					return StudioText.Get("ability_advanced.settings.look");
				default:
					return StudioText.Get("ability_advanced.settings.text");
			}
		}

		/// <summary>The description players read: its own text for an ability beyond the sentence (written when saved), the sentence's for one it can say.</summary>
		private void Description(Transform content)
		{
			AbilityEditor editor = session.Editor;
			AdvancedFields.Label(content, StudioText.Get("ability_advanced.settings.description"), editor.Draft.DescriptionKey);
			if (!editor.Advanced)
			{
				AdvancedFields.Note(content, StudioText.Get("ability_advanced.settings.description_made", ("text", editor.Description ?? "")));
				return;
			}
			TMP_InputField field = AdvancedFields.Area(content, editor.TextOf(editor.Draft.DescriptionKey) ?? "", 70f, text => editor.SetText(editor.Draft.DescriptionKey, text), AdvancedFields.TextSize);
			((TextMeshProUGUI)field.placeholder).text = StudioText.Get("ability_advanced.settings.description_hint");
		}

		private void Values(Transform content)
		{
			AdvancedFields.Heading(content, StudioText.Get("ability_advanced.values.title"), 21f);
			AdvancedFields.Note(content, StudioText.Get("ability_advanced.values.text", ("example", "{damage}")));
			List<(JsonPath path, string name, string type, OrderedJson value)> values = AdvancedValues.All(Json);
			if (values.Count == 0)
			{
				AdvancedFields.Note(content, StudioText.Get("ability_advanced.values.none"));
			}
			foreach ((JsonPath path, string name, string type, OrderedJson value) in values)
			{
				VerticalLayoutGroup box = Ui.Card(content, Ui.Pad(12, 12, 8, 10), 6f, "input");
				Caption(box.transform, StudioText.Get("ability_advanced.values.name"));
				HorizontalLayoutGroup row = Ui.Row(box.transform, 8f);
				string old = name;
				AdvancedFields.Field(row.transform, name, StudioText.Get("ability_advanced.values.name"), text =>
				{
					OrderedJson renamed = AdvancedValues.Rename(Json, old, text.Trim());
					if (renamed.SameAs(Json))
					{
						session.Refused = old;
						refresh();
						return;
					}
					session.Refused = null;
					session.Apply(renamed);
				});
				AdvancedFields.Small(row.transform, StudioText.Get("ability_advanced.detail.remove"), () => session.Apply(AdvancedValues.Remove(Json, old)), "error");
				string current = type;
				AdvancedFields.Chips(box.transform, AdvancedFormat.ValueTypes.Select(t => (AdvancedNames.ValueType(t) ?? t, t == current, (Action)(() => session.Apply(AdvancedValues.Retype(Json, old, t))))), 15f);
				ParamSpec spec = new ParamSpec { Name = name, Kind = type == "FIELD_EXPRESSION" ? ParamKind.Expression : type == "FIELD_STRING" ? ParamKind.Text : ParamKind.Number };
				Caption(box.transform, StudioText.Get("ability_advanced.values.value"));
				HorizontalLayoutGroup line = Ui.Row(box.transform, 8f);
				JsonPath at = path;
				TextMeshProUGUI live = null;
				line.childAlignment = TextAnchor.UpperLeft;
				Action<string> setValue = text => session.Set(at, AdvancedValues.Typed(current, text));
				TMP_InputField field = spec.Kind == ParamKind.Expression ? FormulaBox(line.transform, AdvancedFields.TextOf(value), spec, at, setValue, text => Live(live, spec, text)).Field : AdvancedFields.Field(line.transform, AdvancedFields.TextOf(value), StudioText.Get("ability_advanced.values.value"), setValue, text => Live(live, spec, text));
				if (spec.Kind == ParamKind.Expression)
				{
					FormulaButton(line.transform, field, at, null, null);
				}
				string meaning = value != null && !value.IsNumber ? FormulaWords.Of(AdvancedFields.TextOf(value), session.StatNames) : null;
				if (meaning != null)
				{
					AdvancedFields.Note(box.transform, StudioText.Get("ability_advanced.detail.value_words", ("words", meaning)), 15f, "muted");
				}
				live = LiveLine(box.transform);
				if (spec.Kind == ParamKind.Expression)
				{
					ResultLine(box.transform, AdvancedFields.TextOf(value));
				}
				if (session.Refused == old)
				{
					AdvancedFields.Note(box.transform, StudioText.Get("ability_advanced.values.taken"), 15f, "error");
				}
				AdvancedFields.Problems(box.transform, session.At(at, true), session.Fix);
			}
			string adding = ActionMaker.ValueName(Json);
			AdvancedFields.Small(content, StudioText.Get("ability_advanced.values.add"), () => session.Apply(AdvancedValues.Add(Json, adding, "FIELD_FLOAT", "1")), "slotNumber", 18f);
			AdvancedFields.Problems(content, session.At(JsonPath.Root.Key(AdvancedFormat.ValuesField), true).Where(p => p.Path.Depth <= 2), session.Fix);
			InheritedValues(content);
		}

		/// <summary>For an ability inheriting another (a variant): the values it takes from it (the ones it doesn't set itself), each with its value and Change it here, which gives the ability that value of its own to change (the rest still following the original).</summary>
		private void InheritedValues(Transform content)
		{
			OrderedJson ability = Json;
			string parent = ability[AdvancedFormat.ParentField]?.Text;
			if (string.IsNullOrEmpty(parent))
			{
				return;
			}
			OrderedJson resolved = GameAbilityUsage.Game.Resolved(ability, session.Others);
			HashSet<string> own = new HashSet<string>(AdvancedValues.All(ability).Select(v => v.name), StringComparer.Ordinal);
			List<(JsonPath path, string name, string type, OrderedJson value)> inherited = AdvancedValues.All(resolved).Where(v => !own.Contains(v.name)).ToList();
			AdvancedFields.Heading(content, StudioText.Get("ability_advanced.values.inherited_title", ("parent", parent)), 19f);
			AdvancedFields.Note(content, inherited.Count == 0 ? StudioText.Get("ability_advanced.values.inherited_none", ("parent", parent)) : StudioText.Get("ability_advanced.values.inherited_text", ("parent", parent)));
			foreach ((JsonPath _, string name, string type, OrderedJson value) in inherited)
			{
				HorizontalLayoutGroup row = Ui.Row(content, 8f, null, "Inherited " + name);
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI said = Ui.Text(row.transform, StudioText.Get("ability_advanced.values.inherited_value", ("name", name), ("value", AdvancedFields.TextOf(value))), 16f, false, "text", TextAlignmentOptions.MidlineLeft);
				said.richText = false;
				Ui.Size(said, flexibleWidth: 1f);
				string named = name;
				string typed = type;
				string text = AdvancedValues.Text(value);
				AdvancedFields.Small(row.transform, StudioText.Get("ability_advanced.values.make_own"), () => session.Apply(AdvancedValues.Add(Json, named, typed, text)), "slotNumber", 16f);
			}
		}

		/// <summary>A short caption above a field.</summary>
		private static void Caption(Transform box, string text)
		{
			Ui.Text(box, text, 15f, true, "muted");
		}

		private void Event(Transform content, OutlineNode node)
		{
			bool modifier = node.Modifier != null;
			Title(content, AdvancedWords.Event(node.Name, modifier), node.Name, AdvancedWords.EventText(node.Name, modifier));
			if (modifier)
			{
				AdvancedFields.Note(content, StudioText.Get("ability_advanced.event.modifier_hint"));
			}
			AdvancedFields.Problems(content, session.At(node.Path), session.Fix);
			OrderedJson list = node.Path.In(Json);
			if (list == null || !list.IsArray || list.Items.Count == 0)
			{
				AdvancedFields.Note(content, StudioText.Get("ability_advanced.event.none"));
			}
			AddAction(content, node.Path, int.MaxValue, true);
			HorizontalLayoutGroup buttons = Ui.Row(content, 8f);
			Ui.Space(buttons.transform);
			AdvancedFields.Small(buttons.transform, StudioText.Get("ability_advanced.event.remove"), () => session.RemoveEvent(node.Path), "error");
		}

		private void List(Transform content, OutlineNode node)
		{
			string action = AdvancedWords.ActionOf(node);
			if (node.Kind == OutlineKind.Handler)
			{
				action = node.Path.Parent.Parent.LastKey ?? "";
				Title(content, node.Name, null, null);
			}
			else
			{
				Title(content, StudioText.Get("ability_advanced.path", ("outer", AdvancedWords.Action(action)), ("inner", AdvancedWords.Param(action, node.Name))), node.Name, null);
			}
			AdvancedFields.Problems(content, session.At(node.Path), session.Fix);
			AddAction(content, node.Path, int.MaxValue, true);
			HorizontalLayoutGroup buttons = Ui.Row(content, 8f);
			Ui.Space(buttons.transform);
			AdvancedFields.Small(buttons.transform, StudioText.Get("ability_advanced.detail.remove"), () =>
			{
				JsonPath owner = node.Kind == OutlineKind.Handler ? node.Path.Parent.Parent : node.Path.Parent;
				session.Apply(AdvancedEdits.Remove(Json, node.Path), OutlineKind.Action, owner);
			}, "error");
		}

		/// <summary>The "+ Add an action" chip (the action list under it, the action put at a place of a list) and, with paste, Paste here (the clipboard's actions put there).</summary>
		private void AddAction(Transform content, JsonPath list, int index, bool paste = false)
		{
			Transform row = content;
			if (paste)
			{
				FlowLayout flow = SentenceView.Flow(content, "Add or paste");
				flow.wordGap = 8f;
				row = flow.transform;
			}
			ThemedButton add = AdvancedFields.Small(row, StudioText.Get("ability_advanced.detail.add_here"), null, "slotNumber", 18f);
			RectTransform anchor = (RectTransform)add.transform;
			add.onClick.AddListener(() => AdvancedPickers.Actions(layer, anchor, name => session.AddAction(list, index, name), session.Format, () => CSharpActionDialog.Ask(layer, session, list, index)));
			if (paste)
			{
				ThemedButton pasting = AdvancedFields.Small(row, StudioText.Get("ability_advanced.detail.paste_here"), () => session.Paste(list, index), "text", 18f);
				pasting.name = "Paste here";
				pasting.interactable = session.CanPaste;
				Ui.WhyDisabled(pasting, () => StudioText.Sentence(StudioText.Get("ability_advanced.why.nothing_copied")));
			}
		}

		private void Action(Transform content, OutlineNode node)
		{
			OrderedJson item = AdvancedEdits.ItemOf(node.Path).In(Json);
			if (string.IsNullOrEmpty(node.Name))
			{
				Title(content, StudioText.Get("ability_advanced.tree.unreadable"), null, StudioText.Get("ability_advanced.detail.unreadable"));
				JsonEditor(content, node.Path, null, item);
				Toolbar(content, node, false);
				return;
			}
			ActionSpec spec = node.Spec;
			string plainName = AdvancedWalk.Plain(node.Name);
			Ui.Text(content, AdvancedWords.Action(node.Name), 22f, true, "text");
			List<AdvancedProblem> own = session.At(node.Path, true).Where(p => p.Path.Equals(node.Path) || p.Path.Parent.Equals(node.Path) || p.Path.Depth > node.Path.Depth + 1 && OwnParameter(p.Path, node.Path)).ToList();
			if (own.Count > 0)
			{
				VerticalLayoutGroup summary = Ui.Card(content, Ui.Pad(12, 12, 8, 10), 6f, "input");
				AdvancedFields.Heading(summary.transform, StudioText.Get("ability_advanced.detail.its_problems"), 16f);
				foreach (AdvancedProblem problem in own)
				{
					string where = problem.Path.Equals(node.Path) ? null : AdvancedWords.Param(plainNameOf(node), (string)problem.Path.Steps[node.Path.Depth]);
					if (where != null)
					{
						AdvancedFields.Note(summary.transform, where, 15f, "text");
					}
					AdvancedFields.Problems(summary.transform, new[] { problem }, session.Fix);
				}
			}
			Lokr.Studio.Scripts.ScriptAction csharp = ScriptCard.Own(session.Editor.ModRoot, plainName);
			bool leftOut = csharp != null && (spec == null || spec.Declared) && Lokr.Studio.Scripts.ScriptCompile.Last(session.Editor.ModRoot)?.Ok == false;
			Title(content, null, plainName, leftOut ? StudioText.Get("csharp.card.left_out", ("name", plainName)) : spec != null ? AdvancedNames.ActionText(plainName) ?? csharp?.Summary : csharp != null ? csharp.Summary ?? StudioText.Get("csharp.card.left_out", ("name", plainName)) : StudioText.Get("ability_advanced.detail.unknown_action", ("name", plainName)));
			if (node.Off)
			{
				AdvancedFields.Note(content, StudioText.Get("ability_advanced.detail.off_note"), 16f, "slotStatus");
			}
			Toolbar(content, node, true);
			if (csharp != null)
			{
				ScriptCard.ForAction(content, session, csharp, refresh);
			}
			OrderedJson parameters = node.Path.In(Json);
			if (spec == null || parameters == null || !parameters.IsObject)
			{
				JsonEditor(content, AdvancedEdits.ItemOf(node.Path), null, item);
				return;
			}
			Parameters(content, spec.Params, node.Path, parameters, plainName);
			if (plainName == "CallFunction")
			{
				IReadOnlyList<ParamSpec> function = format.FunctionParams(parameters["Function"]?.Text);
				if (function != null && function.Count > 0)
				{
					AdvancedFields.Divider(content);
					AdvancedFields.Heading(content, StudioText.Get("ability_advanced.detail.function_params"));
					Parameters(content, function, node.Path, parameters, plainName);
				}
			}
			List<string> known = spec.Params.Select(p => p.Name).Concat(plainName == "CallFunction" ? (format.FunctionParams(parameters["Function"]?.Text) ?? Array.Empty<ParamSpec>()).Select(p => p.Name) : Enumerable.Empty<string>()).ToList();
			List<KeyValuePair<string, OrderedJson>> unknown = parameters.Members.Where(m => !known.Contains(m.Key)).ToList();
			if (unknown.Count > 0)
			{
				AdvancedFields.Divider(content);
				AdvancedFields.Heading(content, StudioText.Get("ability_advanced.detail.unknown_params"));
				foreach (KeyValuePair<string, OrderedJson> member in unknown)
				{
					JsonEditor(content, node.Path.Key(member.Key), member.Key, member.Value);
				}
			}
			AdvancedFields.Divider(content);
			JsonEditor(content, AdvancedEdits.ItemOf(node.Path), StudioText.Get("ability_advanced.detail.json"), item, StudioText.Get("ability_advanced.detail.json_title", ("name", AdvancedWords.Action(node.Name))));
		}

		/// <summary>The action's own name without a switched-off #.</summary>
		private static string plainNameOf(OutlineNode node)
		{
			return AdvancedWalk.Plain(node.Name);
		}

		/// <summary>Whether a problem's path is inside one of the action's own parameters (a target helper's, a value passed) and not inside a nested action.</summary>
		private bool OwnParameter(JsonPath problem, JsonPath action)
		{
			JsonPath at = problem;
			while (at.Depth > action.Depth + 1)
			{
				if (at.Last is int)
				{
					return false;
				}
				at = at.Parent;
			}
			return true;
		}

		/// <summary>An action's buttons: up, down (a drag in the tree moves it too), duplicate, copy (to the clipboard, AdvancedClipboard) and paste after it, switch off or on, delete, and add one after it.</summary>
		private void Toolbar(Transform content, OutlineNode node, bool action)
		{
			JsonPath item = AdvancedEdits.ItemOf(node.Path);
			OrderedJson list = item.Parent.In(Json);
			int count = list != null && list.IsArray ? list.Items.Count : 0;
			FlowLayout bar = SentenceView.Flow(content, "Toolbar");
			bar.wordGap = 6f;
			ThemedButton up = AdvancedFields.Small(bar.transform, StudioText.Get("ability_advanced.detail.move_up"), () => session.Move(node.Path, -1));
			up.interactable = item.LastIndex > 0;
			Ui.WhyDisabled(up, () => StudioText.Sentence(StudioText.Get("ability_advanced.why.first")));
			ThemedButton down = AdvancedFields.Small(bar.transform, StudioText.Get("ability_advanced.detail.move_down"), () => session.Move(node.Path, 1));
			down.interactable = item.LastIndex >= 0 && item.LastIndex < count - 1;
			Ui.WhyDisabled(down, () => StudioText.Sentence(StudioText.Get("ability_advanced.why.last")));
			AdvancedFields.Small(bar.transform, StudioText.Get("ability_advanced.detail.duplicate"), () => session.Duplicate(node.Path));
			ThemedButton copy = AdvancedFields.Small(bar.transform, StudioText.Get("ability_advanced.detail.copy"), null);
			copy.name = "Copy";
			ThemedButton paste = AdvancedFields.Small(bar.transform, StudioText.Get("ability_advanced.detail.paste_after"), () => session.Paste(item.Parent, item.LastIndex + 1));
			paste.name = "Paste after";
			paste.interactable = session.CanPaste;
			Ui.WhyDisabled(paste, () => StudioText.Sentence(StudioText.Get("ability_advanced.why.nothing_copied")));
			copy.onClick.AddListener(() =>
			{
				session.Copy(node.Path);
				copy.label.text = StudioText.Get("ability_advanced.detail.copied");
				paste.interactable = session.CanPaste;
			});
			if (action)
			{
				AdvancedFields.Small(bar.transform, node.Off ? StudioText.Get("ability_advanced.detail.switch_on") : StudioText.Get("ability_advanced.detail.switch_off"), () => session.Switch(node.Path, node.Off));
			}
			AdvancedFields.Small(bar.transform, StudioText.Get("ability_advanced.detail.delete"), () => session.Delete(node.Path), "error");
			ThemedButton after = AdvancedFields.Small(bar.transform, StudioText.Get("ability_advanced.tree.add_action"), null, "slotNumber");
			RectTransform anchor = (RectTransform)after.transform;
			after.onClick.AddListener(() => AdvancedPickers.Actions(layer, anchor, name => session.AddAction(item.Parent, item.LastIndex + 1, name), session.Format, () => CSharpActionDialog.Ask(layer, session, item.Parent, item.LastIndex + 1)));
		}

		/// <summary>Each parameter of a list of specs as a row (lists of actions as chips to add to them).</summary>
		private void Parameters(Transform content, IReadOnlyList<ParamSpec> specs, JsonPath at, OrderedJson parameters, string action)
		{
			foreach (ParamSpec spec in specs)
			{
				Row(content, spec, at.Key(spec.Name), action, false, null, null);
			}
		}

		/// <summary>A field's or parameter's row: its label (plain name, the game's name, needed or left out with its default, Set and Leave out), its value's editor, its picker when it names one of the game's things (AdvancedIdPickers: a unit, an ability, a modifier, a look, a sound, an icon, an animation, with what it names now in words), its problems; inherited is the parent's value shown greyed for a field the ability leaves to its parent.</summary>
		private void Row(Transform content, ParamSpec spec, JsonPath path, string action, bool modifier, OrderedJson inherited, string parent)
		{
			OrderedJson value = path.In(Json);
			string plain = action != null ? AdvancedWords.Param(action, spec.Name) : AdvancedWords.Field(spec.Name, modifier);
			VerticalLayoutGroup box = Ui.Column(content, 4f, null, "Field " + spec.Name);
			string note = null;
			string noteColor = "muted";
			if (value == null)
			{
				if (inherited != null)
				{
					note = StudioText.Get("ability_advanced.settings.inherited", ("parent", parent), ("value", AdvancedFields.TextOf(inherited)));
				}
				else if (spec.Required && action != null)
				{
					note = StudioText.Get("ability_advanced.detail.needed");
					noteColor = "error";
				}
				else
				{
					note = spec.Default != null ? StudioText.Get("ability_advanced.detail.default", ("value", spec.Default)) : StudioText.Get("ability_advanced.detail.default_none");
					noteColor = "muted";
				}
			}
			HorizontalLayoutGroup label = AdvancedFields.LabelWithNote(box.transform, NameLines.LastWords(plain), spec.Name, note, noteColor);
			if (spec.Description != null)
			{
				AdvancedFields.Note(box.transform, spec.Description, 15f).richText = false;
			}
			if (value == null)
			{
				string start = inherited != null ? AdvancedFields.TextOf(inherited) : spec.Default ?? AdvancedChecks.Usual(action, spec);
				OrderedJson made = inherited != null ? inherited.Detached() : spec.Kind == ParamKind.Flags || spec.Kind == ParamKind.Switch || spec.Kind == ParamKind.Number || spec.Kind == ParamKind.Expression || spec.Kind == ParamKind.Text ? AdvancedChecks.Written(spec.Kind == ParamKind.Text ? new ParamSpec { Kind = ParamKind.Text } : spec, start) : ActionMaker.Value(spec, start);
				if (spec.Kind == ParamKind.Actions)
				{
					AddAction(box.transform, path, 0);
					AdvancedFields.Problems(box.transform, session.At(path), session.Fix);
					return;
				}
				string label2 = inherited != null ? StudioText.Get("ability_advanced.settings.make_own") : StudioText.Get("ability_advanced.detail.set");
				AdvancedFields.Small(label.transform, label2, () => session.Set(path, made), "slotNumber", 15f);
				if (AdvancedIdPickers.Has(spec.Names))
				{
					AdvancedIdPickers.Row(box.transform, session, layer, spec, path, NameLines.LastWords(plain), false);
				}
				AdvancedFields.Problems(box.transform, session.At(path), session.Fix);
				return;
			}
			if (!spec.Required || action == null && spec.Optional || action == null && !modifier && inherited == null && !neededSettings.Contains(spec.Name))
			{
				AdvancedFields.Small(label.transform, spec.Default != null ? StudioText.Get("ability_advanced.detail.use_default") : StudioText.Get("ability_advanced.detail.leave_out"), () => session.Remove(path), "muted", 15f);
			}
			Editor(box.transform, spec, path, value, action);
			if (AdvancedIdPickers.Has(spec.Names) && (spec.Kind == ParamKind.Expression || spec.Kind == ParamKind.Text || spec.Kind == ParamKind.CommaList || spec.Kind == ParamKind.Hook || spec.Kind == ParamKind.CSharpType))
			{
				AdvancedIdPickers.Row(box.transform, session, layer, spec, path, NameLines.LastWords(plain), true);
			}
			AdvancedFields.Problems(box.transform, session.At(path, spec.Kind != ParamKind.Actions && spec.Kind != ParamKind.Events), session.Fix);
		}

		/// <summary>A value's editor for its kind.</summary>
		private void Editor(Transform box, ParamSpec spec, JsonPath path, OrderedJson value, string action)
		{
			switch (spec.Kind)
			{
				case ParamKind.Switch:
					bool on = value.IsNumber ? value.Number != 0 : value.Kind == OrderedJson.Kinds.Bool ? value.Text == "true" : AdvancedFields.TextOf(value) != "0";
					AdvancedFields.Check(box, on ? StudioText.Get("ability_advanced.detail.yes") : StudioText.Get("ability_advanced.detail.no"), on, state => session.Set(path, OrderedJson.NumberText(state ? "1" : "0")));
					break;
				case ParamKind.Flags:
					Flags(box, spec, path, value);
					break;
				case ParamKind.Object:
					VerticalLayoutGroup helper = Ui.Card(box, Ui.Pad(12, 12, 8, 10), 6f, "input");
					if (value.IsObject && spec.ObjectName != null && format.Objects.TryGetValue(spec.ObjectName, out ActionSpec objectSpec))
					{
						Parameters(helper.transform, objectSpec.Params, path, value, spec.ObjectName);
					}
					else
					{
						JsonEditor(helper.transform, path, null, value);
					}
					break;
				case ParamKind.Actions:
					int count = value.IsArray ? value.Items.Count : 0;
					AdvancedFields.Note(box, StudioText.Plural("ability_advanced.detail.lists", count));
					AddAction(box, path, int.MaxValue);
					break;
				case ParamKind.Events:
					Handlers(box, path, value);
					break;
				case ParamKind.Params:
					Passed(box, path, value);
					break;
				case ParamKind.StatTable:
				case ParamKind.StateTable:
					Table(box, spec, path, value);
					break;
				case ParamKind.Json:
					JsonEditor(box, path, null, value);
					break;
				default:
					Text(box, spec, path, value, action);
					break;
			}
		}

		/// <summary>A text field for an expression, a text, a number, a hook or a C# type: checked as it is typed, set when typing ends; the names it can read (Names; a text naming one of the game's things has its picker instead) and, for a formula, help writing one (f(x)) and what it comes to (none for a plain #name its picker names).</summary>
		private void Text(Transform box, ParamSpec spec, JsonPath path, OrderedJson value, string action)
		{
			HorizontalLayoutGroup line = Ui.Row(box, 6f);
			line.childAlignment = TextAnchor.UpperLeft;
			TextMeshProUGUI live = null;
			bool expression = spec.Kind == ParamKind.Expression;
			Action<string> ended = text =>
			{
				OrderedJson written = spec.Kind == ParamKind.Text || spec.Kind == ParamKind.Hook || spec.Kind == ParamKind.CSharpType || spec.Kind == ParamKind.CommaList ? OrderedJson.String(text) : AdvancedChecks.Written(spec, text);
				session.Set(path, written);
			};
			TMP_InputField field = expression || spec.Names == NameKind.Target ? FormulaBox(line.transform, AdvancedFields.TextOf(value), spec, path, ended, text => Live(live, spec, text)).Field : AdvancedFields.Field(line.transform, AdvancedFields.TextOf(value), "", ended, text => Live(live, spec, text));
			if (expression || spec.Kind == ParamKind.Text && spec.Names != NameKind.None && !AdvancedIdPickers.Has(spec.Names) || spec.Names == NameKind.Target)
			{
				ThemedButton names = AdvancedFields.Small(line.transform, StudioText.Get("ability_advanced.names.button"), null, "slotNumber", 16f);
				RectTransform anchor = (RectTransform)names.transform;
				names.onClick.AddListener(() => AdvancedPickers.Names(layer, anchor, session, path, action ?? AdvancedFormat.ValuesField, spec.Name, text => Put(field, path, spec, text, spec.Names == NameKind.Target || spec.Kind == ParamKind.Text)));
			}
			if (expression)
			{
				FormulaButton(line.transform, field, path, action, spec.Name);
			}
			live = LiveLine(box);
			if (expression && spec.Names != NameKind.Target && !(AdvancedIdPickers.Has(spec.Names) && AdvancedIdPickers.IdOf(spec, value) != null))
			{
				ResultLine(box, AdvancedFields.TextOf(value));
			}
		}

		/// <summary>The line under a formula saying what it comes to for the caster on the stage ("= 12 for Gerald", "depends on the target"; AdvancedResults), when there is something to say.</summary>
		private void ResultLine(Transform box, string formula)
		{
			if (string.IsNullOrWhiteSpace(formula) || TypedNumber.Parse(formula, out _))
			{
				return;
			}
			string words = AdvancedResults.Words(session, formula);
			if (string.IsNullOrEmpty(words))
			{
				return;
			}
			TextMeshProUGUI said = Ui.Text(box, words, 15f, false, "slotNumber");
			said.richText = false;
			said.name = "Formula result";
		}

		/// <summary>The f(x) chip opening help writing a formula against the field's whole line (under it, or beside the panel it is in when it is too tall for that, never over the formula being written nor the panel's edge), what is clicked put in at the field's caret.</summary>
		private void FormulaButton(Transform line, TMP_InputField field, JsonPath path, string action, string param)
		{
			ThemedButton help = AdvancedFields.Small(line, StudioText.Get("ability_advanced.help.button"), null, "slotNumber", 16f);
			RectTransform anchor = (RectTransform)line;
			help.onClick.AddListener(() =>
			{
				ScrollRect panel = anchor != null ? anchor.GetComponentInParent<ScrollRect>() : null;
				Popover opened = AdvancedPickers.Formula(layer, anchor, session, path, action, param, text => Put(field, path, new ParamSpec { Kind = ParamKind.Expression }, text, false), FormulaWidth(panel));
				if (opened != null && panel != null)
				{
					opened.Side = (RectTransform)panel.transform;
					opened.Follow();
				}
			});
		}

		/// <summary>The formula help's width beside the part's panel: from the advanced view's left edge (its tree) to the panel's, so it covers the tree only (at least FormulaLeast, at most FormulaWidth).</summary>
		private float FormulaWidth(ScrollRect panel)
		{
			Transform body = panel != null ? panel.transform.parent : null;
			while (body != null && body.name != "Body")
			{
				body = body.parent;
			}
			if (body == null || layer == null)
			{
				return AdvancedPickers.FormulaWidth;
			}
			Vector3[] corners = new Vector3[4];
			((RectTransform)body).GetWorldCorners(corners);
			float left = layer.InverseTransformPoint(corners[0]).x;
			((RectTransform)panel.transform).GetWorldCorners(corners);
			float side = layer.InverseTransformPoint(corners[0]).x;
			return Mathf.Clamp(side - 6f - left, AdvancedPickers.FormulaLeast, AdvancedPickers.FormulaWidth);
		}

		/// <summary>Puts a text into a field (in place of all of it, or at its caret) and sets the value.</summary>
		private void Put(TMP_InputField field, JsonPath path, ParamSpec spec, string text, bool replace)
		{
			string now = field != null ? field.text : "";
			string made;
			if (replace || string.IsNullOrWhiteSpace(now))
			{
				made = text;
			}
			else
			{
				int at = Mathf.Clamp(field.stringPosition, 0, now.Length);
				made = now.Substring(0, at) + text + now.Substring(at);
			}
			session.Set(path, spec.Kind == ParamKind.Text ? OrderedJson.String(made) : AdvancedChecks.Written(spec, made));
		}

		/// <summary>The line under a field that says, as letters are typed, why the game couldn't read it.</summary>
		private static TextMeshProUGUI LiveLine(Transform box)
		{
			TextMeshProUGUI live = Ui.Text(box, "", 15f, false, "error");
			live.richText = false;
			live.gameObject.SetActive(false);
			return live;
		}

		/// <summary>Says under a field why the game couldn't read what is typed (nothing when it can).</summary>
		private void Live(TextMeshProUGUI live, ParamSpec spec, string text)
		{
			if (live == null)
			{
				return;
			}
			ExpressionFault? fault = FaultOf(spec, text);
			live.gameObject.SetActive(fault.HasValue);
			live.text = !fault.HasValue ? "" : FaultWords(fault.Value);
		}

		/// <summary>Why the game can't read a field's text as it is (a formula, or a text read as one), or null.</summary>
		private ExpressionFault? FaultOf(ParamSpec spec, string text)
		{
			bool read = spec.Kind == ParamKind.Expression || (spec.Kind == ParamKind.Text || spec.Names == NameKind.Target) && ExpressionCheck.ReadAsExpression(text);
			return read ? ExpressionCheck.Check(text, format) : null;
		}

		/// <summary>A formula's fault as the line under its field says it.</summary>
		private string FaultWords(ExpressionFault fault)
		{
			string why = AdvancedWords.Fault(fault, fault.Code == ExpressionCheck.Function ? ExpressionCheck.Closest(fault.Value, format.Functions, 1).FirstOrDefault() : null);
			return fault.Code == ExpressionCheck.MathsWord ? StudioText.Sentence(why) : fault.Fatal ? StudioText.Sentence(StudioText.Get("ability_advanced.fault.prefix", ("why", why))) : StudioText.Sentence(StudioText.Get("ability_advanced.fault.partly", ("why", why)));
		}

		/// <summary>A formula or condition in a code box (CodeBox, one line that wraps): coloured as it is typed, the grammar's fault marked at its place (said in the line under it), completing names, stats and functions; ended called when typing ends with a change, typing as each letter is typed.</summary>
		private CodeBox FormulaBox(Transform line, string value, ParamSpec spec, JsonPath path, Action<string> ended, Action<string> typing)
		{
			List<CodeChoice> names = null;
			CodeBox box = CodeBox.Make(line, new CodeBoxOptions
			{
				Language = CodeLanguage.Formula,
				Text = value,
				TextSize = AdvancedFields.TextSize,
				LeastLines = 1,
				MostHeight = 150f,
				LineNumbers = false,
				Tools = false,
				Apply = text =>
				{
					ended(text);
					return null;
				},
				Typing = typing,
				Check = text => FormulaMarks(spec, text),
				Complete = (kind, typed) => (names ?? (names = Completions(path))).Where(c => c.Kind == kind)
			});
			LayoutElement room = Ui.Size(box, flexibleWidth: 1f);
			room.minWidth = 0f;
			return box;
		}

		/// <summary>A formula's fault marked at its place (the grammar says where), its words left to the line under the field.</summary>
		private IEnumerable<CodeMark> FormulaMarks(ParamSpec spec, string text)
		{
			ExpressionFault? fault = FaultOf(spec, text);
			if (!fault.HasValue || fault.Value.At <= 0)
			{
				yield break;
			}
			int lead = (text ?? "").Length - (text ?? "").TrimStart().Length;
			yield return CodeMark.At(1, fault.Value.At + lead, 1, null, fault.Value.Fatal ? CodeMarkLevel.Error : CodeMarkLevel.Warning);
		}

		/// <summary>What a formula at a path can complete: its names there (values, expr(%name) for a formula value, those the actions around it make, the game's), the stats and the game's functions, each with what it stands for.</summary>
		private List<CodeChoice> Completions(JsonPath path)
		{
			List<CodeChoice> all = new List<CodeChoice>();
			(List<string> values, List<string> around, List<string> game) = session.NamesAt(path);
			Dictionary<string, string> types = AdvancedValues.All(Json).GroupBy(v => v.name).ToDictionary(g => g.Key, g => g.First().type);
			foreach (string value in values)
			{
				string type = types.TryGetValue(value, out string known) ? known : "";
				all.Add(new CodeChoice { Text = type == "FIELD_EXPRESSION" ? "expr(%" + value + ")" : "%" + value, Note = AdvancedNames.ValueType(type), Kind = CodeWordKind.Name });
			}
			foreach (string name in around.Concat(game))
			{
				all.Add(new CodeChoice { Text = "%" + name, Note = AdvancedNames.Variable(name), Kind = CodeWordKind.Name });
			}
			foreach (string stat in session.StatNames.OrderBy(n => n, StringComparer.Ordinal))
			{
				all.Add(new CodeChoice { Text = "#" + stat, Kind = CodeWordKind.Stat });
			}
			foreach (string function in format.Functions)
			{
				all.Add(new CodeChoice { Text = function + "(", Note = AdvancedNames.Function(function), Kind = CodeWordKind.Function });
			}
			return all;
		}


		/// <summary>A flag's chips: any of them for flags that combine, one for those that don't; the value as the file writes it under them.</summary>
		private void Flags(Transform box, ParamSpec spec, JsonPath path, OrderedJson value)
		{
			List<string> on = AdvancedFields.FlagsOf(value);
			AdvancedFields.Note(box, spec.Combines ? StudioText.Get("ability_advanced.detail.combine") : StudioText.Get("ability_advanced.detail.pick_one"), AdvancedFields.GameSize + 1f);
			AdvancedFields.Chips(box, spec.Values.Where(v => v != "NONE" || !spec.Combines).Select(v => (AdvancedWords.Flag(spec.EnumName, v), on.Contains(v), (Action)(() =>
			{
				List<string> next;
				if (spec.Combines)
				{
					next = on.Contains(v) ? on.Where(f => f != v).ToList() : on.Concat(new[] { v }).ToList();
					if (next.Count == 0)
					{
						next.Add("NONE");
					}
					else
					{
						next.Remove("NONE");
					}
				}
				else
				{
					next = new List<string> { v };
				}
				session.Set(path, OrderedJson.String(string.Join(" | ", next)));
			}))));
			string unknown = string.Join(" | ", on.Where(f => !spec.Values.Contains(f)));
			AdvancedFields.Note(box, StudioText.Get("ability_advanced.game_name", ("name", AdvancedFields.TextOf(value))), AdvancedFields.GameSize + 1f);
			if (unknown.Length > 0)
			{
				AdvancedFields.Note(box, StudioText.Get("ability_advanced.detail.flags_other", ("value", unknown)), AdvancedFields.GameSize + 1f, "error");
			}
		}

		/// <summary>An action's events by name (PlayActivityAnimation's), each a list in the tree, with a field to add one and Pick a moment… (the caster's body's moments on its animation).</summary>
		private void Handlers(Transform box, JsonPath path, OrderedJson value)
		{
			foreach (KeyValuePair<string, OrderedJson> handler in value.IsObject ? value.Members : Array.Empty<KeyValuePair<string, OrderedJson>>())
			{
				HorizontalLayoutGroup row = Ui.Row(box, 8f);
				TextMeshProUGUI name = Ui.Text(row.transform, handler.Key, AdvancedFields.TextSize, true, "slotNumber");
				Ui.Size(name, flexibleWidth: 1f);
				JsonPath at = path.Key(handler.Key);
				AdvancedFields.Small(row.transform, StudioText.Get("ability_advanced.detail.remove"), () => session.Remove(at), "error", 15f);
			}
			HorizontalLayoutGroup add = Ui.Row(box, 8f);
			TMP_InputField typed = AdvancedFields.Field(add.transform, "", StudioText.Get("ability_advanced.detail.passed.name"), text => AdvancedNamePickers.AddMoment(session, path, text));
			Ui.Size(typed, flexibleWidth: 1f);
			AdvancedNamePickers.MomentChip(add.transform, session, layer, path);
		}

		/// <summary>Values passed by name (Params): each its name, its kind and its value, taken out with Remove; a row to pass another.</summary>
		private void Passed(Transform box, JsonPath path, OrderedJson value)
		{
			IReadOnlyList<string> kinds = format.Enums.TryGetValue("ParamTypeEnum", out IReadOnlyList<string> types) ? types : new[] { "FIELD_FLOAT", "FIELD_EXPRESSION" };
			foreach (KeyValuePair<string, OrderedJson> passed in value.IsObject ? value.Members : Array.Empty<KeyValuePair<string, OrderedJson>>())
			{
				JsonPath at = path.Key(passed.Key);
				VerticalLayoutGroup entry = Ui.Card(box, Ui.Pad(10, 10, 6, 8), 4f, "input");
				HorizontalLayoutGroup row = Ui.Row(entry.transform, 8f);
				TextMeshProUGUI name = Ui.Text(row.transform, passed.Key, AdvancedFields.TextSize, true, "slotNumber");
				name.enableWordWrapping = false;
				string type = passed.Value["type"]?.Text?.Trim();
				Ui.Size(name, flexibleWidth: 1f);
				AdvancedFields.Small(row.transform, StudioText.Get("ability_advanced.detail.remove"), () => session.Remove(at), "error", 15f);
				AdvancedFields.Chips(entry.transform, kinds.Select(k => (AdvancedWords.Flag("ParamTypeEnum", k), k == type, (Action)(() => session.Set(at.Key("type"), OrderedJson.String(k))))), 14f);
				Text(entry.transform, new ParamSpec { Name = "value", Kind = ParamKind.Expression }, at.Key("value"), passed.Value["value"] ?? OrderedJson.String(""), null);
				AdvancedFields.Problems(entry.transform, session.At(at, true), session.Fix);
			}
			HorizontalLayoutGroup add = Ui.Row(box, 8f);
			AdvancedFields.Field(add.transform, "", StudioText.Get("ability_advanced.detail.passed.add"), text =>
			{
				if (AdvancedValues.IsName(text.Trim()))
				{
					session.Set(path.Key(text.Trim()), OrderedJson.Object().Set("type", "FIELD_FLOAT").Set("value", OrderedJson.NumberText("1")));
				}
			});
		}

		/// <summary>A modifier's stats (a stat to a formula) or states (a state, on or off) as rows, with a field to add one.</summary>
		private void Table(Transform box, ParamSpec spec, JsonPath path, OrderedJson value)
		{
			bool states = spec.Kind == ParamKind.StateTable;
			foreach (KeyValuePair<string, OrderedJson> entry in value.IsObject ? value.Members : Array.Empty<KeyValuePair<string, OrderedJson>>())
			{
				JsonPath at = path.Key(entry.Key);
				HorizontalLayoutGroup row = Ui.Row(box, 8f);
				TextMeshProUGUI name = Ui.Text(row.transform, entry.Key, AdvancedFields.TextSize, true, "slotNumber");
				name.enableWordWrapping = false;
				Ui.Size(name, 190f, -1f, 0f);
				if (states)
				{
					bool on = AdvancedFields.TextOf(entry.Value) != "0";
					AdvancedFields.Check(row.transform, StudioText.Get("ability_advanced.detail.table.on"), on, state => session.Set(at, OrderedJson.NumberText(state ? "1" : "0")));
					Ui.Space(row.transform);
				}
				else
				{
					row.childAlignment = TextAnchor.UpperLeft;
					TMP_InputField field = FormulaBox(row.transform, AdvancedFields.TextOf(entry.Value), new ParamSpec { Name = entry.Key, Kind = ParamKind.Expression }, at, text => session.Set(at, AdvancedChecks.Written(null, text)), null).Field;
					FormulaButton(row.transform, field, at, null, null);
				}
				AdvancedFields.Small(row.transform, StudioText.Get("ability_advanced.detail.remove"), () => session.Remove(at), "error", 15f);
				if (!states && entry.Value != null && entry.Value.IsString)
				{
					ResultLine(box, AdvancedFields.TextOf(entry.Value));
				}
			}
			HorizontalLayoutGroup add = Ui.Row(box, 8f);
			TMP_InputField adding = AdvancedFields.Field(add.transform, "", states ? StudioText.Get("ability_advanced.detail.table.state") : StudioText.Get("ability_advanced.detail.table.stat"), text =>
			{
				if (!string.IsNullOrWhiteSpace(text))
				{
					session.Set(path.Key(text.Trim()), OrderedJson.NumberText("1"));
				}
			});
			IReadOnlyList<string> used = GameAbilityUsage.Game.ValuesOf(GameAbilityUsage.ModifierKey, spec.Name + "#key", 12);
			if (used.Count > 0)
			{
				ThemedButton names = AdvancedFields.Small(add.transform, StudioText.Get("ability_advanced.names.button"), null, "slotNumber", 16f);
				RectTransform anchor = (RectTransform)names.transform;
				names.onClick.AddListener(() => AdvancedPickers.Placed(Popover.Show(layer, anchor, states ? StudioText.Get("ability_advanced.detail.table.state") : StudioText.Get("ability_advanced.detail.table.stat"), (pop, panel) => Popover.Choices(pop, panel, used.Select(u => (u, (string)null, false, (Action)(() => session.Set(path.Key(u), OrderedJson.NumberText("1"))))).ToList(), 400f), 360f)));
			}
		}

		/// <summary>A value as JSON in a code box (CodeBox): taken when typing ends and it reads (its mistake marked at its line and column otherwise), the problems under it shown on the lines of the parts they are about, Undo my changes going back to what it held when the part was picked, Bigger opening it full size (title: the dialog's).</summary>
		private CodeBox JsonEditor(Transform content, JsonPath path, string name, OrderedJson value, string title = null)
		{
			if (!string.IsNullOrEmpty(name))
			{
				HorizontalLayoutGroup label = AdvancedFields.Label(content, name, null);
				if (path.Depth > 0 && path.Last is string)
				{
					AdvancedFields.Small(label.transform, StudioText.Get("ability_advanced.detail.remove"), () => session.Remove(path), "error", 15f);
				}
			}
			string text = value != null ? CodeEdit.Spaced(value.ToString()) : "";
			CodeBox box = CodeBox.Make(content, new CodeBoxOptions
			{
				Language = CodeLanguage.Json,
				Text = text,
				Original = session.OpenedText(path, text),
				Title = title ?? name,
				LeastLines = 2,
				MostHeight = 380f,
				Apply = typed =>
				{
					session.Set(path, OrderedJson.Parse(typed));
					return null;
				}
			});
			box.SetMarks(ProblemMarks(path));
			AdvancedFields.Problems(content, session.At(path), session.Fix);
			return box;
		}

		/// <summary>The problems under a path as marks on the lines of the parts they are about (their paths from it).</summary>
		private IEnumerable<CodeMark> ProblemMarks(JsonPath path)
		{
			return session.At(path, true).Select(p => CodeMark.OnPart(p.Path.Steps.Skip(path.Depth).ToList(), AdvancedWords.Problem(p), p.Level == ProblemLevel.Error ? CodeMarkLevel.Error : CodeMarkLevel.Warning)).ToList();
		}

		/// <summary>The whole ability as JSON, opened full size (CodeBoxDialog) from a chip at the top of its settings: every part as the game reads it, its problems on their lines; Apply takes it as one change (the screen's Undo takes it back).</summary>
		private void WholeJson(Transform content)
		{
			HorizontalLayoutGroup row = Ui.Row(content, 8f, null, "Whole ability");
			ThemedButton open = AdvancedFields.Small(row.transform, StudioText.Get("ability_advanced.settings.whole_json"), null, "slotNumber", 16f);
			AdvancedChipWidth.Wrap(open);
			Ui.Space(row.transform);
			open.onClick.AddListener(() =>
			{
				StudioApp app = open.GetComponentInParent<StudioApp>();
				if (app == null)
				{
					return;
				}
				string text = CodeEdit.Spaced(Json.ToString());
				CodeBoxOptions options = new CodeBoxOptions
				{
					Language = CodeLanguage.Json,
					Title = StudioText.Get("ability_advanced.settings.whole_json_title", ("name", session.Editor.Draft.Id)),
					Apply = typed =>
					{
						OrderedJson read = OrderedJson.Parse(typed);
						if (!read.IsObject)
						{
							return StudioText.Get("ability_advanced.settings.whole_json_object");
						}
						session.Apply(read);
						return null;
					}
				};
				app.ShowDialog(new CodeBoxDialog(options, text, session.OpenedText(JsonPath.Root, text), text, ProblemMarks(JsonPath.Root).ToList()));
			});
		}


		/// <summary>A part's title: its plain name, the game's name small under it, and what it is.</summary>
		private static void Title(Transform content, string plain, string game, string text)
		{
			if (plain != null)
			{
				Ui.Text(content, plain, 22f, true, "text");
			}
			if (!string.IsNullOrEmpty(game) && game != plain)
			{
				AdvancedFields.Note(content, StudioText.Get("ability_advanced.game_name", ("name", game)), AdvancedFields.GameSize + 1f);
			}
			if (!string.IsNullOrEmpty(text))
			{
				AdvancedFields.Note(content, text, 16f, "text");
			}
		}

		private void Modifiers(Transform content)
		{
			Title(content, StudioText.Get("ability_advanced.modifiers.title"), AdvancedFormat.ModifiersField, StudioText.Get("ability_advanced.modifiers.text"));
			OrderedJson table = Json[AdvancedFormat.ModifiersField];
			if (table == null || !table.IsObject || table.Members.Count == 0)
			{
				AdvancedFields.Note(content, StudioText.Get("ability_advanced.modifiers.none"));
			}
			foreach (KeyValuePair<string, OrderedJson> modifier in table?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>())
			{
				JsonPath path = JsonPath.Root.Key(AdvancedFormat.ModifiersField).Key(modifier.Key);
				SentenceView.WrapChip(content, modifier.Key, "slotStatus", () =>
				{
					session.Pick(OutlineKind.Modifier, path);
					refresh();
				}, 17f, true);
			}
			AdvancedFields.Small(content, StudioText.Get("ability_advanced.tree.add_modifier"), session.AddModifier, "slotNumber", 18f);
		}

		private void Modifier(Transform content, OutlineNode node)
		{
			string id = node.Name;
			Ui.Text(content, StudioText.Get("ability_advanced.modifier.title", ("id", id)), 22f, true, "text");
			AdvancedFields.Field(content, id, StudioText.Get("ability_advanced.modifier.rename"), text =>
			{
				if (!session.RenameModifier(id, text))
				{
					refresh();
				}
			});
			HorizontalLayoutGroup delete = Ui.Row(content, 8f);
			AdvancedFields.Small(delete.transform, StudioText.Get("ability_advanced.modifier.delete"), () => session.DeleteModifier(id), "error", 16f);
			List<(JsonPath path, string duration)> givers = session.GivingActions(id);
			if (givers.Count == 0)
			{
				AdvancedFields.Note(content, StudioText.Get("ability_advanced.modifier.given_none"), 16f);
			}
			foreach ((JsonPath path, string duration) in givers)
			{
				HorizontalLayoutGroup row = Ui.Row(content, 8f);
				string where = StudioText.Get("ability_advanced.path", ("outer", AdvancedWords.Event(AdvancedSession.EventOf(path), AdvancedSession.ModifierOf(path) != null)), ("inner", AdvancedWords.Action("ApplyModifier")));
				string turns = duration == null || duration.Trim() == "-1" ? StudioText.Get("ability_advanced.modifier.turns_forever") : duration;
				TextMeshProUGUI said = AdvancedFields.Note(row.transform, StudioText.Get("ability_advanced.modifier.given_by", ("where", where), ("turns", turns)), 16f, "text");
				Ui.Size(said, flexibleWidth: 1f);
				JsonPath at = path;
				AdvancedFields.Small(row.transform, StudioText.Get("common.open"), () =>
				{
					session.Pick(OutlineKind.Action, at);
					refresh();
				}, "slotNumber", 15f);
			}
			AdvancedFields.Problems(content, session.At(node.Path), session.Fix);
			AdvancedFields.Divider(content);
			OrderedJson modifier = node.Path.In(Json);
			string textId = modifier?["LocalizationId"]?.Text ?? id;
			TextField(content, StudioText.Get("ability_advanced.modifier.text_name"), "COMBAT_MODIFIER_" + textId + "_TITLE");
			TextField(content, StudioText.Get("ability_advanced.modifier.text_description"), "COMBAT_MODIFIER_" + textId + "_DESCRIPTION");
			AdvancedFields.Divider(content);
			foreach (ParamSpec field in format.ModifierFields)
			{
				Row(content, field, node.Path.Key(field.Name), null, true, null, null);
			}
			List<KeyValuePair<string, OrderedJson>> other = modifier == null ? new List<KeyValuePair<string, OrderedJson>>() : modifier.Members.Where(m => !AdvancedFormat.IsEventName(m.Key) && format.ModifierField(m.Key) == null).ToList();
			foreach (KeyValuePair<string, OrderedJson> member in other)
			{
				JsonEditor(content, node.Path.Key(member.Key), member.Key, member.Value);
			}
			AdvancedFields.Divider(content);
			List<string> missing = format.ModifierEvents.Where(e => modifier?[e] == null && !AdvancedFormat.ModifierNeverSent.ContainsKey(e)).ToList();
			ThemedButton add = AdvancedFields.Small(content, StudioText.Get("ability_advanced.modifier.add_event"), null, "slotNumber", 18f);
			RectTransform anchor = (RectTransform)add.transform;
			add.onClick.AddListener(() => AdvancedPickers.Events(layer, anchor, missing, true, name => session.AddEvent(node.Path, name)));
			AdvancedFields.Divider(content);
			JsonEditor(content, node.Path, StudioText.Get("ability_advanced.detail.json"), modifier, StudioText.Get("ability_advanced.modifier.title", ("id", id)));
		}

		/// <summary>One of its texts players read, by key, set as typing ends.</summary>
		private void TextField(Transform content, string plain, string key)
		{
			AdvancedFields.Label(content, plain, key);
			AbilityEditor editor = session.Editor;
			AdvancedFields.Field(content, editor.TextOf(key) ?? "", "", text => editor.SetText(key, text));
		}

		/// <summary>The AI (AIConfigB) or a named brain (AIBrain&lt;name&gt;): what it goes for and its weight, Change in the AI editor (AbilityAiDialog on this field); a named brain also renamed (every BrainId naming it following), deleted, and the actions naming it each with Open; its problems, its JSON.</summary>
		private void Ai(Transform content, OutlineNode node)
		{
			string name = Lokr.Studio.Ai.AiAbility.NameOfField(node.Name);
			Title(content, AdvancedWords.Title(node), node.Name, name == null ? StudioText.Get("ability_advanced.ai.text") : StudioText.Get("ability_advanced.brain.text", ("name", name)));
			Lokr.Studio.Ai.AiBrain brain = Lokr.Studio.Ai.AiBrain.Read(node.Path.In(Json));
			if (brain != null)
			{
				Lokr.Studio.Ai.AiGist gist = Lokr.Studio.Ai.AiSummary.Of(brain, Lokr.Studio.Ai.AiLookup.Helps(session.Editor.Draft));
				AdvancedFields.Note(content, StudioText.Get("ability_advanced.brain.goes", ("goes", AiWords.Gist(gist, string.IsNullOrWhiteSpace(session.Editor.Name) ? session.Editor.Draft.Id : session.Editor.Name)), ("weight", AiWords.Number(brain.Weight ?? 0))), 16f, "text");
			}
			HorizontalLayoutGroup buttons = Ui.Row(content, 8f);
			ThemedButton change = AdvancedFields.Small(buttons.transform, StudioText.Get("ability_advanced.brain.change"), () => AbilityAiDialog.ForField(layer != null ? layer.GetComponentInParent<StudioApp>() : null, session.Editor, AdvancedIdPickers.ContentOf(session), node.Name), "slotNumber", 16f);
			change.name = "Change in the AI editor";
			if (name != null)
			{
				AdvancedFields.Small(buttons.transform, StudioText.Get("ability_advanced.brain.delete"), () => session.DeleteBrain(name), "error", 16f);
				AdvancedFields.Label(content, StudioText.Get("ability_advanced.brain.rename"), node.Name);
				AdvancedFields.Field(content, name, StudioText.Get("ability_advanced.brain.rename_hint"), text =>
				{
					if (!session.RenameBrain(name, text))
					{
						refresh();
					}
				});
				List<(JsonPath path, string action, string named)> users = Lokr.Studio.Ai.AiNamed.Users(Json, name);
				AdvancedFields.Note(content, users.Count == 0 ? StudioText.Get("ability_advanced.brain.named_none", ("name", name)) : StudioText.Get("ability_advanced.brain.named_by", ("name", name)), 16f);
				foreach ((JsonPath path, string action, string named) in users)
				{
					HorizontalLayoutGroup row = Ui.Row(content, 8f);
					JsonPath at = path.Parent;
					string where = StudioText.Get("ability_advanced.path", ("outer", AdvancedWords.Event(AdvancedSession.EventOf(at), AdvancedSession.ModifierOf(at) != null)), ("inner", AdvancedWords.Action(action)));
					TextMeshProUGUI said = AdvancedFields.Note(row.transform, where, 16f, "text");
					Ui.Size(said, flexibleWidth: 1f);
					AdvancedFields.Small(row.transform, StudioText.Get("common.open"), () =>
					{
						session.Pick(OutlineKind.Action, at);
						refresh();
					}, "slotNumber", 15f);
				}
			}
			AdvancedFields.Problems(content, session.At(node.Path, true), session.Fix);
			AdvancedFields.Divider(content);
			JsonEditor(content, node.Path, StudioText.Get("ability_advanced.detail.json"), node.Path.In(Json), AdvancedWords.Title(node));
		}
	}
}
