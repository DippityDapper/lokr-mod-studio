using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>One of a hero's places shown big, to place its picture well (the hero screen's portrait is 560 by 756 in the game): drawn as the game will show it at up to the dialog's height (the map figure three times its size), dragged to move it and zoomed with the wheel or the zoom buttons as on its card, its zoom said, Reset and Done; it draws again whenever the place changes.</summary>
	public sealed class HeroPortraitDialog : StudioPage
	{
		/// <summary>The most height the place is shown at.</summary>
		public const float Most = 470f;

		private readonly HeroPortraitsPanel panel;

		private readonly WorkbenchSession session;

		private readonly PortraitPlace place;

		private RawImage picture;

		private TextMeshProUGUI zoom;

		private ThemedButton reset;

		private int drawnAt = -1;

		/// <summary>The dialog of a place of a portraits panel.</summary>
		public HeroPortraitDialog(HeroPortraitsPanel panel, WorkbenchSession session, PortraitPlace place)
		{
			this.panel = panel;
			this.session = session;
			this.place = place;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => HeroWords.PlaceLong(place);

		/// <summary>Lays out the place's name and size, how to use it, the big picture, and the zoom, Reset and Done.</summary>
		public override void Build(RectTransform dialog, StudioApp app)
		{
			Ui.Text(dialog, HeroWords.PlaceLong(place), 26f, true);
			Ui.Text(dialog, HeroWords.Size(place), WorkbenchUi.NoteSize, true, "muted");
			Ui.Text(dialog, HeroWords.How(session, place, panel.Placeable(place)), WorkbenchUi.NoteSize, false, "muted");
			RectTransform holder = Ui.Node("Frame", dialog);
			Ui.Size(holder, height: Most + 8f).minHeight = Most + 8f;
			holder.gameObject.AddComponent<RectMask2D>();
			Image ground = Ui.Fill(holder, "shade", place == PortraitPlace.MapFigure ? 0.16f : 0.06f, "Ground");
			Ui.Stretch(ground.rectTransform);
			HeroPortraitDrag drag = ground.gameObject.AddComponent<HeroPortraitDrag>();
			drag.Place = place;
			drag.Panel = panel;
			drag.Shown = Most;
			picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			HeroPortraits.Cover(picture.rectTransform, place);
			picture.transform.SetParent(holder, false);
			picture.raycastTarget = false;
			picture.color = new Color(1f, 1f, 1f, 0f);
			RectTransform rect = picture.rectTransform;
			bool figure = place == PortraitPlace.MapFigure;
			rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, figure ? 0f : 0.5f);
			rect.anchoredPosition = figure ? new Vector2(0f, 16f) : Vector2.zero;
			HorizontalLayoutGroup buttons = Ui.Row(dialog, 8f, null, "Buttons");
			bool placeable = panel.Placeable(place);
			ThemedButton less = WorkbenchUi.Small(buttons.transform, StudioText.Get("hero.portraits.zoom_out"), () => panel.Zoom(place, 1 / 1.15), ButtonKind.Plain, 44f, 44f);
			less.name = "Zoom out";
			less.interactable = placeable;
			Ui.WhyDisabled(less, () => panel.WhyFixed(place));
			ThemedButton more = WorkbenchUi.Small(buttons.transform, StudioText.Get("hero.portraits.zoom_in"), () => panel.Zoom(place, 1.15), ButtonKind.Plain, 44f, 44f);
			more.name = "Zoom in";
			more.interactable = placeable;
			Ui.WhyDisabled(more, () => panel.WhyFixed(place));
			zoom = Ui.Text(buttons.transform, "", WorkbenchUi.NoteSize, false, "muted", TextAlignmentOptions.Center);
			zoom.enableWordWrapping = false;
			Ui.Size(zoom, 80f).minWidth = 80f;
			reset = WorkbenchUi.Small(buttons.transform, StudioText.Get("hero.portraits.reset"), () => panel.Reset(place), ButtonKind.Plain, 90f, 44f);
			reset.name = "Reset";
			Ui.WhyDisabled(reset, () => panel.WhyFixed(place) ?? StudioText.Get("hero.portraits.why.not_moved"));
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("hero.portraits.done"), app.CloseDialog, ButtonKind.Primary, 150f);
			holder.gameObject.AddComponent<HeroPortraitDialogDriver>().Dialog = this;
			Draw();
		}

		/// <summary>Draws the place again when it changed since it was drawn last.</summary>
		public void Draw()
		{
			if (picture == null || drawnAt == panel.Version)
			{
				return;
			}
			drawnAt = panel.Version;
			bool figure = place == PortraitPlace.MapFigure;
			(int width, int height) size = CharacterPortraits.Size(place);
			int tall = Mathf.RoundToInt(Most);
			int wide = size.width <= 0 ? 0 : Mathf.RoundToInt(Most * size.width / size.height);
			ArtImage made = panel.Image(place, wide, tall);
			HeroWords.Gone(picture.texture);
			picture.texture = made == null ? null : HeroPortraitsPanel.Texture(made, "Bigger " + place);
			picture.color = made == null ? new Color(1f, 1f, 1f, 0f) : Color.white;
			if (made != null)
			{
				float scale = figure ? 3f : 1f;
				picture.rectTransform.sizeDelta = new Vector2(made.Width * scale, made.Height * scale);
				if (picture.texture != null && figure)
				{
					picture.texture.filterMode = FilterMode.Point;
				}
			}
			bool moved = session.Draft.PortraitLook.Framing.TryGetValue(place, out PortraitFraming framing) && !framing.IsDefault;
			zoom.text = StudioText.Get("hero.portraits.zoom", ("percent", Mathf.RoundToInt((float)(moved ? framing.Zoom : 1) * 100f)));
			LayoutElement zoomSize = zoom.GetComponent<LayoutElement>();
			zoomSize.preferredWidth = Mathf.Max(80f, zoom.preferredWidth + 8f);
			zoomSize.minWidth = zoomSize.preferredWidth;
			reset.interactable = panel.Placeable(place) && moved;
		}
	}

	/// <summary>Draws a bigger view of a place again from the program's update loop when the place changed.</summary>
	public sealed class HeroPortraitDialogDriver : MonoBehaviour
	{
		/// <summary>The dialog driven.</summary>
		public HeroPortraitDialog Dialog;

		private void Update()
		{
			Dialog?.Draw();
		}
	}
}
