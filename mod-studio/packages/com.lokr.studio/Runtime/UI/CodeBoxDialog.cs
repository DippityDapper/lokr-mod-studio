using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A code box opened full size (its Bigger button): the window's room under the bar, with Find above it (Ctrl+F in the box gives Find the keyboard; Enter or Next goes to the next place found, each place tinted, the one gone to selected), the box's text as typed and its marks (a JSON mistake, Advanced's problems on their lines), its own Undo and Redo, Format, Copy and Undo my changes; Apply takes the text (when it reads; the small box's Apply, so the screen's Undo can take it back), Cancel leaves it as it was.</summary>
	public sealed class CodeBoxDialog : StudioPage
	{
		/// <summary>The widest it gets, in canvas units.</summary>
		public const float Widest = 1500f;

		private readonly CodeBoxOptions given;

		private readonly string text;

		private readonly string original;

		private readonly string applied;

		private readonly IReadOnlyList<CodeMark> marks;

		private CodeBox box;

		private TMP_InputField find;

		private TextMeshProUGUI foundSaid;

		private StudioApp app;

		/// <summary>The dialog of a code box: its options, its text as typed, its marks.</summary>
		public CodeBoxDialog(CodeBox from) : this(from.Options, from.Text, from.Original, from.Applied, from.Given)
		{
		}

		/// <summary>A code box opened full size with no small box under it (the whole ability's JSON): its options (Apply takes the text), its text, what Undo my changes goes back to (null: the text), the text taken already (null: the text), its marks.</summary>
		public CodeBoxDialog(CodeBoxOptions options, string text, string original, string applied, IReadOnlyList<CodeMark> marks)
		{
			given = options ?? new CodeBoxOptions();
			this.text = CodeEdit.Spaced(text);
			this.original = original ?? this.text;
			this.applied = applied != null ? CodeEdit.Spaced(applied) : this.text;
			this.marks = marks ?? new CodeMark[0];
		}

		/// <summary>Its title: the box's, else As JSON's words.</summary>
		public override string Title => !string.IsNullOrEmpty(given.Title) ? given.Title : StudioText.Get("code_box.dialog.title");

		/// <summary>Its full-size box.</summary>
		public CodeBox Box => box;

		/// <summary>Its Find field.</summary>
		public TMP_InputField Find => find;

		/// <summary>Lays out its title, Find, the box at the window's height, and Cancel and Apply.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			RectTransform window = panel.parent as RectTransform;
			Vector2 room = window != null && window.rect.width > 1f ? window.rect.size : Ui.Reference;
			float width = Mathf.Min(room.x - 2f * DialogPlace.Margin - 24f, Widest);
			float top = StudioApp.BarHeight + LinkBar.StripHeight + DialogPlace.Margin;
			float height = room.y - top - DialogPlace.Margin;
			panel.sizeDelta = new Vector2(width, panel.sizeDelta.y);
			TextMeshProUGUI title = Ui.Text(panel, Title, 28f, true);
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			HorizontalLayoutGroup row = Ui.Row(panel, 8f, null, "Find");
			row.childAlignment = TextAnchor.MiddleLeft;
			find = AdvancedFields.Field(row.transform, "", StudioText.Get("code_box.dialog.find"), null, Search, 16f);
			LayoutElement findSize = find.GetComponent<LayoutElement>();
			findSize.flexibleWidth = 0f;
			findSize.preferredWidth = Mathf.Min(420f, width / 3f);
			DialogKeys.OwnReturn(find, () =>
			{
				Next(false);
				box?.Later(FocusFind);
			});
			AdvancedFields.Small(row.transform, StudioText.Get("code_box.dialog.previous"), () => Next(true), "text", 15f);
			AdvancedFields.Small(row.transform, StudioText.Get("code_box.dialog.next"), () => Next(false), "text", 15f);
			foundSaid = Ui.Text(row.transform, "", 15f, false, "muted", TextAlignmentOptions.MidlineLeft);
			foundSaid.enableWordWrapping = false;
			Ui.Size(foundSaid, flexibleWidth: 1f).minWidth = 0f;
			CodeBoxOptions options = new CodeBoxOptions
			{
				Language = given.Language,
				Text = text,
				Original = original,
				TextSize = given.TextSize + 1f,
				LineNumbers = true,
				Tools = true,
				Bigger = false,
				ReadOnly = given.ReadOnly,
				Hint = given.Hint,
				Height = Mathf.Max(220f, height - 300f),
				Check = given.Check,
				Complete = given.Complete,
				Hover = given.Hover
			};
			box = CodeBox.Make(panel, options);
			box.SetMarks(marks);
			box.Finding = FocusFind;
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f, null, "Buttons");
			buttons.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI hint = Ui.Text(buttons.transform, given.ReadOnly ? StudioText.Get("code_box.dialog.hint_read") : StudioText.Get("code_box.dialog.hint"), 15f, false, "muted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(hint, flexibleWidth: 1f).minWidth = 0f;
			if (given.ReadOnly || given.Apply == null)
			{
				Ui.Button(buttons.transform, StudioText.Get("common.close"), () => app?.CloseDialog(), ButtonKind.Primary, 170f);
				return;
			}
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), () => app?.CloseDialog(), ButtonKind.Plain, 170f);
			ThemedButton apply = Ui.Button(buttons.transform, StudioText.Get("code_box.dialog.apply"), Apply, ButtonKind.Primary, 170f);
			Ui.WhyDisabled(apply, () => StudioText.Sentence(StudioText.Get("code_box.dialog.why_broken")));
			box.Options.Typing = text => apply.interactable = box.Reads;
			apply.interactable = box.Reads;
		}

		/// <summary>Takes the text (it must read) through the small box's Apply and closes; why not is said under the box.</summary>
		public void Apply()
		{
			if (box == null || !box.Reads)
			{
				return;
			}
			string typed = box.Text;
			string why = typed == applied ? null : given.Apply?.Invoke(typed);
			if (why != null)
			{
				box.Say(why);
				return;
			}
			app?.CloseDialog();
		}

		/// <summary>Finds what is typed into Find, saying how many are found.</summary>
		private void Search(string wanted)
		{
			int count = box != null ? box.FindAll(wanted) : 0;
			Said(-1, count, wanted);
		}

		/// <summary>Goes to the next place found (back: the one before).</summary>
		public void Next(bool back)
		{
			if (box == null)
			{
				return;
			}
			if (box.Found.Count == 0 && find != null && !string.IsNullOrEmpty(find.text))
			{
				box.FindAll(find.text);
			}
			int at = box.FindNext(back);
			Said(at, box.Found.Count, find != null ? find.text : "");
		}

		/// <summary>Says how many places are found and which is gone to.</summary>
		private void Said(int at, int count, string wanted)
		{
			if (foundSaid == null)
			{
				return;
			}
			foundSaid.text = string.IsNullOrEmpty(wanted) ? "" : count == 0 ? StudioText.Get("code_box.dialog.found_none") : at >= 0 ? StudioText.Get("code_box.dialog.found_at", ("at", at + 1), ("count", count)) : StudioText.Plural("code_box.dialog.found", count);
		}

		/// <summary>Gives Find the keyboard (Ctrl+F in the box), what it holds selected.</summary>
		public void FocusFind()
		{
			if (find == null)
			{
				return;
			}
			find.Select();
			find.ActivateInputField();
			find.selectionStringAnchorPosition = 0;
			find.selectionStringFocusPosition = find.text.Length;
		}
	}
}
