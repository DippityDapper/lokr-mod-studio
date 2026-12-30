using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Keeps a wrapping text to at most a number of lines: it asks a layout for its text's height up to that many lines, and TMP ends what doesn't fit with "…" on the last line shown (TMP's own maxVisibleLines hides the lines past it without a "…" and still asks for their room). For a name (Name), a word longer than the line puts it on one line cut with "…" rather than breaking the word in the middle. The whole text stays in the label's text, for the tooltip shown over a text cut short.</summary>
	public sealed class TextLines : UIBehaviour, ILayoutElement
	{
		/// <summary>The most lines shown.</summary>
		public int lines = 2;

		/// <summary>Whether a word wider than the line puts the text on one line cut with "…" (a name; Name); off, such a word is broken over lines like the rest of a sentence.</summary>
		public bool oneLineForLongWord;

		private TMP_Text label;

		private float measuredSize = -1f;

		private TMP_FontAsset measuredFont;

		private int measuredLines;

		private float measuredHeight;

		private string fitText;

		private float fitWidth = -1f;

		/// <summary>Keeps a text to at most this many lines (wrapping, ending in "…" past them); returns its keeper.</summary>
		public static TextLines Cap(TMP_Text label, int lines)
		{
			return Keep(label, lines, false);
		}

		/// <summary>Keeps a name to at most this many lines as Cap does, except that a word of it wider than the line puts it on one line ending in "…" (Fit, each frame) instead of breaking the word; returns its keeper.</summary>
		public static TextLines Name(TMP_Text label, int lines)
		{
			return Keep(label, lines, true);
		}

		private static TextLines Keep(TMP_Text label, int lines, bool name)
		{
			label.enableWordWrapping = true;
			label.overflowMode = TextOverflowModes.Ellipsis;
			label.maxVisibleLines = 99999;
			TextLines cap = label.GetComponent<TextLines>();
			if (cap == null)
			{
				cap = label.gameObject.AddComponent<TextLines>();
			}
			cap.lines = Mathf.Max(1, lines);
			cap.label = label;
			cap.oneLineForLongWord = name;
			cap.fitText = null;
			LayoutRebuilder.MarkLayoutForRebuild((RectTransform)label.transform);
			return cap;
		}

		private TMP_Text Label => label != null ? label : label = GetComponent<TMP_Text>();

		/// <summary>The height of the most lines in the text's font and size, in canvas units.</summary>
		public float Most
		{
			get
			{
				TMP_Text text = Label;
				if (text == null)
				{
					return 0f;
				}
				if (!Mathf.Approximately(measuredSize, text.fontSize) || measuredFont != text.font || measuredLines != lines)
				{
					measuredSize = text.fontSize;
					measuredFont = text.font;
					measuredLines = lines;
					string sample = "Ag";
					for (int i = 1; i < lines; i++)
					{
						sample += "\nAg";
					}
					measuredHeight = text.GetPreferredValues(sample, 10000f, 0f).y + 1f;
				}
				return measuredHeight;
			}
		}

		/// <summary>Whether the text needs more lines than it shows (it ends in "…").</summary>
		public bool Cut => Label != null && Label.preferredHeight > Most;

		/// <summary>The smallest width: left to the text.</summary>
		public float minWidth => -1f;

		/// <summary>The preferred width: left to the text.</summary>
		public float preferredWidth => -1f;

		/// <summary>The flexible width: left to the text.</summary>
		public float flexibleWidth => -1f;

		/// <summary>The smallest height: left to the text.</summary>
		public float minHeight => -1f;

		/// <summary>The text's height at its width now, up to the most lines (one line while a name is kept on one: Fit).</summary>
		public float preferredHeight
		{
			get
			{
				TMP_Text text = Label;
				if (text == null)
				{
					return -1f;
				}
				return oneLineForLongWord && !text.enableWordWrapping ? text.GetPreferredValues("Ag", 10000f, 0f).y : Mathf.Min(text.preferredHeight, Most);
			}
		}

		/// <summary>The flexible height: left to the text.</summary>
		public float flexibleHeight => -1f;

		/// <summary>Above the text's own (and, for a name, above a plain LayoutElement's).</summary>
		public int layoutPriority => oneLineForLongWord ? 2 : 1;

		/// <summary>Nothing to work out: the text works its sizes out itself.</summary>
		public void CalculateLayoutInputHorizontal()
		{
		}

		/// <summary>Nothing to work out: the text works its sizes out itself.</summary>
		public void CalculateLayoutInputVertical()
		{
		}

		/// <summary>Whether a word of a text is wider than a line of this width in a label's font and size.</summary>
		public static bool WordWider(TMP_Text label, string text, float width)
		{
			if (label == null || string.IsNullOrEmpty(text) || width <= 0f)
			{
				return false;
			}
			foreach (string word in text.Split(' ', '\n', '\t'))
			{
				if (word.Length > 0 && label.GetPreferredValues(word, 0f, 0f).x > width + 0.5f)
				{
					return true;
				}
			}
			return false;
		}

		private void LateUpdate()
		{
			Fit();
		}

		/// <summary>For a name: puts it on one line when a word of it is wider than its line (else wrapping), for its text and width now, after the layout and outside it (each frame); changing that lays it out again. Nothing for a sentence.</summary>
		public void Fit()
		{
			TMP_Text text = Label;
			if (!oneLineForLongWord || text == null)
			{
				return;
			}
			float width = ((RectTransform)transform).rect.width;
			string now = text.text ?? "";
			if (width <= 1f || now == fitText && Mathf.Abs(width - fitWidth) < 0.5f)
			{
				return;
			}
			fitText = now;
			fitWidth = width;
			bool wrap = !WordWider(text, now, width);
			if (text.enableWordWrapping != wrap)
			{
				text.enableWordWrapping = wrap;
				LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
			}
		}

		/// <summary>Asks for the layout again.</summary>
		protected override void OnEnable()
		{
			base.OnEnable();
			if (IsActive())
			{
				LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
			}
		}
	}
}
