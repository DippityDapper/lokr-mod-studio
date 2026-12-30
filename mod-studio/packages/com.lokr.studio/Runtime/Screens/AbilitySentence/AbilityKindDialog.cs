using System;
using Lokr.Studio.Abilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Starting a new ability from what it mainly does: each kind (strike, shoot, area blast, heal, status, push, pull, dash, summon, cleanse, teleport, swap, always on) with a line saying what it is; picking one makes it, Cancel or a click beside the dialog keeps what was there.</summary>
	public sealed class AbilityKindDialog : StudioPage
	{
		private readonly Action<AbilityKind> picked;

		private readonly Action copy;

		/// <summary>The dialog, calling picked with the kind chosen, and copy (null: not offered) for copying a game ability instead.</summary>
		public AbilityKindDialog(Action<AbilityKind> picked, Action copy = null)
		{
			this.picked = picked;
			this.copy = copy;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("ability_screen.new.title");

		/// <summary>Lays out the title, the line under it, the kinds three to a row and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("ability_screen.new.title"), 34f, true);
			Ui.Text(panel, StudioText.Get("ability_screen.new.text"), 20f, false, "muted");
			GridLayoutGroup grid = Ui.Node("Kinds", panel).gameObject.AddComponent<GridLayoutGroup>();
			UiAnchors.Register("ability.kinds", grid);
			grid.cellSize = new Vector2((StudioApp.DialogWidth - 72f - 24f) / 3f, 108f);
			grid.spacing = new Vector2(12f, 10f);
			grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			grid.constraintCount = 3;
			foreach (AbilityKind kind in Enum.GetValues(typeof(AbilityKind)))
			{
				AbilityKind chosen = kind;
				Image face = Ui.Image(grid.transform, "button", null, "Kind");
				ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
				button.targetGraphic = face;
				button.normalSprite = face.sprite;
				button.pressedSprite = StudioTheme.Current.SpriteOf("button_pressed");
				button.navigation = new Navigation { mode = Navigation.Mode.None };
				VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
				words.padding = Ui.Pad(16, 16, 9, 14);
				words.childControlWidth = true;
				words.childControlHeight = true;
				words.childForceExpandWidth = true;
				words.childForceExpandHeight = false;
				Ui.Text(face.transform, AbilityWords.KindLabel(kind), 22f, true, "slotAction");
				Ui.Text(face.transform, KindText(kind), 17f, false, "muted");
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					app.CloseDialog();
					StudioEvents.Raise("ability.kind_chosen", ("kind", chosen));
					picked?.Invoke(chosen);
				});
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			if (copy != null)
			{
				UiAnchors.Register("ability.copy", Ui.Button(buttons.transform, StudioText.Get("copy_ability.entry"), () =>
				{
					app.CloseDialog();
					copy();
				}, ButtonKind.Plain)).name = "Copy a game ability";
			}
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
		}

		/// <summary>What a kind is, in a short line.</summary>
		public static string KindText(AbilityKind kind)
		{
			switch (kind)
			{
				case AbilityKind.Strike:
					return StudioText.Get("ability_screen.kind_text.strike");
				case AbilityKind.Shoot:
					return StudioText.Get("ability_screen.kind_text.shoot");
				case AbilityKind.Blast:
					return StudioText.Get("ability_screen.kind_text.blast");
				case AbilityKind.Heal:
					return StudioText.Get("ability_screen.kind_text.heal");
				case AbilityKind.Status:
					return StudioText.Get("ability_screen.kind_text.status");
				case AbilityKind.Push:
					return StudioText.Get("ability_screen.kind_text.push");
				case AbilityKind.Pull:
					return StudioText.Get("ability_screen.kind_text.pull");
				case AbilityKind.Summon:
					return StudioText.Get("ability_screen.kind_text.summon");
				case AbilityKind.Cleanse:
					return StudioText.Get("ability_screen.kind_text.cleanse");
				case AbilityKind.Teleport:
					return StudioText.Get("ability_screen.kind_text.teleport");
				case AbilityKind.Swap:
					return StudioText.Get("ability_screen.kind_text.swap");
				case AbilityKind.Passive:
					return StudioText.Get("ability_screen.kind_text.passive");
				default:
					return StudioText.Get("ability_screen.kind_text.dash");
			}
		}
	}
}
