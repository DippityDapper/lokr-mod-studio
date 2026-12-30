using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Keeps a chip at least as wide as its label needs (the label's width now, plus the chip's padding), so a row short of room never squeezes its words past its edges; a chip whose words wrap (Wraps: in a column narrower than its words, a long translation) only as wide as its longest word needs.</summary>
	public sealed class AdvancedChipWidth : MonoBehaviour, ILayoutElement
	{
		/// <summary>The chip's label.</summary>
		public TextMeshProUGUI label;

		/// <summary>The chip's padding either side together.</summary>
		public float padding;

		/// <summary>Whether its label wraps onto more lines when the chip is given less than its words' width (its least width then its longest word's).</summary>
		public bool Wraps;

		private string measured;

		private float measuredSize = -1f;

		private float longestWord;

		/// <summary>The label's width with the padding (its longest word's, when it Wraps).</summary>
		public float minWidth => label == null ? -1f : Wraps ? LongestWord() + padding : label.preferredWidth + padding;

		/// <summary>The label's whole width with the padding.</summary>
		public float preferredWidth => label != null ? label.preferredWidth + padding : -1f;

		/// <summary>Makes a chip's words wrap when it is given less than their width, its least width its longest word's.</summary>
		public static void Wrap(ThemedButton chip)
		{
			AdvancedChipWidth width = chip != null ? chip.GetComponent<AdvancedChipWidth>() : null;
			if (width == null || width.label == null)
			{
				return;
			}
			width.Wraps = true;
			width.label.enableWordWrapping = true;
		}

		/// <summary>The width of the label's longest word, in canvas units.</summary>
		private float LongestWord()
		{
			if (measured != label.text || !Mathf.Approximately(measuredSize, label.fontSize))
			{
				measured = label.text;
				measuredSize = label.fontSize;
				longestWord = 0f;
				foreach (string word in (label.text ?? "").Split(' '))
				{
					if (word.Length > 0)
					{
						longestWord = Mathf.Max(longestWord, label.GetPreferredValues(word, 0f, 0f).x);
					}
				}
			}
			return longestWord;
		}

		/// <summary>Not given (left to the chip's other parts).</summary>
		public float flexibleWidth => -1f;

		/// <summary>Not given.</summary>
		public float minHeight => -1f;

		/// <summary>Not given.</summary>
		public float preferredHeight => -1f;

		/// <summary>Not given.</summary>
		public float flexibleHeight => -1f;

		/// <summary>Above the chip's layout group, so its widths win.</summary>
		public int layoutPriority => 2;

		/// <summary>Nothing to work out ahead.</summary>
		public void CalculateLayoutInputHorizontal()
		{
		}

		/// <summary>Nothing to work out ahead.</summary>
		public void CalculateLayoutInputVertical()
		{
		}
	}
}
