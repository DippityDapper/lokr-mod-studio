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
	/// <summary>The sentence's typed values (B1), under each slot's choices or stepper in its popover: a reach or an area's size, a line's width or a cone's angle, push and pull hexes, a sized status's strength, a status's turns (or for good), cooldown and cost as typed numbers (SentenceNumbers' rules, refused with the reason); the status as any of the game's or the mods' (picked from them all) or an id of one's own; the animation as any of the body's or a name of one's own. Each box is named "Typed " + what it sets, for tests.</summary>
	public sealed partial class AbilitySentenceScreen
	{
		/// <summary>Lays the typed boxes a slot's popover has under its choices or stepper (none for a slot with nothing to type).</summary>
		private void TypedFor(Popover pop, RectTransform panel, LinePart part)
		{
			if (part.Extra != null)
			{
				switch (part.Extra.Field)
				{
					case ExtraField.Cooldown:
						Typed(panel, "cooldown", Convert.ToInt32(part.Extra.Value), SentenceNumbers.Cooldown, value => PickTyped(part, value));
						return;
					case ExtraField.Cost:
						Typed(panel, "cost", editor.Draft.ApCost == AbilityDraft.UsersOwn ? (double?)null : editor.Draft.ApCost, SentenceNumbers.Cost, value => PickTyped(part, value));
						return;
					case ExtraField.Animation:
						TypedAnimation(panel);
						return;
					default:
						return;
				}
			}
			AbilityEffect effect = EffectOf(part);
			switch (part.Slot.Field)
			{
				case SlotField.Reach:
					if (editor.Draft.Reach.Kind != ReachKind.Itself)
					{
						Typed(panel, "reach", editor.Draft.Reach.Kind == ReachKind.Hexes ? editor.Draft.Reach.Hexes : (double?)null, SentenceNumbers.Reach, value => PickValue(part, new AbilityReach(ReachKind.Hexes, (int)value)), StudioText.Get("ability_screen.typed.hexes"));
					}
					return;
				case SlotField.Area:
					TypedArea(panel, part);
					return;
				case SlotField.Distance:
					Typed(panel, "distance", effect?.Distance, SentenceNumbers.Distance, value => PickValue(part, (int)value), StudioText.Get("ability_screen.typed.hexes"));
					return;
				case SlotField.Turns:
					Typed(panel, "turns", effect?.Turns, SentenceNumbers.Turns, value => PickValue(part, (int)value), StudioText.Get("ability_screen.typed.turns"));
					Ui.Text(panel, StudioText.Get("ability_screen.typed.turns_note", ("for_good", StudioText.Get("abilities.word.for_good"))), 16f, false, "muted");
					return;
				case SlotField.Status:
					TypedStatus(pop, panel, part, effect);
					StatusCards(panel, part, effect);
					return;
				default:
					TypedKind(panel, part);
					return;
			}
		}

		/// <summary>Whether a list slot's popover has typed boxes under its choices (a reach in hexes, an area, a status, the animation).</summary>
		private bool HasTyped(LinePart part)
		{
			if (part.Extra != null)
			{
				return part.Extra.Field == ExtraField.Animation;
			}
			switch (part.Slot.Field)
			{
				case SlotField.Reach:
					return editor.Draft.Reach.Kind != ReachKind.Itself;
				case SlotField.Area:
					return editor.Draft.Area.Shape != AreaShape.None;
				case SlotField.Status:
					return true;
				default:
					return false;
			}
		}

		/// <summary>The effect a slot belongs to (its clause's), or null.</summary>
		private AbilityEffect EffectOf(LinePart part)
		{
			int clause = part?.Slot?.Clause ?? 0;
			return clause == 0 ? editor.Draft.Main : editor.Draft.Then.ElementAtOrDefault(clause - 1);
		}

		/// <summary>A typed number box under "or type:", what it is in a word after it (hexes, turns), on the box's own row.</summary>
		private TypedBox Typed(Transform panel, string name, double? now, NumberRule rule, Func<double, string> use, string unit = null)
		{
			TypedBox box = TypedBox.Number(panel, name, StudioText.Get("typed.own"), now, rule, use, 110f, 19f);
			if (!string.IsNullOrEmpty(unit) && box.Field != null)
			{
				TextMeshProUGUI words = Ui.Text(box.Field.transform.parent, unit, 17f, false, "muted", TextAlignmentOptions.MidlineLeft);
				LayoutElement size = Ui.Size(words, height: Mathf.Round(19f * 2.2f));
				size.minWidth = 0f;
			}
			return box;
		}

		/// <summary>Sets a slot of the screen's own lines (cooldown, cost) to a typed number, closing the popover; null (taken).</summary>
		private string PickTyped(LinePart part, double value)
		{
			ClosePopover();
			editor.Apply(part.Extra, new SlotChoice((int)value, "", false));
			return null;
		}

		/// <summary>Sets a slot of the sentence to a typed value, closing the popover; null when taken, else why not (the sentence can't take it there).</summary>
		private string PickValue(LinePart part, object value)
		{
			try
			{
				AbilitySentence.Apply(editor.Draft, part.Slot, new SlotChoice(value, "", false));
			}
			catch (InvalidOperationException exception)
			{
				return exception.Message;
			}
			ClosePopover();
			editor.Apply(part.Slot, new SlotChoice(value, "", false));
			return null;
		}

		/// <summary>An area's typed size (radius or length), and a line's width or a cone's angle.</summary>
		private void TypedArea(Transform panel, LinePart part)
		{
			AbilityArea area = editor.Draft.Area;
			if (area.Shape == AreaShape.None)
			{
				return;
			}
			string unit = StudioText.Get("ability_screen.typed.radius");
			if (area.Shape == AreaShape.Line)
			{
				unit = StudioText.Get("ability_screen.typed.length");
			}
			Typed(panel, "area size", area.Size, SentenceNumbers.AreaSize, value => PickValue(part, new AbilityArea(area.Shape, (int)value, area.Width)), unit);
			if (area.Shape == AreaShape.Line)
			{
				Typed(panel, "line width", area.Width, SentenceNumbers.LineWidth, value => PickValue(part, new AbilityArea(area.Shape, area.Size, (int)value)), StudioText.Get("ability_screen.typed.width"));
			}
			else if (area.Shape == AreaShape.Cone)
			{
				Typed(panel, "cone angle", area.Width, SentenceNumbers.ConeAngle, value => PickValue(part, new AbilityArea(area.Shape, area.Size, (int)value)), StudioText.Get("ability_screen.typed.degrees"));
			}
		}

		/// <summary>A status's typed strength (for a sized one), then any status of the game's or the mods' (a picker of them all) and an id of one's own.</summary>
		private void TypedStatus(Popover pop, RectTransform panel, LinePart part, AbilityEffect effect)
		{
			if (effect == null)
			{
				return;
			}
			int clause = part.Slot.Clause;
			if (effect.StatusId == null && AbilityEffect.Sized(effect.Status))
			{
				Typed(panel, "strength", effect.Size, SentenceNumbers.Size(effect.Status), value =>
				{
					ClosePopover();
					editor.SetSize(clause, (int)value);
					return null;
				}, StrengthUnit(effect.Status));
			}
			SentenceView.WrapChip(panel, StudioText.Get("ability_screen.typed.any_status"), "text", () => PickAnyStatus(part)).name = "Any status";
			TypedBox.Text(panel, "status", StudioText.Get("ability_screen.typed.status_own"), effect.StatusId ?? "", typed =>
			{
				if (!AbilityJson.NamedStatus(typed))
				{
					return StudioText.Sentence(StudioText.Get("ability_screen.typed.status_bad", ("id", typed)));
				}
				if (AbilityJson.GameModifiers.Values.Contains(typed) || Statuses().Any(s => s.Id == typed))
				{
					return PickValue(part, typed);
				}
				return StudioText.Sentence(StudioText.Get("ability_screen.typed.status_unknown", ("id", typed)));
			}, -1f, 19f, StudioText.Get("typed.name_hint"));
		}

		/// <summary>Every status a sentence can give by id (AdvancedIdPickers.Modifiers: the mod's, the game's, the other loaded mods'), empty when they can't be listed.</summary>
		private List<PickerItem> Statuses()
		{
			try
			{
				return AdvancedIdPickers.Modifiers(AdvancedIdPickers.ContentOf(advanced), AdvancedIdPickers.ModOf(advanced), null, advanced?.ModModifiers, editor.TextOf);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN the statuses couldn't be listed: " + exception.Message);
				return new List<PickerItem>();
			}
		}

		/// <summary>What a sized status's strength counts, in words after its box.</summary>
		private static string StrengthUnit(StatusKind status)
		{
			switch (status)
			{
				case StatusKind.Slow:
					return StudioText.Get("ability_screen.typed.strength_slow");
				case StatusKind.DamageUp:
					return StudioText.Get("ability_screen.typed.strength_damage");
				default:
					return StudioText.Get("ability_screen.typed.strength_armor");
			}
		}

		/// <summary>Opens every status a sentence can give, the mod's own first, then the game's, then the other mods' (AdvancedIdPickers.Modifiers), to set a status slot to one.</summary>
		private void PickAnyStatus(LinePart part)
		{
			ClosePopover();
			if (app == null)
			{
				return;
			}
			List<PickerItem> items = Statuses();
			if (items.Count == 0)
			{
				return;
			}
			string key = part.Key;
			app.ShowDialog(new CataloguePicker(StudioText.Get("ability_screen.typed.any_status_title"), StudioText.Get("ability_screen.typed.any_status_intro"), items, item =>
			{
				LinePart now = Current(key);
				if (now?.Slot != null && AbilityJson.NamedStatus(item.Id))
				{
					editor.Apply(now.Slot, new SlotChoice(item.Id, item.Name, false));
				}
			}));
		}

		/// <summary>The animation as a name of one's own (any the body has, or one its art will have; checked as the game reads AnimationID).</summary>
		private void TypedAnimation(Transform panel)
		{
			TypedBox.Text(panel, "animation", StudioText.Get("ability_screen.typed.animation_own"), editor.Draft.Animation ?? "", typed =>
			{
				string problem = AbilityEditor.AnimationProblem(typed);
				if (problem != null)
				{
					return problem;
				}
				ClosePopover();
				return editor.SetAnimation(typed);
			}, -1f, 19f, StudioText.Get("typed.name_hint"));
			if (editor.Caster.Animations != null)
			{
				Ui.Text(panel, StudioText.Get("ability_screen.typed.animation_note", ("caster", editor.Caster.Name)), 16f, false, "muted");
			}
		}
	}
}
