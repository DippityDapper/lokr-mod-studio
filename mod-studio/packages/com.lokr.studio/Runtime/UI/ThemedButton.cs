using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A button drawn by the theme: its face swaps to the pressed sprite while held (Kenney's buttons lose their raised edge) and its label follows it down; hover shows the theme's hover picture of its face (its role with _hover, such as button_hover) untinted when the theme has one, else tints it; disabled, it wears the theme's flat grey face (raised as the others, so its label stays where a working button's is) and a greyed label, so it can't be taken for one that works. The label is only ever moved by the change from where its builder placed it, and never when a layout group places it, so no state can push it off its face.</summary>
	public sealed class ThemedButton : Button
	{
		/// <summary>The sprite the face shows when not held.</summary>
		public Sprite normalSprite;

		/// <summary>The sprite the face shows while held, or null to keep the normal one.</summary>
		public Sprite pressedSprite;

		/// <summary>The sprite the face shows while disabled, or null to keep the normal one.</summary>
		public Sprite disabledSprite;

		/// <summary>The button's label, or null for a button without text.</summary>
		public TextMeshProUGUI label;

		/// <summary>The label's colour while the button works.</summary>
		public Color labelColor = Color.white;

		/// <summary>The label's colour while the button is disabled.</summary>
		public Color disabledLabelColor = Color.grey;

		/// <summary>How far the label moves down while held (the raised edge's height), in canvas units; builders place it this far above the face's middle.</summary>
		public float raise = 2f;

		/// <summary>The kind of button (Ui.Button's), so a dialog can find its main button (DialogKeys).</summary>
		public ButtonKind kind;

		/// <summary>What a role's hover picture is called: the role with this after it.</summary>
		public const string HoverSuffix = "_hover";

		private float lowered;

		private Sprite hoverFor;

		private Sprite hoverSprite;

		/// <summary>How far the label is moved down from where its builder placed it now, in canvas units.</summary>
		public float Lowered => lowered;

		/// <summary>Clicks it (when it works), telling ClickRescue the press got its click.</summary>
		public override void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData)
		{
			ClickRescue.Clicked();
			base.OnPointerClick(eventData);
		}

		/// <summary>Swaps the face's sprite and moves and colours the label with the state, after the colour tint.</summary>
		protected override void DoStateTransition(SelectionState state, bool instant)
		{
			base.DoStateTransition(state, instant);
			bool held = state == SelectionState.Pressed;
			bool off = state == SelectionState.Disabled;
			if (image != null && normalSprite != null)
			{
				Sprite hover = state == SelectionState.Highlighted ? HoverSprite() : null;
				image.sprite = off && disabledSprite != null ? disabledSprite : held && pressedSprite != null ? pressedSprite : hover != null ? hover : normalSprite;
				if (hover != null && transition == Transition.ColorTint)
				{
					image.CrossFadeColor(colors.normalColor * colors.colorMultiplier, instant ? 0f : colors.fadeDuration, true, true);
				}
			}
			if (label != null)
			{
				Lower(held ? raise : 0f);
				label.color = off ? disabledLabelColor : labelColor;
			}
		}

		/// <summary>The theme's hover picture of the normal sprite's role, or null when the theme has none (looked up again when the normal sprite changes).</summary>
		private Sprite HoverSprite()
		{
			if (hoverFor != normalSprite)
			{
				hoverFor = normalSprite;
				StudioTheme theme = StudioTheme.Current;
				string role = normalSprite.name + HoverSuffix;
				hoverSprite = theme.HasSprite(role) ? theme.SpriteOf(role) : null;
			}
			return hoverSprite;
		}

		/// <summary>Moves the label down to this far below where its builder placed it, by the change since its last move; a label a layout group places is left to the group.</summary>
		private void Lower(float by)
		{
			if (Mathf.Approximately(by, lowered) || LaidOut(label.rectTransform))
			{
				return;
			}
			label.rectTransform.anchoredPosition += new Vector2(0f, lowered - by);
			lowered = by;
		}

		/// <summary>Whether a layout group on its parent places a rectangle (moving it by hand would fight the group, and its anchors are the group's).</summary>
		public static bool LaidOut(RectTransform rect)
		{
			LayoutGroup group = rect.parent != null ? rect.parent.GetComponent<LayoutGroup>() : null;
			if (group == null || !group.enabled)
			{
				return false;
			}
			LayoutElement element = rect.GetComponent<LayoutElement>();
			return element == null || !element.ignoreLayout;
		}
	}
}
