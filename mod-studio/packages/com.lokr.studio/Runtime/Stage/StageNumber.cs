using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A number or short word floating up from the top of an actor on the stage and fading, in the theme's heading font with a thick dark outline and a dark rim of its own round its letters (dark copies of the words just behind them, Rim: drawn whatever the font's material supports, so a green heal still reads over the green area tint, at any zoom), drawn in front of every unit and tile; one with no room to show apart from the words already over its unit waits hidden until there is (Waiting), as the game shows a unit's popups one after another; it takes itself away when done.</summary>
	public sealed class StageNumber : MonoBehaviour
	{
		/// <summary>How long it shows, in seconds.</summary>
		public const float Seconds = 1.2f;

		/// <summary>How far it rises while it shows, in units of the drawing's plane.</summary>
		public const float Rise = 0.3f;

		private TextMeshPro label;

		private readonly List<TextMeshPro> rim = new List<TextMeshPro>();

		private Vector3 from;

		private Vector3 start;

		private Color color;

		private float age;

		private StudioStage stage;

		/// <summary>The text it shows.</summary>
		public string Text => label.text;

		/// <summary>The actor it floats over (so a second one at once stacks above it), or null.</summary>
		public StageActor Over { get; set; }

		/// <summary>How long it has shown, in seconds.</summary>
		public float Age => age;

		/// <summary>Whether it waits, hidden and not yet ageing, for room to show apart from the words over its unit (StudioStage.Unstack found none inside the stage), trying its place again each frame.</summary>
		public bool Waiting { get; private set; }

		/// <summary>Whether it shows now: not waiting, and not yet done.</summary>
		public bool Showing => !Waiting && age < Seconds;

		/// <summary>The height of its line, in units of the drawing's plane.</summary>
		public float LineHeight { get; private set; }

		/// <summary>How tall its words are, in units of the drawing's plane (the height it was made with).</summary>
		public float Height { get; private set; }

		/// <summary>Where its words are drawn now on the drawing's plane (as wide as its text, from their bottom to their top).</summary>
		public Rect Area
		{
			get
			{
				Vector3 at = transform.position;
				float half = Width / 2f;
				return Rect.MinMaxRect(at.x - half, at.y - BottomBelow(Height), at.x + half, at.y + TopAbove(Height));
			}
		}

		/// <summary>How wide its text is drawn, in units of the drawing's plane.</summary>
		public float Width => label != null ? label.GetPreferredValues(label.text, 0f, 0f).x : 0f;

		/// <summary>Starts it higher by an amount (another word in its way), kept inside the stage.</summary>
		public void Lift(float by)
		{
			from.y += by;
			transform.position = Inside(from);
		}

		/// <summary>Hides it until there is room to show it apart from the others (its age kept at nought until then).</summary>
		public void Wait()
		{
			if (Waiting)
			{
				return;
			}
			Waiting = true;
			Show(false);
		}

		/// <summary>Puts it back where it was made, before any lift (a word that waited tries its first place again).</summary>
		public void Restart()
		{
			from = start;
			transform.position = Inside(from);
		}

		private void Show(bool shown)
		{
			foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
			{
				renderer.enabled = shown;
			}
		}

		/// <summary>A point moved so the whole text drawn there lies inside what the stage it floats on shows (its words shrunk to fit when wider than that), so no number or word is cut at the board's edges.</summary>
		private Vector3 Inside(Vector3 at)
		{
			if (stage == null)
			{
				stage = GetComponentInParent<StudioStage>();
			}
			Rect shown = stage != null ? stage.Framed : default;
			if (shown.width <= 0f || shown.height <= 0f || label == null)
			{
				return at;
			}
			float margin = shown.height * MarginShare;
			float room = shown.width - margin * 2f;
			float wide = label.GetPreferredValues(label.text, 0f, 0f).x;
			if (wide > room && wide > 0f)
			{
				label.fontSize *= room / wide;
				wide = room;
			}
			float tall = label.fontSize / 10f;
			float half = wide / 2f;
			at.x = Mathf.Clamp(at.x, shown.xMin + margin + half, shown.xMax - margin - half);
			float top = at.y - label.rectTransform.sizeDelta.y / 2f + tall * 1.05f;
			if (top > shown.yMax - margin)
			{
				at.y -= top - (shown.yMax - margin);
			}
			return at;
		}

		/// <summary>How far over its words' bottom the point a number of this height is made at lies (its words sit at the bottom of a box 1.4 heights tall round that point).</summary>
		public static float BottomBelow(float height)
		{
			return height * 0.7f;
		}

		/// <summary>How much of the stage's height a number keeps from its edges (Inside).</summary>
		public const float MarginShare = 0.02f;

		/// <summary>How high its words' top lies over the point a number of this height is made at (its words, as tall as its height, sit at the bottom of its box).</summary>
		public static float TopAbove(float height)
		{
			return height * 1.05f - BottomBelow(height);
		}

		/// <summary>How far a number's words start over what they must clear (a health bar's top), in units of the drawing's plane.</summary>
		public const float Clearance = 0.03f;

		/// <summary>The height to make a number of this height at so its words start clear over a line of the drawing's plane (a health bar's top: StageBar.Top).</summary>
		public static float ClearOf(float line, float height)
		{
			return line + Clearance + BottomBelow(height);
		}

		/// <summary>Makes one under a parent at a point of the drawing's plane, of this height.</summary>
		public static StageNumber Make(Transform parent, string text, Color color, Vector2 at, float height)
		{
			GameObject made = new GameObject("Stage number");
			made.transform.SetParent(parent, false);
			StageNumber number = made.AddComponent<StageNumber>();
			number.label = made.AddComponent<TextMeshPro>();
			StudioTheme theme = StudioTheme.Current;
			if (theme.Heading != null)
			{
				number.label.font = theme.Heading;
			}
			number.label.text = text;
			number.label.fontSize = height * 10f;
			number.label.alignment = TextAlignmentOptions.Bottom;
			number.label.enableWordWrapping = false;
			number.label.color = color;
			number.label.outlineWidth = 0.35f;
			number.label.outlineColor = new Color32(20, 16, 14, 255);
			number.label.rectTransform.sizeDelta = new Vector2(height * 8f, height * 1.4f);
			number.MakeRim(height);
			MeshRenderer renderer = made.GetComponent<MeshRenderer>();
			renderer.sortingOrder = short.MaxValue;
			number.LineHeight = height * 1.1f;
			number.Height = height;
			number.from = new Vector3(at.x, at.y, 0.5f);
			number.start = number.from;
			number.color = color;
			made.transform.position = number.Inside(number.from);
			number.FollowRim(1f);
			return number;
		}

		/// <summary>The colour of the rim round its letters.</summary>
		public static readonly Color RimColor = new Color(0.05f, 0.04f, 0.035f, 1f);

		/// <summary>How far the rim's copies sit from the words, as a share of its height.</summary>
		public const float RimWidth = 0.1f;

		/// <summary>The directions of the rim's copies (eight round the words, the lower ones a little further, as a shade falls).</summary>
		private static readonly Vector2[] RimSides = { new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1.3f), new Vector2(0.7f, 0.7f), new Vector2(-0.7f, 0.7f), new Vector2(0.75f, -1f), new Vector2(-0.75f, -1f) };

		/// <summary>The dark copies of its words round it (none when it has none yet).</summary>
		public int RimCopies => rim.Count;

		/// <summary>Makes the rim: dark copies of the words, each a little to one side, drawn just behind them.</summary>
		private void MakeRim(float height)
		{
			foreach (Vector2 side in RimSides)
			{
				GameObject made = new GameObject("Rim");
				made.transform.SetParent(transform, false);
				TextMeshPro copy = made.AddComponent<TextMeshPro>();
				copy.rectTransform.localPosition = new Vector3(side.x * height * RimWidth, side.y * height * RimWidth, 0.001f);
				copy.font = label.font;
				copy.text = label.text;
				copy.fontSize = label.fontSize;
				copy.alignment = label.alignment;
				copy.enableWordWrapping = false;
				copy.color = RimColor;
				copy.rectTransform.sizeDelta = label.rectTransform.sizeDelta;
				made.GetComponent<MeshRenderer>().sortingOrder = short.MaxValue - 1;
				rim.Add(copy);
			}
		}

		/// <summary>Keeps the rim's copies at the words' size, and as opaque together as the words are (each much less: the copies lie over each other), so the rim fades with the words rather than leaving them dark.</summary>
		private void FollowRim(float alpha)
		{
			Color color = RimColor;
			color.a = alpha >= 1f ? 1f : 1f - Mathf.Pow(1f - Mathf.Clamp01(alpha), 1f / Mathf.Max(1, rim.Count));
			foreach (TextMeshPro copy in rim)
			{
				if (!Mathf.Approximately(copy.fontSize, label.fontSize))
				{
					copy.fontSize = label.fontSize;
				}
				copy.rectTransform.sizeDelta = label.rectTransform.sizeDelta;
				copy.color = color;
			}
		}

		private void Update()
		{
			StudioFrames.Wake(0.5f);
			if (Waiting)
			{
				if (stage == null)
				{
					stage = GetComponentInParent<StudioStage>();
				}
				Restart();
				if (stage != null && !stage.Unstack(this))
				{
					return;
				}
				Waiting = false;
				Show(true);
			}
			age += Time.deltaTime;
			float t = Mathf.Clamp01(age / Seconds);
			transform.position = Inside(from + new Vector3(0f, Rise * (1f - (1f - t) * (1f - t)), 0f));
			Color now = color;
			now.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
			label.color = now;
			FollowRim(now.a);
			if (age >= Seconds)
			{
				Destroy(gameObject);
			}
		}
	}
}
