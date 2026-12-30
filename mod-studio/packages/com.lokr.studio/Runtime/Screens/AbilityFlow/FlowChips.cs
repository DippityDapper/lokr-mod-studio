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
	/// <summary>A block's key values as chips on it, each opening what changes it in place: one of the game's things (a unit, a status, an effect, a sound, an animation...) its picker (B2's, AdvancedIdPickers); flags their choices; a switch flips; a number a typed box (B1's, TypedBox); a formula B12's code box with B1's live result under it ("= 9 for Gerald"), as B15's formula chip; any other text a typed box. Each change is set through Advanced's model (AdvancedSession), so every view shows it. Each popover offers the block's whole settings in the panel too.</summary>
	public static class FlowChips
	{
		/// <summary>The chip popovers' width, in canvas units.</summary>
		public const float Width = 420f;

		/// <summary>How a chip changes its value: Pick (a picker), Choose (flags' choices), Flip (a switch), Number (a typed number), Formula (a code box), Text (a typed text).</summary>
		public enum Way
		{
			Pick,
			Choose,
			Flip,
			Number,
			Formula,
			Text
		}

		/// <summary>How a chip's value is changed, by its parameter's spec.</summary>
		public static Way WayOf(ParamSpec spec)
		{
			if (AdvancedIdPickers.Has(spec.Names))
			{
				return Way.Pick;
			}
			switch (spec.Kind)
			{
				case ParamKind.Flags:
					return Way.Choose;
				case ParamKind.Switch:
					return Way.Flip;
				case ParamKind.Number:
					return Way.Number;
				case ParamKind.Expression:
					return Way.Formula;
				default:
					return Way.Text;
			}
		}

		/// <summary>How a chip reading one of the ability's own values changes it: a formula value in a code box, any other a typed number.</summary>
		public static Way WayOfNamed(FlowValue chip, OrderedJson value)
		{
			return chip.ValueType == "FIELD_EXPRESSION" && !(value != null && (value.IsNumber || TypedNumber.Parse(AdvancedFields.TextOf(value), out _))) ? Way.Formula : Way.Number;
		}

		/// <summary>The way a chip's popover changes it (its named value's way when it reads one).</summary>
		public static Way WayShown(AdvancedSession session, FlowValue chip)
		{
			return chip.ValuePath != null ? WayOfNamed(chip, chip.ValuePath.In(session.Json)) : WayOf(chip.Spec);
		}

		/// <summary>Opens what changes a chip's value under it (a picker's dialog or popover, a popover with a typed box or a code box, or a switch flipped at once), the block being of an action (its game name); a chip reading one of the ability's own values (%name) changes that value, with a line saying so; more opens the block's settings in the panel; whatever it opened, or null.</summary>
		public static Popover Open(AdvancedSession session, RectTransform layer, RectTransform anchor, FlowValue chip, string action, Action more)
		{
			string plain = AdvancedWords.Param(action, chip.Name);
			if (chip.ValuePath != null)
			{
				return Named(session, layer, anchor, chip, plain, more);
			}
			OrderedJson value = chip.Path.In(session.Json);
			switch (WayOf(chip.Spec))
			{
				case Way.Pick:
					AdvancedIdPickers.Open(session, layer, anchor, chip.Spec, chip.Path, NameLines.LastWords(plain));
					return null;
				case Way.Flip:
					bool on = value != null && (value.IsNumber ? value.Number != 0 : value.Kind == OrderedJson.Kinds.Bool ? value.Text == "true" : AdvancedFields.TextOf(value) != "0");
					Set(session, chip.Path, OrderedJson.NumberText(on ? "0" : "1"));
					return null;
			}
			return AdvancedPickers.Placed(Popover.Show(layer, anchor, plain, (pop, panel) =>
			{
				switch (WayOf(chip.Spec))
				{
					case Way.Choose:
						Choices(session, pop, panel, chip, value);
						break;
					case Way.Number:
						TypedBox number = TypedBox.Number(panel, "flow " + chip.Name, null, TypedNumber.Parse(AdvancedFields.TextOf(value), out double now) ? now : (double?)null, NumberRule.Decimal(-99999, 99999), typed =>
						{
							pop.Close();
							Set(session, chip.Path, OrderedJson.NumberText(TypedNumber.Show(typed, NumberRule.Decimal(-99999, 99999))));
							return null;
						}, -1f, 17f);
						Ui.Focus(number.Field);
						break;
					case Way.Formula:
						Formula(session, pop, panel, chip.Path, chip.Spec, value, text => AdvancedChecks.Written(chip.Spec, text));
						break;
					default:
						TypedBox text = TypedBox.Text(panel, "flow " + chip.Name, null, AdvancedFields.TextOf(value), typed =>
						{
							pop.Close();
							Set(session, chip.Path, chip.Spec.Kind == ParamKind.Number ? AdvancedChecks.Written(chip.Spec, typed) : OrderedJson.String(typed));
							return null;
						}, -1f, 17f);
						Ui.Focus(text.Field);
						break;
				}
				More(panel, pop, more);
			}, Width));
		}

		/// <summary>The popover of a chip reading one of the ability's own values: a line naming the value (every action reading it follows), then a typed number or, for a formula value, a code box with its result.</summary>
		private static Popover Named(AdvancedSession session, RectTransform layer, RectTransform anchor, FlowValue chip, string plain, Action more)
		{
			OrderedJson value = chip.ValuePath.In(session.Json);
			return AdvancedPickers.Placed(Popover.Show(layer, anchor, plain, (pop, panel) =>
			{
				AdvancedFields.Note(panel, StudioText.Get("ability_flow.chip.named", ("name", chip.Named)), 15f);
				if (WayOfNamed(chip, value) == Way.Formula)
				{
					Formula(session, pop, panel, chip.ValuePath, new ParamSpec { Kind = ParamKind.Expression }, value, text => AdvancedValues.Typed(chip.ValueType, text));
				}
				else
				{
					NumberRule rule = chip.ValueType == "FIELD_INTEGER" ? NumberRule.Wholes(-99999, 99999) : NumberRule.Decimal(-99999, 99999);
					TypedBox number = TypedBox.Number(panel, "flow " + chip.Name, null, TypedNumber.Parse(AdvancedFields.TextOf(value), out double now) ? now : (double?)null, rule, typed =>
					{
						pop.Close();
						Set(session, chip.ValuePath, AdvancedValues.Typed(chip.ValueType, TypedNumber.Show(typed, rule)));
						return null;
					}, -1f, 17f);
					Ui.Focus(number.Field);
				}
				More(panel, pop, more);
			}, Width));
		}

		/// <summary>The button opening the block's whole settings in the panel (none without more).</summary>
		private static void More(RectTransform panel, Popover pop, Action more)
		{
			if (more == null)
			{
				return;
			}
			ThemedButton all = AdvancedFields.Small(panel, StudioText.Get("ability_flow.chip.more"), () =>
			{
				pop.Close();
				more();
			}, "text", 15f);
			all.name = "All its settings";
		}

		/// <summary>Sets a value through Advanced's model as one change, raised for the tutorials; an ability the sentence says stays one when the sentence can say the result (written its way: a damage value typed as a plain number is the sentence's flat damage), so the sentence view shows the change.</summary>
		public static void Set(AdvancedSession session, JsonPath path, OrderedJson value)
		{
			OrderedJson before = session.Json;
			OrderedJson changed = AdvancedEdits.Set(before, path, value);
			if (changed == null || changed.SameAs(before))
			{
				return;
			}
			AbilityDraft said = session.Editor.Draft.IsAdvanced ? null : AdvancedSession.SentenceOf(AdvancedSession.DraftOf(session.Editor.Draft.Id, changed));
			if (said != null)
			{
				session.Editor.Replace(said);
				StudioEvents.Raise("ability.changed", ("part", "Advanced"));
			}
			else
			{
				session.Apply(changed);
			}
			StudioEvents.Raise("ability.flow_chip_set", ("param", path.LastKey ?? ""));
		}

		/// <summary>A flag's choices: any of them for flags that combine, one for those that don't.</summary>
		private static void Choices(AdvancedSession session, Popover pop, RectTransform panel, FlowValue chip, OrderedJson value)
		{
			ParamSpec spec = chip.Spec;
			List<string> on = AdvancedFields.FlagsOf(value);
			AdvancedFields.Note(panel, spec.Combines ? StudioText.Get("ability_advanced.detail.combine") : StudioText.Get("ability_advanced.detail.pick_one"), 15f);
			AdvancedFields.Chips(panel, spec.Values.Where(v => v != "NONE" || !spec.Combines).Select(v => (AdvancedWords.Flag(spec.EnumName, v), on.Contains(v), (Action)(() =>
			{
				List<string> next = spec.Combines ? (on.Contains(v) ? on.Where(f => f != v).ToList() : on.Concat(new[] { v }).ToList()) : new List<string> { v };
				pop.Close();
				Set(session, chip.Path, OrderedJson.String(next.Count == 0 ? "NONE" : string.Join("|", next)));
			}))), 16f);
		}

		/// <summary>A formula in B12's code box (checked as it is typed), its result for the caster on the stage under it as it is typed (B1's AdvancedResults), set at a path as written (written) when Enter is pressed or the box is left; refused, with why under it, when the game's grammar can't read it.</summary>
		private static void Formula(AdvancedSession session, Popover pop, RectTransform panel, JsonPath path, ParamSpec spec, OrderedJson value, Func<string, OrderedJson> written)
		{
			TextMeshProUGUI result = null;
			string now = AdvancedFields.TextOf(value);
			CodeBox box = CodeBox.Make(panel, new CodeBoxOptions
			{
				Language = CodeLanguage.Formula,
				Text = now,
				TextSize = 17f,
				LeastLines = 1,
				MostHeight = 120f,
				LineNumbers = false,
				Tools = false,
				Bigger = false,
				Hint = StudioText.Get("ability_screen.formula.hint"),
				Apply = text =>
				{
					if (string.IsNullOrWhiteSpace(text) || text.Trim() == now.Trim())
					{
						return null;
					}
					ExpressionFault? fault = ExpressionCheck.Check(text, session.Format);
					if (fault.HasValue && fault.Value.Fatal)
					{
						return StudioText.Sentence(StudioText.Get("ability_advanced.fault.prefix", ("why", AdvancedWords.Fault(fault.Value, null))));
					}
					pop.Close();
					Set(session, path, written(text.Trim()));
					return null;
				},
				Typing = text =>
				{
					if (result != null)
					{
						result.text = Result(session, text);
					}
				}
			});
			box.name = "Flow formula";
			Ui.Size(box, flexibleWidth: 1f).minWidth = 0f;
			result = Ui.Text(panel, Result(session, now), 16f, false, "slotNumber");
			result.name = "Formula result";
			result.richText = false;
		}

		/// <summary>A formula's result for the caster on the stage, or "" when there is nothing to say (a plain number says itself).</summary>
		public static string Result(AdvancedSession session, string formula)
		{
			if (string.IsNullOrWhiteSpace(formula) || TypedNumber.Parse(formula, out _))
			{
				return "";
			}
			try
			{
				return AdvancedResults.Words(session, formula) ?? "";
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_FLOW a formula's result couldn't be worked out: " + exception.Message);
				return "";
			}
		}
	}
}
