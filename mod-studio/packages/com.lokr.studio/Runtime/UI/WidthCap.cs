using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>Keeps a rectangle over its parent's whole height but no wider than Most canvas units, centred in it: a page of lines to read (the mods, a mod's page) keeps a width its lines read well at in a large canvas (Auto past 1920x1080, a smaller UI size), the window's sides taking the rest; in a parent no wider than Most it covers it whole, as before. Looked at again on the frame after its size changes (a window made larger or smaller).</summary>
	public sealed class WidthCap : UIBehaviour
	{
		/// <summary>The widest it gets, in canvas units.</summary>
		public float Most;

		private bool stale;

		/// <summary>A rectangle under a parent covering it, no wider than most (centred), fitted now; returns it.</summary>
		public static RectTransform Make(RectTransform parent, float most, string name)
		{
			RectTransform rect = Ui.Stretch(Ui.Node(name, parent));
			WidthCap cap = rect.gameObject.AddComponent<WidthCap>();
			cap.Most = most;
			cap.Fit();
			return rect;
		}

		/// <summary>Fits it to its parent's width now.</summary>
		public void Fit()
		{
			RectTransform rect = (RectTransform)transform;
			RectTransform parent = rect.parent as RectTransform;
			if (parent == null || Most <= 0f)
			{
				return;
			}
			float side = Mathf.Max(0f, (parent.rect.width - Most) / 2f);
			if (Mathf.Abs(rect.offsetMin.x - side) > 0.5f || Mathf.Abs(rect.offsetMax.x + side) > 0.5f)
			{
				rect.offsetMin = new Vector2(side, rect.offsetMin.y);
				rect.offsetMax = new Vector2(-side, rect.offsetMax.y);
			}
		}

		/// <summary>Its size changed (its parent's did, during a layout pass): fitted again on the next frame.</summary>
		protected override void OnRectTransformDimensionsChange()
		{
			stale = true;
		}

		private void LateUpdate()
		{
			if (!stale)
			{
				return;
			}
			stale = false;
			Fit();
		}
	}
}
