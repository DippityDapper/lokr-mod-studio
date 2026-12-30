using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The scaler of the program's screen canvases (Ui.Canvas): each frame the canvas is scaled for the window's size as the UI size says (UiScale.Factor of UiScale.Setting: Auto by default), so a change of the setting or of the window shows on every canvas, the tooltip's, the tutorial's and the file picker's too; a world-space canvas (tests) keeps its own scale.</summary>
	[AddComponentMenu("")]
	public sealed class StudioScaler : CanvasScaler
	{
		private static readonly List<StudioScaler> live = new List<StudioScaler>();

		private Canvas canvas;

		/// <summary>Every scaler shown now.</summary>
		public static IReadOnlyList<StudioScaler> Live => live;

		protected override void OnEnable()
		{
			live.Add(this);
			base.OnEnable();
		}

		protected override void OnDisable()
		{
			live.Remove(this);
			base.OnDisable();
		}

		/// <summary>Scales the canvas for its window's size (UiScale.Window in its place when set) as the UI size says.</summary>
		protected override void HandleScaleWithScreenSize()
		{
			if (canvas == null)
			{
				canvas = GetComponent<Canvas>();
			}
			Vector2 window = UiScale.Window ?? (canvas != null ? canvas.renderingDisplaySize : UiScale.Screen);
			SetScaleFactor(UiScale.Factor(UiScale.Setting, window));
			SetReferencePixelsPerUnit(referencePixelsPerUnit);
		}

		/// <summary>Scales the canvas again now rather than on its next frame.</summary>
		public void Apply()
		{
			Handle();
		}

		/// <summary>Scales every canvas shown again now (after the UI size changed).</summary>
		public static void ApplyAll()
		{
			foreach (StudioScaler scaler in live.ToArray())
			{
				if (scaler != null)
				{
					scaler.Apply();
				}
			}
		}
	}
}
