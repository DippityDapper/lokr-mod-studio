using TMPro;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A wrapping sentence with a name in it kept to at most some lines at its label's width: the words around the name always whole, only the name shortened with "…" (as little as it takes) when the sentence would need more lines; refitted when the label's width changes, the whole sentence on hover while the name is shortened (NameLine's one-line sentence, over several lines). Also keeps a short last word with the word before it (LastWords), so a heading never leaves one word alone on its last line.</summary>
	[RequireComponent(typeof(TextMeshProUGUI))]
	public sealed class NameLines : MonoBehaviour
	{
		/// <summary>The most lines the sentence takes.</summary>
		public int Lines = 2;

		private TextMeshProUGUI label;

		private string whole = "";

		private string name;

		private float fitWidth = -1f;

		/// <summary>The whole sentence, its name not shortened.</summary>
		public string Whole => whole;

		/// <summary>Keeps a label's sentence to at most this many lines, shortening the name in it; returns the component (its sentence set with Show).</summary>
		public static NameLines On(TextMeshProUGUI label, int lines)
		{
			NameLines fit = label.GetComponent<NameLines>() ?? label.gameObject.AddComponent<NameLines>();
			fit.label = label;
			fit.Lines = Mathf.Max(1, lines);
			label.enableWordWrapping = true;
			Ui.Tooltip(label, () => fit != null && fit.label != null && fit.label.text != fit.whole ? fit.whole : null);
			return fit;
		}

		/// <summary>Shows a sentence holding a name (null or not in it: the sentence as it is).</summary>
		public void Show(string sentence, string named)
		{
			whole = sentence ?? "";
			name = named;
			Fit();
		}

		/// <summary>A text with a name in it, the name shortened with "…" (the longest start of it that fits) so the text takes at most some lines of a width in a label's font and size and no word of the name is broken over two lines; the text itself when it fits already, when the width isn't known yet or when the name isn't in it.</summary>
		public static string FitLines(TMP_Text label, float width, int lines, string text, string name)
		{
			if (label == null || width <= 1f || string.IsNullOrEmpty(text) || string.IsNullOrEmpty(name) || name.Length < 2 || !text.Contains(name))
			{
				return text ?? "";
			}
			string tall = "Ag";
			for (int i = 1; i < lines; i++)
			{
				tall += "\nAg";
			}
			float most = label.GetPreferredValues(tall, width, 0f).y + 0.5f;
			if (label.GetPreferredValues(text, width, 0f).y <= most && !TextLines.WordWider(label, name, width))
			{
				return text;
			}
			string best = text.Replace(name, "…");
			int low = 1;
			int high = name.Length - 1;
			while (low <= high)
			{
				int keep = (low + high) / 2;
				string shortened = name.Substring(0, keep).TrimEnd() + "…";
				string tried = text.Replace(name, shortened);
				if (label.GetPreferredValues(tried, width, 0f).y <= most && !TextLines.WordWider(label, shortened, width))
				{
					best = tried;
					low = keep + 1;
				}
				else
				{
					high = keep - 1;
				}
			}
			return best;
		}

		/// <summary>A heading's last word kept with the one before it (the space between them made non-breaking) when it is short (four letters or fewer), so wrapping never leaves it alone on the last line ("How enemies / use it", not "How enemies use / it").</summary>
		public static string LastWords(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return text ?? "";
			}
			string trimmed = text.TrimEnd();
			int space = trimmed.LastIndexOf(' ');
			if (space <= 0 || trimmed.Length - space - 1 > 4 || trimmed.IndexOf(' ') == space && space < 3)
			{
				return text;
			}
			return trimmed.Substring(0, space) + "\u00a0" + trimmed.Substring(space + 1) + text.Substring(trimmed.Length);
		}

		private void Fit()
		{
			if (label == null)
			{
				label = GetComponent<TextMeshProUGUI>();
			}
			fitWidth = label.rectTransform.rect.width;
			label.text = FitLines(label, fitWidth, Lines, whole, name);
		}

		private void LateUpdate()
		{
			if (label != null && Mathf.Abs(label.rectTransform.rect.width - fitWidth) > 1f)
			{
				Fit();
			}
		}
	}
}
