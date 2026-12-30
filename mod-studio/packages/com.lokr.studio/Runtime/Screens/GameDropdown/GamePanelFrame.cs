using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The room the Game panel may take (stretched over the window under the strip, inside its margins): in every layout pass it sizes the panel in it to the panel's own preferred height, never taller than the room, and to Width, never wider, nor reaching into the column a tutorial's card stands in beside it (StudioApp.DialogClear); so the panel follows the window's size (and the capture's) as it is laid out.</summary>
	public sealed class GamePanelFrame : UIBehaviour, ILayoutGroup
	{
		/// <summary>The panel it sizes, its first child, anchored at its top left.</summary>
		public RectTransform Panel;

		/// <summary>The width the panel would take, in canvas units.</summary>
		public float Width = GamePanel.Width;

		private float clear;

		/// <summary>Gives the panel its width: Width, or the room's when that is narrower, short of a tutorial card's column at the window's right edge.</summary>
		public void SetLayoutHorizontal()
		{
			if (Panel == null)
			{
				return;
			}
			RectTransform room = (RectTransform)transform;
			float beside = Mathf.Max(0f, clear - Mathf.Max(0f, -room.offsetMax.x));
			Panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(Width, room.rect.width - beside));
		}

		/// <summary>Lays the panel out again when the column a tutorial's card stands in at the window's right edge comes or goes.</summary>
		private void Update()
		{
			StudioApp app = GetComponentInParent<StudioApp>();
			float now = app != null ? app.DialogClear : 0f;
			if (!Mathf.Approximately(now, clear))
			{
				clear = now;
				Again();
			}
		}

		/// <summary>Gives the panel its height: its own preferred height, or the room's when that is lower.</summary>
		public void SetLayoutVertical()
		{
			if (Panel == null)
			{
				return;
			}
			Panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Min(LayoutUtility.GetPreferredHeight(Panel), ((RectTransform)transform).rect.height));
		}

		/// <summary>Lays the panel out again (its contents changed size).</summary>
		public void Again()
		{
			if (isActiveAndEnabled)
			{
				LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
			}
		}

		/// <summary>The room changed size (the window, or a capture's picture): the panel laid out again.</summary>
		protected override void OnRectTransformDimensionsChange()
		{
			Again();
		}

		/// <summary>Laid out when it shows.</summary>
		protected override void OnEnable()
		{
			base.OnEnable();
			Again();
		}
	}
}
