using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The workbench's own small pieces, built from the theme like Ui's: compact buttons (steppers, chips), sections that fold to their heading's line, stat bars with markers, and a pulse that flashes a piece when what it shows changes.</summary>
	public static class WorkbenchUi
	{
		/// <summary>The text size of the workbench's rows.</summary>
		public const float RowSize = 20f;

		/// <summary>The text size of its notes.</summary>
		public const float NoteSize = 19f;

		/// <summary>A checkbox of the theme's pictures with its words beside it (the row clicked turns it), calling changed with the new state; the row's button.</summary>
		public static Button Check(Transform parent, string label, bool on, Action<bool> changed, string name)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, name);
			Image box = Ui.Image(row.transform, on ? "check_on" : "check_off", null, "Check");
			Ui.Size(box, 26f, 26f).minWidth = 26f;
			TextMeshProUGUI text = Ui.Text(row.transform, label, NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(text, flexibleWidth: 1f).minWidth = 0f;
			bool state = on;
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			button.targetGraphic = catcher;
			button.onClick.AddListener(() =>
			{
				state = !state;
				box.sprite = StudioTheme.Current.SpriteOf(state ? "check_on" : "check_off");
				StudioSound.Play("switch");
				changed(state);
			});
			return button;
		}

		/// <summary>A compact button: as tall as height, as wide as its label needs (at least width), its label a little smaller than Ui's.</summary>
		public static ThemedButton Small(Transform parent, string text, Action click, ButtonKind kind = ButtonKind.Plain, float width = 44f, float height = 44f)
		{
			ThemedButton button = Ui.Button(parent, text, click, kind, width);
			button.label.fontSize = 19f;
			Ui.Stretch(button.label.rectTransform, 10f, 3f, 10f, 5f);
			button.label.rectTransform.anchoredPosition = new Vector2(0f, button.raise);
			float wide = Mathf.Max(width, button.label.preferredWidth + 26f);
			LayoutElement size = Ui.Size(button, wide, height);
			size.minWidth = wide;
			size.minHeight = height;
			return button;
		}

		/// <summary>A panel (the theme's panel) laying its children out top to bottom.</summary>
		public static VerticalLayoutGroup Panel(Transform parent, RectOffset padding = null, float spacing = 10f, string name = "Panel")
		{
			Image back = Ui.Image(parent, "panel", null, name);
			VerticalLayoutGroup column = back.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = padding ?? Ui.Pad(18, 18, 14, 18);
			column.spacing = spacing;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			return column;
		}

		/// <summary>The most lines a section's heading takes (a longer one shrinks toward HeadingLeast first, HeadingFit, and only then ends in "…", whole on hover).</summary>
		public const int HeadingLines = 3;

		/// <summary>The size a section's heading shrinks to, from 22, to read whole on its HeadingLines in a narrow column (a longer language's "Body and animations" beside Hide).</summary>
		public const float HeadingLeast = 15f;

		/// <summary>A section's heading line: its title (wrapping when long, on at most HeadingLines), a summary beside it while folded or an aside while open (either may be null), and Hide or Show calling toggle (null: no button); returns the line.</summary>
		public static HorizontalLayoutGroup Heading(Transform parent, string title, string summary, bool folded, Action toggle, string aside = null)
		{
			HorizontalLayoutGroup line = Ui.Row(parent, 10f, null, "Heading");
			TextMeshProUGUI name = Ui.Text(line.transform, title, 22f, true, "text", TextAlignmentOptions.MidlineLeft);
			TextLines.Cap(name, HeadingLines);
			string extra = folded ? summary : aside;
			if (!string.IsNullOrEmpty(extra) && name.preferredWidth > 180f)
			{
				extra = null;
			}
			if (!string.IsNullOrEmpty(extra))
			{
				name.enableWordWrapping = false;
				Ui.Size(name).minWidth = Mathf.Min(name.preferredWidth, 200f);
				TextMeshProUGUI said = Ui.Text(line.transform, extra, NoteSize, folded ? false : true, folded ? "muted" : "accent", folded ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight);
				said.enableWordWrapping = false;
				said.overflowMode = TextOverflowModes.Ellipsis;
				Ui.Size(said, flexibleWidth: 1f);
			}
			else
			{
				Ui.Size(name, flexibleWidth: 1f);
				line.gameObject.AddComponent<HeadingFit>().Title = name;
			}
			if (toggle != null)
			{
				Small(line.transform, folded ? StudioText.Get("workbench.show") : StudioText.Get("workbench.hide"), toggle, ButtonKind.Plain, 64f, 36f);
			}
			return line;
		}

		/// <summary>A folded side panel's column's width, in canvas units: a narrow strip, so the stage beside it gets the rest.</summary>
		public const float FoldedWidth = 52f;

		/// <summary>The size a folded strip's words shrink to along a short column (a longer language) before they end in "…".</summary>
		public const float StripLeast = 14f;

		/// <summary>A folded side panel: a narrow strip over its whole column, one button reading down it (Show and the section's title, shrinking to StripLeast to stay whole) that opens it again, what the section holds (a few lines) in its tooltip; returns it.</summary>
		public static ThemedButton FoldedStrip(RectTransform column, string title, IEnumerable<string> lines, Action toggle)
		{
			string text = StudioText.Get("workbench.folded.strip", ("show", StudioText.Get("workbench.show")), ("section", title));
			ThemedButton strip = Ui.Button(column, text, toggle, ButtonKind.Plain, FoldedWidth);
			strip.name = "Folded strip";
			Ui.Stretch((RectTransform)strip.transform);
			strip.GetComponent<LayoutElement>().ignoreLayout = true;
			strip.label.fontSize = RowSize;
			strip.label.enableAutoSizing = true;
			strip.label.fontSizeMax = RowSize;
			strip.label.fontSizeMin = StripLeast;
			strip.label.alignment = TextAlignmentOptions.MidlineLeft;
			strip.label.overflowMode = TextOverflowModes.Ellipsis;
			strip.gameObject.AddComponent<TurnedLabel>().Label = strip.label;
			string holds = string.Join("\n", new[] { title }.Concat((lines ?? Enumerable.Empty<string>()).Where(l => !string.IsNullOrEmpty(l))));
			Ui.Tooltip(strip, holds);
			return strip;
		}

		/// <summary>Whether this part of a column is the page's Back ("page.back"), kept when the column folds (FoldBack).</summary>
		public static bool IsBack(Transform part)
		{
			RectTransform back = UiAnchors.Part("page.back");
			return back != null && part == back;
		}

		/// <summary>The page's Back at the top of a column folded to its strip, or opened again: kept above the strip while folded, as the workbench's back arrow (the strip starting under it), its own words again when open.</summary>
		public static void FoldBack(RectTransform column, ThemedButton strip, bool folded)
		{
			RectTransform back = UiAnchors.Part("page.back");
			if (column == null || back == null || back.parent != column)
			{
				return;
			}
			back.gameObject.SetActive(true);
			ThemedButton button = back.GetComponent<ThemedButton>();
			Transform arrow = back.Find("Arrow");
			if (folded && arrow == null)
			{
				Image image = Ui.Image(back, "arrow_left", StudioTheme.Current.ColorOf("text"), "Arrow");
				image.raycastTarget = false;
				image.preserveAspect = true;
				Ui.Stretch(image.rectTransform, 13f, 12f, 13f, 14f);
				arrow = image.transform;
			}
			if (arrow != null)
			{
				arrow.gameObject.SetActive(folded);
			}
			if (button != null && button.label != null)
			{
				button.label.enabled = !folded;
				LayoutElement size = back.GetComponent<LayoutElement>();
				if (size != null)
				{
					float wide = folded ? FoldedWidth : Mathf.Max(Ui.ButtonMinWidth, button.label.preferredWidth + 56f);
					size.preferredWidth = size.minWidth = wide;
				}
			}
			if (strip != null)
			{
				VerticalLayoutGroup group = column.GetComponent<VerticalLayoutGroup>();
				float top = folded ? LayoutUtility.GetPreferredHeight(back) + (group != null ? group.spacing + group.padding.top : 0f) : 0f;
				RectTransform rect = (RectTransform)strip.transform;
				rect.offsetMax = new Vector2(rect.offsetMax.x, -top);
			}
		}

		/// <summary>A stat's bar: a track, filled to value of most, with a marker for each of these values (and its colour); returns the fill.</summary>
		public static Image Bar(Transform parent, double value, double most, IEnumerable<(double? at, string color)> markers)
		{
			RectTransform track = Ui.Node("Bar", parent);
			Ui.Size(track, height: 14f, flexibleWidth: 1f);
			Image back = Ui.Fill(track, "text", 0.12f, "Track");
			Ui.Stretch(back.rectTransform, 0f, 3f, 0f, 3f);
			Image fill = Ui.Fill(track, "accent", 1f, "Fill");
			RectTransform fillRect = fill.rectTransform;
			fillRect.anchorMin = new Vector2(0f, 0f);
			fillRect.anchorMax = new Vector2(Mathf.Clamp01((float)(value / Math.Max(most, 0.0001))), 1f);
			fillRect.offsetMin = new Vector2(0f, 3f);
			fillRect.offsetMax = new Vector2(0f, -3f);
			foreach ((double? at, string color) in markers)
			{
				if (!at.HasValue)
				{
					continue;
				}
				Image mark = Ui.Fill(track, color, 1f, "Marker");
				RectTransform rect = mark.rectTransform;
				float x = Mathf.Clamp01((float)(at.Value / Math.Max(most, 0.0001)));
				rect.anchorMin = new Vector2(x, 0f);
				rect.anchorMax = new Vector2(x, 1f);
				rect.pivot = new Vector2(0.5f, 0.5f);
				rect.sizeDelta = new Vector2(4f, 4f);
				rect.anchoredPosition = Vector2.zero;
			}
			return fill;
		}

		/// <summary>A small square of a theme colour with a word after it (ending in "…" past 150 units), for a legend.</summary>
		public static void Key(Transform parent, string color, string text)
		{
			HorizontalLayoutGroup key = Ui.Row(parent, 6f, null, "Key");
			Image swatch = Ui.Fill(key.transform, color, 1f, "Swatch");
			Ui.Size(swatch, 12f, 12f).minWidth = 12f;
			TextMeshProUGUI word = Ui.Text(key.transform, text, NoteSize, false, "muted", TextAlignmentOptions.MidlineLeft);
			word.enableWordWrapping = false;
			Ui.Size(word).minWidth = Mathf.Min(word.preferredWidth, 150f);
			word.overflowMode = TextOverflowModes.Ellipsis;
		}

		/// <summary>A name as a label shows it inside a width: whole when it fits, else shortened in its middle with "…" (its start and end kept) and never broken across lines, so the words around it keep their place in a sentence; a shortened one makes the label's tooltip its text with the whole name (each name shortened in one label put back).</summary>
		public static string ShortName(TMP_Text label, string name, float width)
		{
			if (string.IsNullOrEmpty(name) || label == null || width <= 0f || label.GetPreferredValues(name).x <= width)
			{
				return name ?? "";
			}
			string shown = name;
			for (int keep = name.Length - 1; keep > 1; keep--)
			{
				int front = (keep + 1) / 2;
				shown = name.Substring(0, front).TrimEnd() + "…" + name.Substring(name.Length - (keep - front)).TrimStart();
				if (label.GetPreferredValues(shown).x <= width)
				{
					break;
				}
			}
			string marked = Nobr(label, shown);
			ShortNames.Of(label).Note(marked, name);
			return marked;
		}

		/// <summary>A name shortened in its middle to at most some letters (its start and end kept, "…" between), for a sentence laid out where no label measures it.</summary>
		public static string ShortText(string name, int most)
		{
			if (string.IsNullOrEmpty(name) || most < 5 || name.Length <= most)
			{
				return name ?? "";
			}
			int front = (most - 1) / 2;
			int back = most - 1 - front;
			return name.Substring(0, front).TrimEnd() + "…" + name.Substring(name.Length - back).TrimStart();
		}

		private static string Nobr(TMP_Text label, string text)
		{
			return label != null && label.richText && text.Length > 0 ? "<nobr>" + text + "</nobr>" : text;
		}

		/// <summary>Keeps a button inside a width: when its label is wider than the width allows, the button takes the width and its label wraps onto more lines, the button growing taller to hold them (a long translation in a narrow column).</summary>
		public static void WrapWithin(ThemedButton button, float width)
		{
			if (button == null || button.label == null)
			{
				return;
			}
			LayoutElement size = button.GetComponent<LayoutElement>();
			RectTransform label = button.label.rectTransform;
			float sides = label.offsetMin.x - label.offsetMax.x;
			float ends = label.offsetMin.y - label.offsetMax.y;
			if (size == null || size.preferredWidth <= width)
			{
				return;
			}
			button.label.enableWordWrapping = true;
			size.preferredWidth = width;
			size.minWidth = Mathf.Min(size.minWidth, width);
			float tall = button.label.GetPreferredValues(button.label.text, width - sides, 0f).y + ends + 10f;
			size.preferredHeight = Mathf.Max(size.preferredHeight, tall);
			size.minHeight = Mathf.Max(size.minHeight, tall);
		}

		/// <summary>Lets every button of a row give way when the row is short of room (a long translation): each keeps the width its label needs while the row has it, and is squeezed no narrower than least, its label then ending in "…" (YieldingRow keeps this as the buttons are relabelled).</summary>
		public static YieldingRow Yielding(Transform row, float least)
		{
			YieldingRow yielding = row.GetComponent<YieldingRow>() ?? row.gameObject.AddComponent<YieldingRow>();
			yielding.Least = least;
			yielding.Apply();
			return yielding;
		}

		/// <summary>Flashes a piece in the theme's accent colour, fading back to its own over a moment.</summary>
		public static void Pulse(Graphic graphic, string color = "accent")
		{
			if (graphic == null)
			{
				return;
			}
			WorkbenchPulse pulse = graphic.GetComponent<WorkbenchPulse>() ?? graphic.gameObject.AddComponent<WorkbenchPulse>();
			pulse.Begin(StudioTheme.Current.ColorOf(color));
		}
	}

	/// <summary>Hides a one-line label while its row leaves it too little room to say anything (a heading squeezed by its row's buttons in a long translation, where a bare "…" read as broken): shown while it fits whole or has at least Least, its room kept either way so nothing beside it moves.</summary>
	public sealed class HideWhenNarrow : UnityEngine.EventSystems.UIBehaviour
	{
		/// <summary>The least width a label cut short is still shown at, in canvas units.</summary>
		public float Least = 120f;

		/// <summary>Hides a label while it is narrower than least (and cut short); returns the keeper.</summary>
		public static HideWhenNarrow On(TMP_Text label, float least)
		{
			HideWhenNarrow keeper = label.GetComponent<HideWhenNarrow>();
			if (keeper == null)
			{
				keeper = label.gameObject.AddComponent<HideWhenNarrow>();
			}
			keeper.Least = least;
			keeper.Apply();
			return keeper;
		}

		protected override void OnEnable()
		{
			base.OnEnable();
			Apply();
		}

		protected override void OnRectTransformDimensionsChange()
		{
			Apply();
		}

		/// <summary>Shows or hides the label for its width now.</summary>
		public void Apply()
		{
			TMP_Text label = GetComponent<TMP_Text>();
			if (label == null)
			{
				return;
			}
			float width = ((RectTransform)transform).rect.width;
			bool shown = width >= Mathf.Min(HeadingWrap.TitleWidth(label), Least) - 0.5f;
			if (label.enabled != shown)
			{
				label.enabled = shown;
			}
		}
	}

	/// <summary>Keeps a button's label turned to read down the button (a folded side panel's strip), as long as the button is tall and as wide as it is.</summary>
	public sealed class TurnedLabel : UnityEngine.EventSystems.UIBehaviour
	{
		/// <summary>The label turned.</summary>
		public TMP_Text Label;

		/// <summary>The room kept at the label's ends and sides, in canvas units.</summary>
		public const float Pad = 14f;

		protected override void OnEnable()
		{
			base.OnEnable();
			Turn();
		}

		protected override void OnRectTransformDimensionsChange()
		{
			Turn();
		}

		/// <summary>Turns the label again when it isn't as its strip asks (it was given after the strip was laid out, its size changed meanwhile).</summary>
		private void LateUpdate()
		{
			if (Label == null)
			{
				return;
			}
			RectTransform rect = (RectTransform)transform;
			Vector2 size = new Vector2(Mathf.Max(0f, rect.rect.height - 2f * Pad), Mathf.Max(0f, rect.rect.width - 8f));
			if (Label.rectTransform.sizeDelta != size || Label.rectTransform.localRotation != Quaternion.Euler(0f, 0f, -90f))
			{
				Turn();
			}
		}

		private void Turn()
		{
			if (Label == null)
			{
				return;
			}
			RectTransform rect = (RectTransform)transform;
			RectTransform label = Label.rectTransform;
			label.anchorMin = new Vector2(0.5f, 0.5f);
			label.anchorMax = new Vector2(0.5f, 0.5f);
			label.pivot = new Vector2(0.5f, 0.5f);
			label.localRotation = Quaternion.Euler(0f, 0f, -90f);
			label.sizeDelta = new Vector2(Mathf.Max(0f, rect.rect.height - 2f * Pad), Mathf.Max(0f, rect.rect.width - 8f));
		}
	}

	/// <summary>Keeps a section heading's title whole on its HeadingLines: shrinks it from its size toward WorkbenchUi.HeadingLeast while it needs more lines, or a word of it is wider than its room, the room measured as its row's width less the row's other pieces, so its size never feeds back into the room it is measured for.</summary>
	public sealed class HeadingFit : UnityEngine.EventSystems.UIBehaviour
	{
		/// <summary>The heading's title.</summary>
		public TMP_Text Title;

		private float most = -1f;

		private float fittedFor = -1f;

		protected override void OnRectTransformDimensionsChange()
		{
			Fit();
		}

		/// <summary>Sizes the title for the room its row leaves it now (once per width).</summary>
		public void Fit()
		{
			RectTransform row = (RectTransform)transform;
			HorizontalLayoutGroup group = GetComponent<HorizontalLayoutGroup>();
			float width = row.rect.width;
			if (Title == null || group == null || width < 1f || Mathf.Abs(width - fittedFor) < 0.5f)
			{
				return;
			}
			fittedFor = width;
			if (most < 0f)
			{
				most = Title.fontSize;
			}
			float room = width - group.padding.horizontal;
			int shown = 0;
			foreach (RectTransform child in row)
			{
				if (!child.gameObject.activeSelf)
				{
					continue;
				}
				shown++;
				if (child != Title.rectTransform)
				{
					room -= LayoutUtility.GetPreferredWidth(child);
				}
			}
			room -= group.spacing * Mathf.Max(0, shown - 1);
			float size = most;
			while (size > WorkbenchUi.HeadingLeast && !Fits(size, room))
			{
				size -= 1f;
			}
			if (!Mathf.Approximately(Title.fontSize, size))
			{
				Title.fontSize = size;
				LayoutRebuilder.MarkLayoutForRebuild(row);
			}
		}

		/// <summary>Whether the title reads whole at a size in a width: on HeadingLines lines, no word wider than the width.</summary>
		private bool Fits(float size, float room)
		{
			Title.fontSize = size;
			string text = Title.text ?? "";
			if (text.Split(' ').Any(word => word.Length > 0 && Title.GetPreferredValues(word).x > room))
			{
				return false;
			}
			string sample = "Ag";
			for (int i = 1; i < WorkbenchUi.HeadingLines; i++)
			{
				sample += "\nAg";
			}
			return Title.GetPreferredValues(text, room, 0f).y <= Title.GetPreferredValues(sample, 10000f, 0f).y + 1f;
		}
	}

	/// <summary>A one-line label saying a sentence with a name in it, the name shortened in its middle (WorkbenchUi.ShortName) to whatever width the label has as laid out, so the sentence's own words ("is saved") always show; said again when the label's width or its words change.</summary>
	public sealed class NameInSentence : MonoBehaviour
	{
		private TMP_Text label;

		private Func<string, string> sentence;

		private string whole;

		private float laidFor = -1f;

		/// <summary>Says a sentence (made from the name as shown) in a label, the name shortened to fit the label's width.</summary>
		public static void Say(TMP_Text label, Func<string, string> sentence, string name)
		{
			NameInSentence said = label.GetComponent<NameInSentence>() ?? label.gameObject.AddComponent<NameInSentence>();
			said.label = label;
			said.sentence = sentence;
			said.whole = name ?? "";
			said.Fit();
		}

		/// <summary>The fewest canvas units the name keeps when the line is short of room.</summary>
		public const float Least = 40f;

		/// <summary>How many times the name is shortened further when the sentence measured whole is still wider than the label (the name measured alone and in the sentence differ a little).</summary>
		public const int Tries = 8;

		private float Wide(string text)
		{
			return label.GetPreferredValues(text).x;
		}

		/// <summary>Says the sentence again for the label's width now: the name whole when the whole sentence fits, else shortened in its middle just enough that it does (once, so TMP never cuts its end too).</summary>
		public void Fit()
		{
			if (label == null || sentence == null)
			{
				return;
			}
			float width = label.rectTransform.rect.width;
			laidFor = width;
			string text = sentence(whole);
			if (width > 1f && Wide(text) > width)
			{
				float room = width - Wide(sentence("")) - 2f;
				for (int tries = 0; tries < Tries; tries++)
				{
					text = sentence(WorkbenchUi.ShortName(label, whole, Mathf.Max(Least, room)));
					float over = Wide(text) - width;
					if (over <= 0f || room <= Least)
					{
						break;
					}
					room -= Mathf.Max(4f, over);
				}
			}
			if (label.text != text)
			{
				label.text = text;
			}
		}

		private void LateUpdate()
		{
			if (label != null && Mathf.Abs(label.rectTransform.rect.width - laidFor) > 1f)
			{
				Fit();
			}
		}
	}

	/// <summary>The names a label shows shortened (WorkbenchUi.ShortName), so its tooltip is its text with each of them whole again; none while its text holds none of them.</summary>
	public sealed class ShortNames : MonoBehaviour
	{
		private readonly Dictionary<string, string> names = new Dictionary<string, string>();

		private TMP_Text label;

		/// <summary>The most shortened names one label remembers (a label said again and again forgets the old ones).</summary>
		public const int Most = 16;

		/// <summary>A label's shortened names, its tooltip set to say them whole.</summary>
		public static ShortNames Of(TMP_Text label)
		{
			ShortNames known = label.GetComponent<ShortNames>();
			if (known == null)
			{
				known = label.gameObject.AddComponent<ShortNames>();
				known.label = label;
				Ui.Tooltip(label, known.Whole);
			}
			return known;
		}

		/// <summary>Notes a name shown shortened (marked) in the label.</summary>
		public void Note(string marked, string name)
		{
			if (names.Count >= Most && !names.ContainsKey(marked))
			{
				names.Clear();
			}
			names[marked] = name;
		}

		/// <summary>The label's text with each shortened name whole, or null when it shows none.</summary>
		public string Whole()
		{
			if (label == null)
			{
				return null;
			}
			string said = label.text;
			bool any = false;
			foreach (KeyValuePair<string, string> name in names)
			{
				if (said.Contains(name.Key))
				{
					said = said.Replace(name.Key, name.Value);
					any = true;
				}
			}
			return any ? said : null;
		}
	}

	/// <summary>Keeps the buttons of a row ready to give way (WorkbenchUi.Yielding): each button's narrowest width the lesser of its label's and Least, its label ending in "…" when squeezed; looked at again each frame, as buttons are added, shown, hidden or relabelled after the row was built.</summary>
	public sealed class YieldingRow : MonoBehaviour
	{
		/// <summary>The narrowest a button gets, in canvas units.</summary>
		public float Least = 80f;

		/// <summary>Sets each button's narrowest width (a change only when it differs, so the row is laid out again only then).</summary>
		public void Apply()
		{
			foreach (ThemedButton button in GetComponentsInChildren<ThemedButton>(true))
			{
				if (button.transform.parent != transform)
				{
					continue;
				}
				LayoutElement size = button.GetComponent<LayoutElement>();
				if (size == null || button.label == null || size.preferredWidth <= 0f)
				{
					continue;
				}
				float least = Mathf.Min(size.preferredWidth, Least);
				if (!Mathf.Approximately(size.minWidth, least))
				{
					size.minWidth = least;
				}
				if (button.label.overflowMode != TextOverflowModes.Ellipsis)
				{
					button.label.overflowMode = TextOverflowModes.Ellipsis;
				}
				if (button.label.enableWordWrapping)
				{
					button.label.enableWordWrapping = false;
				}
			}
		}

		private void LateUpdate()
		{
			Apply();
		}
	}

	/// <summary>Scrolls a list once it has been laid out (a list built a moment ago doesn't know its height yet): to a place from its top (1) to its bottom (0), or so that a piece of it shows whole; then goes.</summary>
	public sealed class ScrollWhenLaidOut : MonoBehaviour
	{
		private ScrollRect scroll;

		private float? place;

		private RectTransform piece;

		private int frames;

		/// <summary>Scrolls a list to a place from its top (1) to its bottom (0) once it is laid out.</summary>
		public static void To(ScrollRect list, float at)
		{
			Begin(list).place = at;
		}

		/// <summary>Scrolls a vertical list just enough that a piece of its content shows whole (the top of it first when it is taller than the list), once it is laid out.</summary>
		public static void Show(ScrollRect list, RectTransform piece)
		{
			Begin(list).piece = piece;
		}

		private static ScrollWhenLaidOut Begin(ScrollRect list)
		{
			ScrollWhenLaidOut doing = list.GetComponent<ScrollWhenLaidOut>() ?? list.gameObject.AddComponent<ScrollWhenLaidOut>();
			doing.scroll = list;
			doing.place = null;
			doing.piece = null;
			doing.frames = 0;
			doing.enabled = true;
			return doing;
		}

		/// <summary>Where a list's content must be (its anchored y) to show a piece of it whole, or where it is when the piece shows already.</summary>
		public static float Showing(ScrollRect list, RectTransform piece)
		{
			RectTransform content = list.content;
			RectTransform viewport = list.viewport != null ? list.viewport : (RectTransform)list.transform;
			Vector3[] corners = new Vector3[4];
			piece.GetWorldCorners(corners);
			float top = content.InverseTransformPoint(corners[1]).y;
			float bottom = content.InverseTransformPoint(corners[0]).y;
			float y = content.anchoredPosition.y;
			float seen = viewport.rect.height;
			float most = Mathf.Max(0f, content.rect.height - seen);
			float pieceTop = -top;
			float pieceBottom = -bottom;
			if (pieceBottom > y + seen)
			{
				y = pieceBottom - seen;
			}
			if (pieceTop < y)
			{
				y = pieceTop;
			}
			return Mathf.Clamp(y, 0f, most);
		}

		private void LateUpdate()
		{
			if (scroll == null || scroll.content == null)
			{
				Destroy(this);
				return;
			}
			frames++;
			if (frames < 2)
			{
				return;
			}
			if (place.HasValue)
			{
				scroll.verticalNormalizedPosition = place.Value;
			}
			else if (piece != null)
			{
				scroll.content.anchoredPosition = new Vector2(scroll.content.anchoredPosition.x, Showing(scroll, piece));
			}
			enabled = false;
		}
	}

	/// <summary>A flash on a piece: its colour goes to the flash's and back to its own over Seconds.</summary>
	public sealed class WorkbenchPulse : MonoBehaviour
	{
		/// <summary>How long a flash takes.</summary>
		public const float Seconds = 0.9f;

		private Graphic graphic;

		private Color own;

		private Color flash;

		private float age = -1f;

		/// <summary>Starts a flash of a colour (again from its start when one is going).</summary>
		public void Begin(Color color)
		{
			if (graphic == null)
			{
				graphic = GetComponent<Graphic>();
				own = graphic.color;
			}
			flash = color;
			flash.a = Mathf.Max(own.a, 0.85f);
			age = 0f;
			graphic.color = flash;
		}

		private void Update()
		{
			if (age < 0f || graphic == null)
			{
				return;
			}
			age += Time.unscaledDeltaTime;
			float t = Mathf.Clamp01(age / Seconds);
			graphic.color = Color.Lerp(flash, own, t * t);
			if (t >= 1f)
			{
				age = -1f;
			}
		}
	}
}
