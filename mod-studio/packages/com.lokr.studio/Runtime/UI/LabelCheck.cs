using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Finds buttons that lost their words: a theme button (ThemedButton) shown whose own text draws its letters past the edge of its face (more than Slack canvas units), or has words but draws none of them (squeezed out by Ellipsis or Truncate). Buttons hidden by a scrolling list's mask or a see-through group are left out. The captures log each one found (STUDIO_CAPTURE_LABEL).</summary>
	public static class LabelCheck
	{
		/// <summary>How far past its face's edge a button's letters may reach before it counts, in canvas units (a glyph's own overhang).</summary>
		public const float Slack = 3f;

		/// <summary>What is wrong with each button shown under root whose words are off its face, one line each (its words, where it is and how far off), in the order the hierarchy holds them.</summary>
		public static List<string> Find(Transform root)
		{
			List<string> found = new List<string>();
			if (root == null)
			{
				return found;
			}
			foreach (ThemedButton button in root.GetComponentsInChildren<ThemedButton>())
			{
				if (!button.gameObject.activeInHierarchy || !button.enabled || Hidden((RectTransform)button.transform))
				{
					continue;
				}
				RectTransform face = (RectTransform)button.transform;
				foreach (TMP_Text text in button.GetComponentsInChildren<TMP_Text>())
				{
					if (!text.gameObject.activeInHierarchy || !text.enabled || text.GetComponentInParent<ThemedButton>() != button || string.IsNullOrWhiteSpace(text.text))
					{
						continue;
					}
					string problem = Problem(face, text);
					if (problem != null)
					{
						found.Add("\"" + Words(text.text) + "\" (" + PathOf(face) + "): " + problem);
					}
				}
			}
			return found;
		}

		/// <summary>Find over every canvas shown (the program's window, its dialogs and pickers).</summary>
		public static List<string> Shown()
		{
			List<string> found = new List<string>();
			foreach (Canvas canvas in Object.FindObjectsOfType<Canvas>().Where(c => c.isRootCanvas && c.enabled && c.gameObject.activeInHierarchy).OrderBy(c => c.sortingOrder))
			{
				found.AddRange(Find(canvas.transform));
			}
			return found;
		}

		/// <summary>Why a text of a button's is off its face (letters past an edge by how much, or no letters drawn), or null when it sits on it.</summary>
		public static string Problem(RectTransform face, TMP_Text text)
		{
			text.ForceMeshUpdate();
			TMP_TextInfo info = text.textInfo;
			bool any = false;
			Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
			Vector2 max = new Vector2(float.MinValue, float.MinValue);
			for (int i = 0; i < info.characterCount && i < info.characterInfo.Length; i++)
			{
				TMP_CharacterInfo character = info.characterInfo[i];
				if (!character.isVisible)
				{
					continue;
				}
				any = true;
				min = Vector2.Min(min, Vector2.Min(character.bottomLeft, character.topRight));
				max = Vector2.Max(max, Vector2.Max(character.bottomLeft, character.topRight));
			}
			if (!any)
			{
				return "none of its words are drawn";
			}
			Rect inFace = InFace(face, text.rectTransform, min, max);
			Rect edge = face.rect;
			float left = edge.xMin - inFace.xMin;
			float right = inFace.xMax - edge.xMax;
			float below = edge.yMin - inFace.yMin;
			float above = inFace.yMax - edge.yMax;
			float most = Mathf.Max(Mathf.Max(left, right), Mathf.Max(below, above));
			if (most <= Slack)
			{
				return null;
			}
			List<string> sides = new List<string>();
			Side(sides, "left", left);
			Side(sides, "right", right);
			Side(sides, "bottom", below);
			Side(sides, "top", above);
			return "drawn past its face's edge (" + string.Join(", ", sides) + "; face " + Mathf.RoundToInt(edge.width) + "x" + Mathf.RoundToInt(edge.height) + ")";
		}

		/// <summary>A text's box (corners in its own space) in the face's space.</summary>
		private static Rect InFace(RectTransform face, RectTransform text, Vector2 min, Vector2 max)
		{
			Vector2 low = face.InverseTransformPoint(text.TransformPoint(min));
			Vector2 high = face.InverseTransformPoint(text.TransformPoint(max));
			return Rect.MinMaxRect(Mathf.Min(low.x, high.x), Mathf.Min(low.y, high.y), Mathf.Max(low.x, high.x), Mathf.Max(low.y, high.y));
		}

		/// <summary>Adds a side and how far past it, when past the slack.</summary>
		private static void Side(List<string> sides, string name, float by)
		{
			if (by > Slack)
			{
				sides.Add(name + " by " + Mathf.RoundToInt(by));
			}
		}

		/// <summary>Whether nothing of a rectangle can be seen: wholly outside a mask above it, or under a group drawn see-through.</summary>
		private static bool Hidden(RectTransform rect)
		{
			if (rect.GetComponentsInParent<CanvasGroup>().Any(g => g.enabled && g.alpha < 0.01f))
			{
				return true;
			}
			Rect shown = WorldRect(rect);
			foreach (RectMask2D mask in rect.GetComponentsInParent<RectMask2D>())
			{
				if (!mask.enabled || mask.transform == rect)
				{
					continue;
				}
				Rect window = WorldRect(mask.rectTransform);
				if (window.width <= 0f || window.height <= 0f || shown.xMax < window.xMin || shown.xMin > window.xMax || shown.yMax < window.yMin || shown.yMin > window.yMax)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>A rectangle's corners in world space as a rect.</summary>
		private static Rect WorldRect(RectTransform rect)
		{
			Vector3[] corners = new Vector3[4];
			rect.GetWorldCorners(corners);
			return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
		}

		/// <summary>A button's place in the hierarchy, from its canvas down.</summary>
		private static string PathOf(Transform transform)
		{
			StringBuilder path = new StringBuilder(transform.name);
			for (Transform at = transform.parent; at != null && at.GetComponent<Canvas>() == null; at = at.parent)
			{
				path.Insert(0, at.name + "/");
			}
			return path.ToString();
		}

		/// <summary>A text on one line, cut to its first 60 characters.</summary>
		private static string Words(string text)
		{
			string line = text.Replace('\n', ' ').Trim();
			return line.Length > 60 ? line.Substring(0, 60) + "…" : line;
		}
	}
}
