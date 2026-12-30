using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The stats panel's typed values and every stat (B3): a field beside − and + for each stat (negatives and decimals; a floor only where the game needs one, CharacterStats.Floor), under More stats the level's other stats (typed, taken off) and Add a stat (every stat the game's units set, or one of the modder's own), and Unit file… opening the character's whole unit file (UnitFilePage).</summary>
	public sealed partial class WorkbenchPage
	{
		/// <summary>The width of a stat's typed value among the main stats.</summary>
		public const float MainFieldWidth = 72f;

		/// <summary>The width of a stat's typed value under More stats.</summary>
		public const float MoreFieldWidth = 66f;

		/// <summary>Whether the stats panel shows More stats (every stat but the main ones) when next laid out.</summary>
		public static bool MoreStatsShown
		{
			get => moreStats;
			set => moreStats = value;
		}

		/// <summary>A stat's value typed in a field (a number: digits, a dot for decimals, a minus below 0), taken when typing ends.</summary>
		private TMP_InputField StatField(Transform line, string stat, double value, float width, float size)
		{
			TMP_InputField field = AdvancedFields.Field(line, WorkbenchStatRow.Number(value), StudioText.Get("unit_fields.stats.typed_hint"), typed => TypeStat(stat, typed), null, size);
			field.contentType = TMP_InputField.ContentType.DecimalNumber;
			field.name = "Value " + stat;
			field.textComponent.alignment = TextAlignmentOptions.MidlineRight;
			LayoutElement room = field.GetComponent<LayoutElement>();
			room.flexibleWidth = 0f;
			room.preferredWidth = width;
			room.minWidth = width;
			return field;
		}

		/// <summary>Takes a stat's typed value at the level shown and shows what it did, as a step does (StepStat); a text that isn't a number, or one below the stat's floor, is said and the field shows the value again.</summary>
		public void TypeStat(string stat, string typed)
		{
			string text = (typed ?? "").Trim().Replace(',', '.');
			if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || double.IsNaN(value) || double.IsInfinity(value))
			{
				SayRight(StudioText.Get("unit_fields.stats.not_number", ("text", typed ?? "")));
				FillStats();
				return;
			}
			double? floor = CharacterStats.Floor(stat);
			if (floor.HasValue && value < floor.Value)
			{
				SayRight(StudioText.Get("unit_fields.stats.floor", ("stat", CharacterWords.Stat(stat)), ("floor", WorkbenchStatRow.Number(floor.Value))));
			}
			session.Happened = null;
			if (!session.SetStat(stat, value))
			{
				FillStats();
				return;
			}
			ShowStat(stat);
		}

		/// <summary>The level's other stats under More stats, its own first (each typed; Take off back to what it inherits), then those it only inherits (muted, Take off greyed saying where they come from), then Add a stat.</summary>
		private void OtherStatRows(RectTransform content)
		{
			int level = Mathf.Min(session.Level, session.Draft.Levels.Count - 1);
			List<(string stat, bool own, string from)> others = session.OtherStats().Select(stat =>
			{
				(double? inherited, CharacterFieldSource source) = CharacterFields.InheritedStat(session.Draft, level, stat, session.Source);
				bool own = !inherited.HasValue || System.Math.Abs(inherited.Value - session.Stat(stat)) > 1e-9;
				return (stat, own, UnitFieldWords.From(source, level, session.Source));
			}).OrderBy(o => o.own ? 0 : 1).ToList();
			TextMeshProUGUI heading = Ui.Text(content, StudioText.Get("unit_fields.stats.other"), WorkbenchUi.RowSize, true, "text");
			heading.name = "Other stats";
			foreach ((string stat, bool own, string from) in others)
			{
				HorizontalLayoutGroup line = Ui.Row(content, 8f, Ui.Pad(6, 6, 0, 0), "Stat " + stat);
				line.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI name = Ui.Text(line.transform, CharacterWords.Stat(stat), WorkbenchUi.NoteSize, false, own ? "text" : "muted", TextAlignmentOptions.MidlineLeft);
				name.lineSpacing = -12f;
				TextLines.Cap(name, MoreStatLines);
				Ui.Size(name, flexibleWidth: 1f).minWidth = 0f;
				Ui.Tooltip(name, () => UnitFieldWords.Stat(stat, session.FieldNames));
				statRows[stat] = name;
				StatField(line.transform, stat, session.Stat(stat), MoreFieldWidth, WorkbenchUi.NoteSize);
				string taken = stat;
				ThemedButton off = WorkbenchUi.Small(line.transform, StudioText.Get("unit_fields.take_off"), () => RemoveStat(taken), ButtonKind.Plain, 84f, 40f);
				off.name = "Take off " + stat;
				off.interactable = own;
				Ui.Tooltip(off, () => StudioText.Sentence(StudioText.Get("unit_fields.stats.take_off_why", ("stat", stat))));
				Ui.WhyDisabled(off, () => StudioText.Sentence(StudioText.Get("unit_fields.stats.inherited_why", ("stat", stat), ("from", from))));
			}
			WorkbenchUi.Small(content, StudioText.Get("unit_fields.stats.add"), PickStat, ButtonKind.Plain, 150f, 38f).name = "Add a stat";
		}

		/// <summary>Takes a stat off the level shown.</summary>
		public void RemoveStat(string stat)
		{
			session.Happened = null;
			session.RemoveStat(stat);
		}

		/// <summary>Opens the stats picker (every stat the game's units set, most used first, or a name of the modder's own); the one picked is added at the level shown at 0, its field then typed into.</summary>
		public void PickStat()
		{
			HashSet<string> have = new HashSet<string>(session.Shown.Stats.Keys);
			app?.ShowDialog(new CataloguePicker(StudioText.Get("unit_fields.picker.stat_title"), StudioText.Get("unit_fields.picker.stat_intro"), UnitFileControls.StatItems(session.FieldNames, have), item => AddStat(item.Id)).OwnTyped(UnitFileControls.Own));
		}

		/// <summary>Adds a stat at the level shown (at 0), shows More stats scrolled to it and gives its field the keyboard.</summary>
		public void AddStat(string stat)
		{
			moreStats = true;
			if (!session.SetStat(stat, 0))
			{
				FillStats();
			}
			TMP_InputField field = ShowStatRow(stat);
			if (field != null && Application.isPlaying)
			{
				field.ActivateInputField();
			}
		}

		/// <summary>Scrolls the stats list to a stat's row once it is laid out; returns its typed value's field, or null when the panel shows no such row.</summary>
		public TMP_InputField ShowStatRow(string stat)
		{
			TMP_InputField field = right != null ? right.GetComponentsInChildren<TMP_InputField>().FirstOrDefault(f => f.name == "Value " + stat) : null;
			ScrollRect list = field != null ? field.GetComponentInParent<ScrollRect>() : null;
			if (list != null && Application.isPlaying)
			{
				ScrollWhenLaidOut.Show(list, (RectTransform)field.transform.parent);
			}
			return field;
		}

		/// <summary>Opens the character's unit file (UnitFilePage), as JSON when asked.</summary>
		public void OpenUnitFile(bool json = false)
		{
			app?.Show(new UnitFilePage(session, json));
		}

		/// <summary>The stats panel's foot: More stats (or Fewer) and Unit file….</summary>
		private void StatsFoot(Transform panel)
		{
			HorizontalLayoutGroup foot = Ui.Row(panel, 8f, null, "Stats foot");
			foot.childAlignment = TextAnchor.MiddleLeft;
			WorkbenchUi.Small(foot.transform, moreStats ? StudioText.Get("workbench.stats.fewer") : StudioText.Get("workbench.stats.more_stats"), ToggleMoreStats, moreStats ? ButtonKind.Primary : ButtonKind.Plain, 120f, 38f).name = "More stats";
			ThemedButton file = UiAnchors.Register("workbench.unit_file", WorkbenchUi.Small(foot.transform, StudioText.Get("unit_fields.open"), () => OpenUnitFile(), ButtonKind.Plain, 120f, 38f));
			file.name = "Unit file";
			Ui.Tooltip(file, StudioText.Get("unit_fields.open_why"));
			WorkbenchUi.Yielding(foot.transform, 80f);
		}
	}
}
