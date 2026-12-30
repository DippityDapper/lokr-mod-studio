using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Asking before something is done that can't be taken back (deleting an effect, an ability, a character, a mod or a test profile, wiping a throwaway, restoring a snapshot, resetting a copy's changes): its title, what it does in words, a line for each thing it touches (the abilities that use it, what happens to them), then Cancel and the button that does it, in the danger colour. Cancel closes it (or calls cancelled, which goes back where it was asked from); the button closes it and then does it. Shared by every screen that asks first.</summary>
	public sealed class ConfirmDialog : StudioPage
	{
		private readonly string title;

		private readonly string text;

		private readonly IReadOnlyList<string> lines;

		private readonly string go;

		private readonly Action confirmed;

		private readonly Action cancelled;

		private string markedTitle;

		private string titleName;

		/// <summary>A question of a title and text, with lines under it (or none), go the label of the button that does it, confirmed called once it is closed, cancelled (when given) called by Cancel in place of closing it.</summary>
		public ConfirmDialog(string title, string text, string go, Action confirmed, IReadOnlyList<string> lines = null, Action cancelled = null)
		{
			this.cancelled = cancelled;
			this.title = title ?? "";
			this.text = text ?? "";
			this.go = go ?? "";
			this.confirmed = confirmed;
			this.lines = lines ?? new string[0];
		}

		/// <summary>What the dialog asks.</summary>
		public override string Title => title;

		/// <summary>What it does, in words.</summary>
		public string Text => text;

		/// <summary>The lines under it.</summary>
		public IReadOnlyList<string> Lines => lines;

		/// <summary>The kind of the button that does it: the danger colour, unless it takes nothing away (Primary: making a copy).</summary>
		public ButtonKind GoKind { get; set; } = ButtonKind.Danger;

		/// <summary>Shows the title on one line with only a name in it shortened when it is long (NameLine.Fit, the whole title on hover): marked is the title with NameLine.Marker where the name goes; returns the dialog.</summary>
		public ConfirmDialog NameInTitle(string marked, string name)
		{
			markedTitle = marked;
			titleName = name;
			return this;
		}

		/// <summary>Lays out the title (on one line with a long name shortened, when NameInTitle was given), the text, its lines, then Cancel and the button that does it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			if (markedTitle != null)
			{
				OneLineTitle(panel, markedTitle, titleName, title);
			}
			else
			{
				Ui.Text(panel, title, 32f, true);
			}
			if (text.Length > 0)
			{
				Ui.Text(panel, text, Ui.BodySize, false, "text");
			}
			foreach (string line in lines)
			{
				Ui.Text(panel, line, WorkbenchUi.NoteSize, false, "muted");
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), () => Cancel(app), ButtonKind.Plain, 170f);
			Ui.Button(buttons.transform, go, () => Confirm(app), GoKind, 200f);
		}

		/// <summary>A dialog's title on one line, a name in it (where marked has NameLine.Marker) shortened with "…" so the rest of the title stays whole in the panel's width, the whole title on hover when it was; returns the label.</summary>
		public static TMPro.TextMeshProUGUI OneLineTitle(RectTransform panel, string marked, string name, string whole)
		{
			TMPro.TextMeshProUGUI label = Ui.Text(panel, "", 32f, true);
			label.enableWordWrapping = false;
			label.overflowMode = TMPro.TextOverflowModes.Ellipsis;
			float width = panel.sizeDelta.x - 72f;
			label.text = NameLine.Fit(label, width, name, shown => (marked ?? "").Replace(NameLine.Marker, shown));
			Ui.Tooltip(label, () => label != null && label.text != whole ? whole : null);
			return label;
		}

		/// <summary>Doesn't: calls cancelled when given, else closes the dialog.</summary>
		public void Cancel(StudioApp app)
		{
			if (cancelled != null)
			{
				cancelled();
			}
			else
			{
				app?.CloseDialog();
			}
		}

		/// <summary>Does it: closes the dialog, then calls confirmed.</summary>
		public void Confirm(StudioApp app)
		{
			app?.CloseDialog();
			confirmed?.Invoke();
		}
	}
}
