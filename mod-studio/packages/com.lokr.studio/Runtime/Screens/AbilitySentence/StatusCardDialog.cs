using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using CharacterStats = Lokr.Studio.Characters.CharacterStats;
using CharacterWords = Lokr.Studio.Characters.CharacterWords;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The status card (B15): a status of the mod's own, or what an always-on ability always has and does. A status's name and description (the mod's COMBAT_MODIFIER_ texts) and icon; while it is on: its stats added or multiplied (+2 armor, ×1.5 damage) as chips with a typed value, states as switches, an effect shown on its unit; "each turn:" (heals it, or hurts it) and "when hit:" (deals damage back, or heals it) as small sentences with their amounts; the abilities giving it. Done writes it through the ability's editor (one change, undone at once); its every other field and event is the Advanced view's. Each piece is named for the tests.</summary>
	public sealed class StatusCardDialog : StudioPage
	{
		private readonly AbilityEditor editor;

		private readonly string statusId;

		private readonly StatusBody body;

		private readonly List<string> usedBy;

		private readonly Action<string> done;

		private string name;

		private string description;

		private RectTransform content;

		private StudioApp app;

		private readonly KeptScrolls scrolls = new KeptScrolls();

		/// <summary>A card of a status of its own by id (statusId; new when the ability has none of that id), or of the always-on ability's body (statusId null); usedBy the abilities giving it; done called with its id once it is written.</summary>
		public StatusCardDialog(AbilityEditor editor, string statusId, StatusBody body, IEnumerable<string> usedBy, Action<string> done)
		{
			this.editor = editor;
			this.statusId = statusId;
			this.body = (body ?? new StatusBody()).Clone();
			this.usedBy = (usedBy ?? Enumerable.Empty<string>()).ToList();
			this.done = done;
			if (statusId != null)
			{
				name = editor.TextOf(StatusCard.NameKeyOf(statusId)) ?? "";
				description = editor.TextOf("COMBAT_MODIFIER_" + statusId + "_DESCRIPTION") ?? "";
			}
		}

		/// <summary>The body as the card has it now.</summary>
		public StatusBody Body => body;

		/// <summary>What the dialog is.</summary>
		public override string Title => statusId == null ? StudioText.Get("status_card.title_always") : StudioText.Get("status_card.title");

		/// <summary>Lays out the heading, the card's parts in a list that scrolls, and Done, Take it out and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 30f, true);
			Ui.Text(panel, statusId == null ? StudioText.Get("status_card.intro_always", ("caster", editor.Caster.Name)) : StudioText.Get("status_card.intro", ("id", statusId)), 17f, false, "muted");
			ScrollRect list = UiAnchors.Register("status.card", Ui.List(panel, out content, 10f));
			list.name = "Status card";
			Ui.Size(list, height: 470f);
			Fill();
			scrolls.Keep("card", list);
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			if (statusId != null && editor.Draft.Statuses.Any(c => c.Id == statusId))
			{
				Ui.Button(buttons.transform, StudioText.Get("status_card.remove"), () =>
				{
					app.CloseDialog();
					editor.RemoveStatus(statusId);
				}, ButtonKind.Plain).name = "Take it out";
			}
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 150f);
			Ui.Button(buttons.transform, StudioText.Get("status_card.done"), () =>
			{
				app.CloseDialog();
				Apply();
			}, ButtonKind.Primary, 150f).name = "Done";
		}

		/// <summary>Writes the card through the ability's editor: its body, and a status's name and description.</summary>
		public void Apply()
		{
			editor.SetBody(statusId, body);
			if (statusId != null)
			{
				editor.SetText(StatusCard.NameKeyOf(statusId), (name ?? "").Trim());
				editor.SetText("COMBAT_MODIFIER_" + statusId + "_DESCRIPTION", (description ?? "").Trim());
			}
			done?.Invoke(statusId);
		}

		/// <summary>Sets the status's name (written on Done).</summary>
		public void SetName(string text)
		{
			name = text ?? "";
		}

		/// <summary>Adds a stat it changes (added 1, or multiplied by 1.5), unless it has it.</summary>
		public void AddStat(string stat, bool times)
		{
			if (!body.Stats.Any(s => s.Stat == stat && s.Times == times))
			{
				body.Stats.Add(new StatusStat { Stat = stat, Value = times ? 1.5 : 1, Times = times });
			}
			Refill();
		}

		/// <summary>Sets what it does each turn (null: nothing) or when hit.</summary>
		public void SetEvent(bool eachTurn, EffectKind? what)
		{
			AbilityEffect now = eachTurn ? body.EachTurn : body.WhenHit;
			AbilityEffect next = null;
			if (what.HasValue)
			{
				next = AbilityEffect.Of(what.Value, EffectWho.Caster);
				next.Amount = now != null && !now.Amount.FromAttack ? now.Amount : AbilityAmount.Flat(1);
				next.Type = now?.Type ?? DamageKind.True;
			}
			if (eachTurn)
			{
				body.EachTurn = next;
			}
			else
			{
				body.WhenHit = next;
			}
			Refill();
		}

		private void Refill()
		{
			if (content == null)
			{
				return;
			}
			for (int i = content.childCount - 1; i >= 0; i--)
			{
				UnityEngine.Object.Destroy(content.GetChild(i).gameObject);
			}
			Fill();
			LayoutRebuilder.ForceRebuildLayoutImmediate(content);
		}

		private void Fill()
		{
			if (statusId != null)
			{
				Heading(StudioText.Get("status_card.name"));
				Ui.TextField(content, StudioText.Get("status_card.name_hint"), name, text => name = text).name = "Status name";
				Heading(StudioText.Get("status_card.description"));
				Ui.TextField(content, StudioText.Get("status_card.description_hint"), description, text => description = text).name = "Status description";
				Heading(StudioText.Get("status_card.icon"));
				IconRow();
				Ui.Text(content, StudioText.Get("status_card.icon_note"), 15f, false, "muted");
			}
			Heading(StudioText.Get("status_card.while_on"));
			foreach (StatusStat stat in body.Stats.ToList())
			{
				StatRow(stat);
			}
			Ui.Text(content, StudioText.Get("status_card.add_stat"), 16f, false, "muted");
			AdvancedFields.Chips(content, CharacterStats.Main.Concat(CharacterStats.More).Where(s => !body.Stats.Any(b => b.Stat == s)).Select(s => (CharacterWords.Stat(s), false, (Action)(() => AddStat(s, false)))), 16f).name = "Add a stat";
			Heading(StudioText.Get("status_card.states"));
			foreach (string state in StatusBody.CardStates)
			{
				string each = state;
				AdvancedFields.Check(content, AbilityWords.State(state), body.States.Contains(state), on =>
				{
					body.States.Remove(each);
					if (on)
					{
						body.States.Add(each);
					}
				}).name = "State " + state;
			}
			Heading(StudioText.Get("status_card.effect"));
			TypedBox.Text(content, "status effect", null, body.Effect ?? "", typed =>
			{
				body.Effect = typed.Length == 0 ? null : typed;
				return null;
			}, -1f, 18f, StudioText.Get("status_card.effect_hint"));
			Ui.Text(content, StudioText.Get("status_card.effect_note"), 15f, false, "muted");
			EventRow(true);
			EventRow(false);
			if (statusId != null)
			{
				Heading(StudioText.Get("status_card.used_by"));
				Ui.Text(content, usedBy.Count == 0 ? StudioText.Get("status_card.used_by_none") : StudioText.List(usedBy), 17f, false, "text");
				Ui.Text(content, StudioText.Get("status_card.advanced_note"), 15f, false, "muted");
			}
		}

		/// <summary>The icon's row: its picture as the game shows it (when it can be drawn), its name typed, and Pick an icon… (the status icon picker, the mod's own pictures and My own picture… in it; back to the card after).</summary>
		private void IconRow()
		{
			HorizontalLayoutGroup row = Ui.Row(content, 10f, null, "Status icon row");
			row.childAlignment = TextAnchor.MiddleLeft;
			Sprite sprite = string.IsNullOrEmpty(body.Icon) ? null : AbilityIconDialog.Load(body.Icon, editor.ModRoot, IconSet.Status);
			RectTransform frame = Ui.Node("Status icon picture", row.transform);
			LayoutElement frameSize = Ui.Size(frame, 48f, 48f);
			frameSize.minWidth = 48f;
			frameSize.flexibleWidth = 0f;
			Image picture = frame.gameObject.AddComponent<Image>();
			picture.sprite = sprite;
			picture.preserveAspect = true;
			picture.color = sprite != null ? Color.white : StudioTheme.Current.ColorOf("card");
			TypedBox typed = TypedBox.Text(row.transform, "status icon", null, body.Icon ?? "", text =>
			{
				body.Icon = text.Length == 0 ? null : text;
				return null;
			}, -1f, 18f, StudioText.Get("status_card.icon_hint"));
			Ui.Size(typed.Root, flexibleWidth: 1f).minWidth = 0f;
			SentenceView.Chip(row.transform, StudioText.Get("status_card.pick_icon"), "text", PickIcon, 16f).name = "Pick an icon";
		}

		/// <summary>Opens the status icon picker (the game's statuses' icons and the mod's own, My own picture… among its buttons), the card shown again after with the icon picked, or as it was on Cancel.</summary>
		public void PickIcon()
		{
			if (app == null)
			{
				return;
			}
			app.ShowDialog(new AbilityIconDialog(AbilityIconDialog.GameStatusIcons(), body.Icon, icon =>
			{
				body.Icon = string.IsNullOrEmpty(icon) ? null : icon;
				app.ShowDialog(this);
			}, editor.ModRoot, statusId, IconSet.Status, () => app.ShowDialog(this)));
		}

		/// <summary>Sets the status's icon (the game's or the mod's name for it; null: none), shown on the card at once.</summary>
		public void SetIcon(string icon)
		{
			body.Icon = string.IsNullOrEmpty(icon) ? null : icon;
			Refill();
		}

		private void Heading(string text)
		{
			Ui.Text(content, text, 19f, true, "text");
		}

		/// <summary>A stat's row: its words, its value typed, add or multiply, and a way to take it out.</summary>
		private void StatRow(StatusStat stat)
		{
			HorizontalLayoutGroup row = Ui.Row(content, 8f, null, "Stat " + stat.Stat);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(row.transform, AbilityWords.Stat(stat), 18f, false, "slotNumber", TextAlignmentOptions.MidlineLeft);
			Ui.Size(words, flexibleWidth: 1f);
			TypedBox.Number(row.transform, "stat " + stat.Stat, null, stat.Value, NumberRule.Decimal(-999, 999), value =>
			{
				stat.Value = value;
				words.text = AbilityWords.Stat(stat);
				return null;
			}, 90f, 18f);
			SentenceView.Chip(row.transform, stat.Times ? StudioText.Get("status_card.times") : StudioText.Get("status_card.plus"), "text", () =>
			{
				stat.Times = !stat.Times;
				Refill();
			}, 16f).name = "Add or multiply";
			SentenceView.Chip(row.transform, StudioText.Get("status_card.take_out"), "muted", () =>
			{
				body.Stats.Remove(stat);
				Refill();
			}, 16f).name = "Take out";
		}

		/// <summary>"Each turn:" or "When hit:": what it does as choice chips, then its amount and damage kind.</summary>
		private void EventRow(bool eachTurn)
		{
			AbilityEffect effect = eachTurn ? body.EachTurn : body.WhenHit;
			Heading(eachTurn ? StudioText.Get("status_card.each_turn") : StudioText.Get("status_card.when_hit"));
			List<(string, bool, Action)> chips = new List<(string, bool, Action)>
			{
				(StudioText.Get("status_card.nothing"), effect == null, () => SetEvent(eachTurn, null)),
				(eachTurn ? AbilityWords.EachTurnLabel(EffectKind.Heal) : AbilityWords.WhenHitLabel(EffectKind.Heal), effect?.What == EffectKind.Heal, () => SetEvent(eachTurn, EffectKind.Heal)),
				(eachTurn ? AbilityWords.EachTurnLabel(EffectKind.Damage) : AbilityWords.WhenHitLabel(EffectKind.Damage), effect?.What == EffectKind.Damage, () => SetEvent(eachTurn, EffectKind.Damage))
			};
			AdvancedFields.Chips(content, chips, 16f).name = eachTurn ? "Each turn" : "When hit";
			if (effect == null)
			{
				return;
			}
			HorizontalLayoutGroup row = Ui.Row(content, 8f, null, eachTurn ? "Each turn amount" : "When hit amount");
			row.childAlignment = TextAnchor.MiddleLeft;
			TypedBox.Number(row.transform, eachTurn ? "each turn amount" : "when hit amount", StudioText.Get("status_card.amount"), effect.Amount.IsFormula ? (double?)null : effect.Amount.Value, NumberRule.Wholes(1, 999), value =>
			{
				effect.Amount = AbilityAmount.Flat((int)value);
				return null;
			}, 90f, 18f);
			if (effect.What == EffectKind.Damage)
			{
				AdvancedFields.Chips(content, Enum.GetValues(typeof(DamageKind)).Cast<DamageKind>().Where(t => t != DamageKind.Armor).Select(t => (AbilityWords.Type(t), effect.Type == t, (Action)(() =>
				{
					effect.Type = t;
					Refill();
				}))), 16f);
			}
		}
	}
}
