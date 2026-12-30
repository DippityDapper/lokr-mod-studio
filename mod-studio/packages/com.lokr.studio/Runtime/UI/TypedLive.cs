using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A small field for a typed number whose value is also changed elsewhere (a stepper beside it, the running game): it shows the value now (Refresh, unless it is being typed in), what is typed is read by its rule (TypedNumber) and given to its use when Enter is pressed or it is left, refused with the reason under it (or in a line given) when it doesn't read or its use refuses; a typed value the same as the value now changes nothing. While typing it can also give each value that reads to its use at once, silently (a dialog's Return may press its main button before the field's edit ends). Its field is named "Typed " + its name.</summary>
	public sealed class TypedLive
	{
		private readonly NumberRule rule;

		private readonly Func<double?> now;

		private readonly Func<double, string> use;

		private bool ownProblem;

		private TypedLive(NumberRule rule, Func<double?> now, Func<double, string> use)
		{
			this.rule = rule;
			this.now = now;
			this.use = use;
		}

		/// <summary>Its row (label and field) and, when it has its own, its problem line.</summary>
		public RectTransform Root { get; private set; }

		/// <summary>Its field.</summary>
		public TMP_InputField Field { get; private set; }

		/// <summary>The line saying why what was typed wasn't taken.</summary>
		public TextMeshProUGUI Problem { get; private set; }

		/// <summary>Why what was typed last wasn't taken, or null.</summary>
		public string Why { get; private set; }

		/// <summary>A field for a number by a rule: its words before it (null: none), the value now (asked each Refresh; null: empty), use given a typed number (null when taken, else why not); problem a line to say why in (null: its own, under it); whileTyping gives each value that reads to use as it is typed.</summary>
		public static TypedLive Number(Transform parent, string name, string label, NumberRule rule, Func<double?> now, Func<double, string> use, float width = 90f, float textSize = 19f, TextMeshProUGUI problem = null, bool whileTyping = false)
		{
			TypedLive live = new TypedLive(rule, now, use);
			Transform rowParent = parent;
			if (problem == null)
			{
				VerticalLayoutGroup column = Ui.Column(parent, 2f, null, "Typed " + name);
				column.childForceExpandWidth = false;
				live.Root = (RectTransform)column.transform;
				rowParent = column.transform;
			}
			HorizontalLayoutGroup row = Ui.Row(rowParent, 8f, null, problem == null ? "Typed row" : "Typed " + name);
			row.childAlignment = TextAnchor.MiddleLeft;
			if (live.Root == null)
			{
				live.Root = (RectTransform)row.transform;
			}
			if (!string.IsNullOrEmpty(label))
			{
				TextMeshProUGUI words = Ui.Text(row.transform, label, textSize - 2f, false, "muted", TextAlignmentOptions.MidlineLeft);
				words.enableWordWrapping = false;
				LayoutElement wordsSize = Ui.Size(words, words.preferredWidth + 2f);
				wordsSize.minWidth = wordsSize.preferredWidth;
			}
			double? start = now();
			TMP_InputField field = Ui.TextField(row.transform, "", start.HasValue ? TypedNumber.Show(start.Value, rule) : "", null);
			field.name = "Typed " + name;
			field.pointSize = textSize;
			if (field.textComponent != null)
			{
				field.textComponent.fontSize = textSize;
			}
			if (field.textViewport != null)
			{
				Ui.Stretch(field.textViewport, 10f, 4f, 10f, 4f);
			}
			float height = Mathf.Round(textSize * 2.2f);
			LayoutElement size = Ui.Size(field, width, height);
			size.minWidth = width;
			size.minHeight = height;
			size.layoutPriority = 2;
			Ui.Tooltip(field.gameObject, () => StudioText.Sentence(StudioText.Get("typed.empty", ("range", TypedNumber.RangeWords(rule)))));
			live.Field = field;
			if (problem == null)
			{
				problem = Ui.Text(live.Root, "", textSize - 3f, false, "error");
				problem.name = "Typed problem";
				problem.gameObject.SetActive(false);
				live.ownProblem = true;
			}
			live.Problem = problem;
			field.onSubmit.AddListener(text => live.Try(text));
			field.onEndEdit.AddListener(text => live.Try(text));
			if (whileTyping)
			{
				field.onValueChanged.AddListener(text => live.Quietly(text));
			}
			return live;
		}

		/// <summary>Tries a text as if typed: nothing when it reads as the value now (its problem cleared); else given to its use, taken (no problem; true) or refused (why said; false).</summary>
		public bool Try(string text)
		{
			double? value = TypedNumber.Read(text, rule, out string problem);
			if (!value.HasValue)
			{
				Say(problem);
				return false;
			}
			double? current = now();
			if (current.HasValue && Math.Abs(current.Value - value.Value) < 1e-9)
			{
				Say(null);
				return false;
			}
			string why = use(value.Value);
			Say(why);
			return why == null;
		}

		/// <summary>Gives a typed value that reads (and differs from the value now) to its use without saying anything; what doesn't read waits for the edit's end.</summary>
		public void Quietly(string text)
		{
			double? value = TypedNumber.Read(text, rule, out string _);
			double? current = now();
			if (!value.HasValue || current.HasValue && Math.Abs(current.Value - value.Value) < 1e-9)
			{
				return;
			}
			if (use(value.Value) == null)
			{
				Say(null);
			}
		}

		/// <summary>Shows the value now, unless the field is being typed in.</summary>
		public void Refresh()
		{
			if (Field == null || Field.isFocused)
			{
				return;
			}
			double? current = now();
			string shown = current.HasValue ? TypedNumber.Show(current.Value, rule) : "";
			if (Field.text != shown)
			{
				Field.SetTextWithoutNotify(shown);
			}
		}

		private void Say(string why)
		{
			string before = Why;
			Why = string.IsNullOrEmpty(why) ? null : why;
			if (Problem == null)
			{
				return;
			}
			if (Why != null)
			{
				Problem.text = Why;
			}
			else if (ownProblem || Problem.text == before)
			{
				Problem.text = "";
			}
			Problem.gameObject.SetActive(!string.IsNullOrEmpty(Problem.text));
		}
	}
}
