using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The portraits of a unit picker's rows (CataloguePicker.WithPortraits): each unit's fight portrait in a content as the turn order draws it (QuickFightPortraits, one a frame, drawn while the picker shows), its initials until it is drawn, and kept for good when it can't be.</summary>
	public sealed class PickerPortraits : MonoBehaviour
	{
		/// <summary>A row's portrait's side, in canvas units.</summary>
		public const float Side = 48f;

		/// <summary>The content the units are drawn from.</summary>
		public StudioContent Content;

		private readonly List<(RawImage picture, string unit)> waiting = new List<(RawImage, string)>();

		private static int tickedAt = -1;

		/// <summary>A row's portrait: a square of the theme's shade with the unit's initials, its picture put in once it is drawn (at once when it already was).</summary>
		public void Add(Transform row, string unit, string name)
		{
			Image back = Ui.Fill(row, "shade", 1f, "Portrait");
			back.raycastTarget = false;
			LayoutElement size = Ui.Size(back, Side, Side);
			size.minWidth = Side;
			size.minHeight = Side;
			TextMeshProUGUI initials = Ui.Text(back.transform, QuickFightTurnBar.Initials(name), 18f, true, "muted", TextAlignmentOptions.Center);
			initials.name = "Initials";
			initials.raycastTarget = false;
			Ui.Stretch(initials.rectTransform);
			RawImage picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			picture.transform.SetParent(back.transform, false);
			picture.raycastTarget = false;
			Ui.Stretch(picture.rectTransform);
			Texture2D drawn = string.IsNullOrEmpty(unit) ? null : QuickFightPortraits.Of(Content, unit);
			Show(picture, drawn);
			if (drawn == null && !string.IsNullOrEmpty(unit) && !QuickFightPortraits.Tried(Content, unit))
			{
				waiting.Add((picture, unit));
			}
		}

		/// <summary>How many rows still wait for their portrait.</summary>
		public int Waiting => waiting.Count;

		private void Update()
		{
			if (waiting.Count == 0 || Content == null)
			{
				return;
			}
			if (tickedAt != Time.frameCount)
			{
				tickedAt = Time.frameCount;
				QuickFightPortraits.Tick();
			}
			for (int i = waiting.Count - 1; i >= 0; i--)
			{
				(RawImage picture, string unit) row = waiting[i];
				if (row.picture == null)
				{
					waiting.RemoveAt(i);
					continue;
				}
				Texture2D drawn = QuickFightPortraits.Of(Content, row.unit);
				if (drawn != null || QuickFightPortraits.Tried(Content, row.unit))
				{
					Show(row.picture, drawn);
					waiting.RemoveAt(i);
				}
			}
		}

		private static void Show(RawImage picture, Texture2D drawn)
		{
			picture.texture = drawn;
			picture.color = drawn != null ? Color.white : Color.clear;
			Transform initials = picture.transform.parent.Find("Initials");
			if (initials != null)
			{
				initials.gameObject.SetActive(drawn == null);
			}
		}
	}
}
