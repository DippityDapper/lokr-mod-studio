using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Keeps a text whole in a layout short of room: its least height is all its lines at its width, so a column too short for everything squeezes what can scroll or shrink instead of drawing the text's lines over what follows it.</summary>
	[RequireComponent(typeof(TextMeshProUGUI))]
	public sealed class WholeText : UIBehaviour, ILayoutElement
	{
		private TextMeshProUGUI label;

		/// <summary>Keeps a label whole; returns the component.</summary>
		public static WholeText On(TextMeshProUGUI label)
		{
			WholeText whole = label.GetComponent<WholeText>() ?? label.gameObject.AddComponent<WholeText>();
			whole.label = label;
			return whole;
		}

		/// <summary>The smallest width: left to the label.</summary>
		public float minWidth => -1f;

		/// <summary>The preferred width: left to the label.</summary>
		public float preferredWidth => -1f;

		/// <summary>The flexible width: left to the label.</summary>
		public float flexibleWidth => -1f;

		/// <summary>The smallest height: all its lines at its width.</summary>
		public float minHeight
		{
			get
			{
				if (label == null)
				{
					label = GetComponent<TextMeshProUGUI>();
				}
				float width = ((RectTransform)transform).rect.width;
				return label == null || width <= 1f ? -1f : label.GetPreferredValues(label.text ?? "", width, 0f).y;
			}
		}

		/// <summary>The preferred height: left to the label.</summary>
		public float preferredHeight => -1f;

		/// <summary>The flexible height: left to the label.</summary>
		public float flexibleHeight => -1f;

		/// <summary>Above the label's own.</summary>
		public int layoutPriority => 2;

		/// <summary>Nothing to work out across.</summary>
		public void CalculateLayoutInputHorizontal()
		{
		}

		/// <summary>Nothing to work out ahead.</summary>
		public void CalculateLayoutInputVertical()
		{
		}
	}
}
