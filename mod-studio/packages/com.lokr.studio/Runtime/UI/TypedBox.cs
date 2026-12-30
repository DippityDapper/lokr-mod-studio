using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A small field beside a list, slider or stepper where a modder types a value of their own (a number by its rule, TypedNumber; or a name): what is typed is tried when Enter is pressed or the field is left, and taken when it reads and its use takes it; else why not shows under it in the error colour and nothing changes; once said, its room is kept after the problem goes (an empty line as tall, TypedBoxRoom), the panel laid out again too, while the pointer stays over the panel, so a box under it doesn't move up under the pointer as a typo is put right. Its pieces are named "Typed " + its name, for tests.</summary>
	public sealed class TypedBox
	{
		/// <summary>The boxes, by name, whose problem line's room is kept while the pointer stays over their panel, with the height the line took.</summary>
		private static readonly Dictionary<string, float> held = new Dictionary<string, float>(StringComparer.Ordinal);

		private readonly Func<string, string> use;

		private string name;

		private string shown;

		private bool trying;

		private TypedBox(Func<string, string> use, string now)
		{
			this.use = use;
			shown = now ?? "";
		}

		/// <summary>Everything of it (its row and its problem line).</summary>
		public RectTransform Root { get; private set; }

		/// <summary>Its field.</summary>
		public TMP_InputField Field { get; private set; }

		/// <summary>The line under it saying why what was typed wasn't taken (hidden while there is nothing to say).</summary>
		public TextMeshProUGUI Problem { get; private set; }

		/// <summary>Why what was typed last wasn't taken, or null.</summary>
		public string Why => Problem != null && Problem.gameObject.activeSelf && Problem.text.Length > 0 ? Problem.text : null;

		/// <summary>The empty line keeping the problem line's room once its problem has gone (shown only then).</summary>
		public RectTransform Room { get; private set; }

		/// <summary>Whether the box of a name keeps its problem line's room now (a problem was said while the pointer has stayed over its panel).</summary>
		public static bool Holds(string name)
		{
			return name != null && held.ContainsKey(name);
		}

		/// <summary>Lets the problem line of a box of a name go (its room given back on its next layout); every box's when name is null.</summary>
		public static void Release(string name = null)
		{
			if (name == null)
			{
				held.Clear();
			}
			else
			{
				held.Remove(name);
			}
		}

		/// <summary>A box for a number by a rule: its words before it (null: none), the number now (shown as TypedNumber.Show does), and use given the typed number (null when it took it, else why not).</summary>
		public static TypedBox Number(Transform parent, string name, string label, double? now, NumberRule rule, Func<double, string> use, float width = 120f, float textSize = 19f)
		{
			return Text(parent, name, label, now.HasValue ? TypedNumber.Show(now.Value, rule) : "", text =>
			{
				double? value = TypedNumber.Read(text, rule, out string problem);
				return value.HasValue ? use(value.Value) : problem;
			}, width, textSize, TypedNumber.RangeWords(rule));
		}

		/// <summary>A box for a range of two numbers by a rule ("3 to 5", or one number for both ends), use given the least and the most.</summary>
		public static TypedBox Range(Transform parent, string name, string label, string now, NumberRule rule, Func<double, double, string> use, float width = 150f, float textSize = 19f)
		{
			return Text(parent, name, label, now, text =>
			{
				(double least, double most)? range = TypedNumber.ReadRange(text, rule, out string problem);
				return range.HasValue ? use(range.Value.least, range.Value.most) : problem;
			}, width, textSize, StudioText.Get("typed.range_example"));
		}

		/// <summary>A box for text of one's own (a name, an id): its words before it (null: none), the text now, use given what is typed, trimmed (null when it took it, else why not); hint shown while it is empty; width negative to take the row's room.</summary>
		public static TypedBox Text(Transform parent, string name, string label, string now, Func<string, string> use, float width = 220f, float textSize = 19f, string hint = null)
		{
			TypedBox box = new TypedBox(use, now);
			box.name = name;
			VerticalLayoutGroup column = Ui.Column(parent, 2f, null, "Typed " + name);
			column.childForceExpandWidth = false;
			box.Root = (RectTransform)column.transform;
			HorizontalLayoutGroup row = Ui.Row(column.transform, 8f, null, "Typed row");
			row.childAlignment = TextAnchor.MiddleLeft;
			if (!string.IsNullOrEmpty(label))
			{
				TextMeshProUGUI words = Ui.Text(row.transform, label, textSize - 2f, false, "muted", TextAlignmentOptions.MidlineLeft);
				LayoutElement wordsSize = Ui.Size(words, flexibleWidth: width > 0f ? 0f : 0.0001f);
				wordsSize.minWidth = 0f;
			}
			TMP_InputField field = Ui.TextField(row.transform, hint ?? "", now ?? "", null);
			field.name = "Typed " + name;
			field.pointSize = textSize;
			if (field.textComponent != null)
			{
				field.textComponent.fontSize = textSize;
			}
			if (field.placeholder is TMP_Text placeholder)
			{
				placeholder.fontSize = textSize - 2f;
				placeholder.fontSizeMax = textSize - 2f;
				placeholder.fontSizeMin = Mathf.Min(textSize - 2f, 13f);
				placeholder.enableAutoSizing = true;
			}
			RectTransform area = field.textViewport;
			if (area != null)
			{
				Ui.Stretch(area, 10f, 4f, 10f, 4f);
			}
			float height = Mathf.Round(textSize * 2.2f);
			LayoutElement size = width > 0f ? Ui.Size(field, width, height) : Ui.Size(field, 100f, height, 1f);
			size.minWidth = width > 0f ? width : 80f;
			size.minHeight = height;
			size.layoutPriority = 2;
			box.Field = field;
			box.Problem = Ui.Text(column.transform, "", textSize - 3f, false, "error");
			box.Problem.name = "Typed problem";
			box.Problem.gameObject.SetActive(false);
			box.Room = Ui.Node("Typed room", column.transform);
			box.Room.gameObject.AddComponent<TypedBoxRoom>().Name = name;
			box.Say(null);
			field.onSubmit.AddListener(text => box.Try(text));
			field.onEndEdit.AddListener(text => box.Try(text));
			return box;
		}

		/// <summary>Tries a text as if typed: nothing when it is what the box shows now (its problem cleared), or while its use is still at work on a try (Enter's: a use that lays its panel out again hides the field it was typed in, whose edit then ends, which would try it again inside the first and lay the panel out twice, the second without its scroll); else given to its use, taken (the box shows it now, no problem) or refused (why under it); whether it was taken.</summary>
		public bool Try(string text)
		{
			string typed = (text ?? "").Trim();
			if (trying)
			{
				return false;
			}
			if (typed == shown.Trim())
			{
				Say(null);
				return false;
			}
			string why;
			trying = true;
			try
			{
				why = use(typed);
			}
			finally
			{
				trying = false;
			}
			Say(why);
			if (why == null)
			{
				shown = typed;
				return true;
			}
			return false;
		}

		private void Say(string why)
		{
			if (Problem == null)
			{
				return;
			}
			if (!string.IsNullOrEmpty(why))
			{
				Problem.text = why;
				Problem.gameObject.SetActive(true);
				Room?.gameObject.SetActive(false);
				if (name != null && Root != null)
				{
					LayoutRebuilder.ForceRebuildLayoutImmediate(Root);
					held[name] = Mathf.Max(LayoutUtility.GetPreferredHeight(Problem.rectTransform), Problem.rectTransform.rect.height);
				}
				return;
			}
			Problem.text = "";
			Problem.gameObject.SetActive(false);
			if (Room != null)
			{
				bool keep = name != null && held.TryGetValue(name, out float tall) && tall > 0f;
				if (keep)
				{
					LayoutElement size = Room.GetComponent<LayoutElement>() ?? Room.gameObject.AddComponent<LayoutElement>();
					size.minHeight = held[name];
					size.preferredHeight = held[name];
				}
				Room.gameObject.SetActive(keep);
			}
		}
	}

	/// <summary>On a typed box's room (the empty line kept as tall as its problem line was, once the problem has gone): lets it go once the pointer is no longer over the box's panel (its list, else what holds it), so the boxes under it move only when the modder has moved away.</summary>
	public sealed class TypedBoxRoom : MonoBehaviour
	{
		/// <summary>The box's name.</summary>
		public string Name;

		private RectTransform panel;

		private void Update()
		{
			if (panel == null)
			{
				ScrollRect list = GetComponentInParent<ScrollRect>();
				panel = list != null ? (RectTransform)list.transform : transform.parent != null && transform.parent.parent != null ? (RectTransform)transform.parent.parent : null;
			}
			Canvas canvas = GetComponentInParent<Canvas>();
			Camera eye = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
			if (panel != null && RectTransformUtility.RectangleContainsScreenPoint(panel, Input.mousePosition, eye))
			{
				return;
			}
			TypedBox.Release(Name);
			gameObject.SetActive(false);
		}
	}
}
