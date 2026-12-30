using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A search box over a list of choices (PickerItem) of a fixed height: the first MostShown that match the words typed (name, id or other names), each a compact card of its name and detail, with buttons a caller adds to its row (rows) or, when the list picks one, the card itself picking it (Chosen, tinted).</summary>
	public sealed class SearchList
	{
		/// <summary>The most rows shown at once (type to narrow).</summary>
		public const int MostShown = 40;

		private readonly IReadOnlyList<PickerItem> items;

		private readonly Action<HorizontalLayoutGroup, PickerItem> rows;

		private readonly Action<PickerItem> picked;

		private readonly Dictionary<string, VerticalLayoutGroup> cards = new Dictionary<string, VerticalLayoutGroup>();

		private RectTransform content;

		private TextMeshProUGUI more;

		private LayoutElement size;

		private float most;

		private bool shrinks;

		private Func<string, PickerItem> typedRow;

		private SearchList(IReadOnlyList<PickerItem> items, Action<HorizontalLayoutGroup, PickerItem> rows, Action<PickerItem> picked)
		{
			this.items = items ?? new PickerItem[0];
			this.rows = rows;
			this.picked = picked;
		}

		/// <summary>The field the search is typed in.</summary>
		public TMP_InputField Field { get; private set; }

		/// <summary>The words typed.</summary>
		public string Search { get; private set; } = "";

		/// <summary>The choice picked (when the list picks), or null.</summary>
		public PickerItem Chosen { get; private set; }

		/// <summary>The choices shown now, in order.</summary>
		public IReadOnlyList<PickerItem> Shown { get; private set; } = new PickerItem[0];

		/// <summary>Builds the search box (its hint from StudioText; never squeezed shorter than its line) and the list (height high) under a parent: each row given to rows to add its buttons; when picked is given, a click on a card picks it (the one chosen, by id, picked from the start).</summary>
		public static SearchList Build(Transform parent, string hint, IReadOnlyList<PickerItem> items, float height, Action<HorizontalLayoutGroup, PickerItem> rows = null, Action<PickerItem> picked = null, string chosen = null)
		{
			SearchList list = new SearchList(items, rows, picked);
			list.Chosen = chosen == null ? null : list.items.FirstOrDefault(i => i.Id == chosen);
			list.Field = RunSetupUi.FitHint(Ui.TextField(parent, hint, "", text =>
			{
				list.Search = text;
				list.Fill();
			}));
			LayoutElement field = list.Field.GetComponent<LayoutElement>();
			field.minHeight = field.preferredHeight;
			ScrollRect scroll = Ui.List(parent, out list.content, 6f);
			list.size = Ui.Size(scroll, height: height);
			list.most = height;
			list.more = Ui.Text(parent, "", RunSetupUi.NoteSize - 1f, false, "muted");
			list.Fill();
			return list;
		}

		/// <summary>Adds a row for the words typed when they name none of the choices (typed makes it from them, or gives null for none), after the rows that match; returns the list.</summary>
		public SearchList WithTyped(Func<string, PickerItem> typed)
		{
			typedRow = typed;
			Fill();
			return this;
		}

		/// <summary>Makes the list as tall as the rows that match, up to the height it was built with (a search matching one shows one row, not a band of empty list under it); returns it.</summary>
		public SearchList ShrinkToRows()
		{
			shrinks = true;
			Fit();
			return this;
		}

		/// <summary>Makes the list take the height its column has left (at least rows rows, and no more than DialogPlace.LeastList), for a dialog whose body keeps one height; returns it.</summary>
		public SearchList FillHeight(int rows = 2)
		{
			shrinks = false;
			if (size != null)
			{
				size.preferredHeight = Mathf.Min(RunSetupUi.Rows(rows), DialogPlace.LeastList);
				size.minHeight = size.preferredHeight;
				size.flexibleHeight = 1f;
			}
			return this;
		}

		/// <summary>As tall as the rows shown (at least one), up to the height it was built with, when it shrinks to its rows.</summary>
		private void Fit()
		{
			if (!shrinks || size == null)
			{
				return;
			}
			size.preferredHeight = Mathf.Min(most, RunSetupUi.Rows(Mathf.Max(1, Shown.Count)));
		}

		/// <summary>Picks a choice by id (as a click on its card does), when it is one of the list's.</summary>
		public void Pick(string id)
		{
			PickerItem item = items.FirstOrDefault(i => i.Id == id);
			if (item == null)
			{
				return;
			}
			Chosen = item;
			foreach (KeyValuePair<string, VerticalLayoutGroup> card in cards)
			{
				RunSetupUi.Chosen(card.Value, card.Key == id);
			}
			picked?.Invoke(item);
		}

		/// <summary>Lays the list out again for the words typed.</summary>
		public void Fill()
		{
			RunSetupUi.Clear(content);
			cards.Clear();
			List<PickerItem> matching = items.Where(i => i.Matches(Search)).ToList();
			List<PickerItem> shown = matching.Take(MostShown).ToList();
			PickerItem typed = typedRow?.Invoke(Search);
			if (typed != null && !items.Any(i => i.Id == typed.Id))
			{
				shown.Add(typed);
			}
			Shown = shown;
			foreach (PickerItem item in Shown)
			{
				HorizontalLayoutGroup row = RunSetupUi.CardRow(content, item.Name, item.Detail, out VerticalLayoutGroup card);
				cards[item.Id] = card;
				if (picked != null)
				{
					Button button = card.gameObject.AddComponent<Button>();
					button.targetGraphic = card.GetComponent<Image>();
					button.navigation = new Navigation { mode = Navigation.Mode.None };
					string id = item.Id;
					button.onClick.AddListener(() =>
					{
						StudioSound.Play("click");
						Pick(id);
					});
					RunSetupUi.Chosen(card, Chosen != null && Chosen.Id == item.Id);
				}
				rows?.Invoke(row, item);
			}
			more.text = Shown.Count == 0 ? StudioText.Get("workbench.picker.none") : matching.Count > MostShown ? StudioText.Get("workbench.picker.more", ("shown", MostShown), ("count", matching.Count)) : "";
			more.gameObject.SetActive(more.text.Length > 0);
			Fit();
		}
	}
}
