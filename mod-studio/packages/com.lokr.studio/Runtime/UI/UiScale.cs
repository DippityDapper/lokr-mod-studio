using System;
using System.Linq;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>How large the program draws its canvases (the UI size, chosen in Settings and kept in StudioSettings.UiSize): Auto, the default, draws a window up to 1920x1080 as every canvas did before (Ui.Reference's canvas scaled to the window) and a bigger window a little larger, so it holds more; a fixed size (Sizes, a part of the 1920x1080 window's look) draws the same at any window big enough for it. No size ever leaves the canvas less room than Ui.Reference's, which the screens are laid out for.</summary>
	public static class UiScale
	{
		/// <summary>The canvas scale of a 1920x1080 window (its pixels over Ui.Reference's), which Auto keeps and the sizes are parts of (100%).</summary>
		public const float FullHd = 1.2f;

		/// <summary>The size setting of Auto.</summary>
		public const float Auto = 0f;

		/// <summary>The fixed sizes Settings offers besides Auto, as parts of the 1920x1080 window's look: 85% the smallest whose least text (13 canvas units) still reads at 13 pixels, 4/3 a 2560x1440 window's look before the UI size, 2 a 3840x2160 window's.</summary>
		public static readonly float[] Sizes = { 0.85f, 1f, 1.15f, 4f / 3f, 1.5f, 1.75f, 2f };

		/// <summary>How much a size may pass the window's own scale and still fit it (rounding).</summary>
		public const float Slack = 0.001f;

		/// <summary>A window size used in place of the screen's (tests), null for the screen's.</summary>
		public static Vector2? Window;

		/// <summary>The window's own scale: its pixels over Ui.Reference, width and height weighed alike, as every canvas was scaled before the UI size (ScaleWithScreenSize matching half way): 1 at 1600x900, 1.2 at 1920x1080, 1.6 at 2560x1440; 1 for a window of no size.</summary>
		public static float WindowFactor(Vector2 window)
		{
			if (window.x < 1f || window.y < 1f)
			{
				return 1f;
			}
			return Mathf.Sqrt(window.x / Ui.Reference.x * (window.y / Ui.Reference.y));
		}

		/// <summary>Auto's canvas scale at a window's own scale: the window's own up to a 1920x1080 window's (the screens' layouts are made for Ui.Reference's canvas, which smaller windows keep), past it FullHd times the square root of how much larger the window is (continuous at 1920x1080; 1.386 at 2560x1440, 115%; 1.697 at 3840x2160, 141%), so a bigger window draws a little larger and holds more.</summary>
		public static float AutoFactor(float window)
		{
			return window <= FullHd ? window : FullHd * Mathf.Sqrt(window / FullHd);
		}

		/// <summary>Whether a fixed size fits a window: drawn at it, the canvas keeps at least Ui.Reference's room (its scale no larger than the window's own). Auto always fits.</summary>
		public static bool Fits(float size, Vector2 window)
		{
			return size <= Auto || FullHd * size <= WindowFactor(window) + Slack;
		}

		/// <summary>The canvas scale of a size setting at a window: Auto's (AutoFactor), or a fixed size's (FullHd times it) when the window holds it, else the window's own, the largest that keeps Ui.Reference's room.</summary>
		public static float Factor(float size, Vector2 window)
		{
			float own = WindowFactor(window);
			return size <= Auto ? AutoFactor(own) : Mathf.Min(FullHd * size, own);
		}

		/// <summary>The smallest window of Ui.Reference's shape a fixed size fits, in pixels.</summary>
		public static Vector2Int LeastWindow(float size)
		{
			return new Vector2Int(Mathf.CeilToInt(Ui.Reference.x * FullHd * size - 0.5f), Mathf.CeilToInt(Ui.Reference.y * FullHd * size - 0.5f));
		}

		/// <summary>A canvas scale as a whole percentage of the 1920x1080 window's look (1.2 is 100).</summary>
		public static int Percent(float factor)
		{
			return Mathf.RoundToInt(factor / FullHd * 100f);
		}

		/// <summary>The size setting in use: StudioSettings.UiSize when it is one of Sizes (the nearest), else Auto.</summary>
		public static float Setting => Known(StudioSettings.UiSize);

		/// <summary>One of Sizes within a hundredth of a size, else Auto.</summary>
		public static float Known(float size)
		{
			float nearest = Sizes.OrderBy(s => Mathf.Abs(s - size)).First();
			return Mathf.Abs(nearest - size) <= 0.01f ? nearest : Auto;
		}

		/// <summary>The window's size in pixels: the screen's (Window in its place when set).</summary>
		public static Vector2 Screen => Window ?? new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height);

		/// <summary>The canvas scale in use now: the setting's at the window.</summary>
		public static float Current => Factor(Setting, Screen);

		/// <summary>The room a canvas of this size has past Ui.Reference along each way (none along a way it has less): what a window larger than 1920x1080 gives at Auto, or a smaller UI size. The screens keep their Ui.Reference layout and give this to what can use it (a stage, a list, a large dialog), so a 1920x1080 window looks as it always has.</summary>
		public static Vector2 Spare(Vector2 canvas)
		{
			return Vector2.Max(Vector2.zero, canvas - Ui.Reference);
		}

		/// <summary>Spare for the root canvas a piece is on (none when it is on no canvas).</summary>
		public static Vector2 Spare(Transform piece)
		{
			Canvas canvas = piece != null ? piece.GetComponentInParent<Canvas>() : null;
			Canvas root = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
			return root != null ? Spare(((RectTransform)root.transform).rect.size) : Vector2.zero;
		}

		/// <summary>Called after the UI size changed and every canvas was scaled again (Use).</summary>
		public static event Action Changed;

		/// <summary>Uses a size from now on (Auto or one of Sizes) and remembers it (StudioSettings.UiSize): every canvas is scaled again at once (StudioScaler.ApplyAll), Changed is raised, and the window is laid out again in it as after a change of language (StudioText.Changed), its page and dialog with it.</summary>
		public static void Use(float size)
		{
			StudioSettings.UiSize = Known(size);
			StudioScaler.ApplyAll();
			Changed?.Invoke();
			StudioText.Use(StudioText.Current.Code);
		}
	}
}
