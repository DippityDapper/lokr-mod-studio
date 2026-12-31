using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The mods page's line telling of a newer release (UpdateNotice): a card under the page's heading, "LoKR modding 0.2.0 is out (you have 0.1.0)..." with Open the Releases page and Not now; hidden, taking no room, while nothing is told, and shown or taken away as soon as the notice changes.</summary>
	public sealed class UpdateNoticeCard : MonoBehaviour
	{
		/// <summary>The line's words, or null while nothing is told.</summary>
		public TextMeshProUGUI Words { get; private set; }

		/// <summary>Open the Releases page, or null while nothing is told.</summary>
		public ThemedButton OpenButton { get; private set; }

		/// <summary>Not now, or null while nothing is told.</summary>
		public ThemedButton NotNowButton { get; private set; }

		/// <summary>The release told of, or null.</summary>
		public string Showing { get; private set; }

		/// <summary>Adds the card to a page's column, as the notice is now, following it from then on.</summary>
		public static UpdateNoticeCard Add(Transform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 14, 14), 6f);
			card.gameObject.name = "Update notice";
			UpdateNoticeCard notice = card.gameObject.AddComponent<UpdateNoticeCard>();
			notice.Refresh();
			UpdateNotice.Changed += notice.Refresh;
			return notice;
		}

		/// <summary>Lays the card out again for the release told of now (its words and buttons), or hides it when there is none.</summary>
		public void Refresh()
		{
			if (this == null)
			{
				UpdateNotice.Changed -= Refresh;
				return;
			}
			string told = UpdateNotice.Told;
			for (int i = transform.childCount - 1; i >= 0; i--)
			{
				GameObject child = transform.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					Destroy(child);
				}
				else
				{
					DestroyImmediate(child);
				}
			}
			Showing = told;
			Words = null;
			OpenButton = null;
			NotNowButton = null;
			gameObject.SetActive(told != null);
			if (told == null)
			{
				return;
			}
			HorizontalLayoutGroup row = Ui.Row(transform, 16f);
			row.childAlignment = TextAnchor.MiddleLeft;
			Words = Ui.Text(row.transform, StudioText.Get("update.line", ("newer", told), ("current", UpdateNotice.Copy)), Ui.BodySize, false, "text", TextAlignmentOptions.MidlineLeft);
			Words.name = "Update line";
			Ui.Size(Words, flexibleWidth: 1f);
			OpenButton = Ui.Button(row.transform, StudioText.Get("update.open"), UpdateNotice.OpenPage, ButtonKind.Plain);
			OpenButton.name = "Open the Releases page";
			NotNowButton = Ui.Button(row.transform, StudioText.Get("update.not_now"), UpdateNotice.NotNow, ButtonKind.Plain);
			NotNowButton.name = "Not now";
		}

		private void OnDestroy()
		{
			UpdateNotice.Changed -= Refresh;
		}
	}
}
