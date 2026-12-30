using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A character's unit file, opened from the workbench's stats panel (Unit file…): across the top back to the workbench, its name, the level shown (1 to 3, as the workbench's), Fields or As JSON, Undo, Redo and Save; under it what is saved and what the last change did. Fields: a control for each field the workbench has none for elsewhere, each in plain words with its key small beside it, every value of the level shown with where an inherited one comes from (CharacterFields): always-on states and tags (the game's offered with what each does, the modder's own allowed), attack type, figure on the map, icon, background and unit class (the game's values offered), configs, the skill pool, and what the game will make of the level (CharacterFieldChecks). As JSON: the level's whole unit as its file will hold it in a code box, the help of the key under the pointer, the parser's checks on their lines, taken as one change (Undo takes it back). It edits the workbench's own session, so changes are the same and each is one step of its Undo.</summary>
	public sealed class UnitFilePage : StudioPage, IModPage
	{
		/// <summary>The top bar's height.</summary>
		public const float TopHeight = 54f;

		/// <summary>The text size of a control's words.</summary>
		public const float RowSize = 18f;

		/// <summary>The text size of a control's notes.</summary>
		public const float NoteSize = 16f;

		/// <summary>The text size of a card's title.</summary>
		public const float TitleSize = 21f;

		/// <summary>The room the JSON view keeps for what is above and under its code box (the top bar, the status line, its title and notes, the box's tools), in canvas units: the box takes the rest of the page's height.</summary>
		public const float JsonRoom = 240f;

		private static bool jsonView;

		private readonly WorkbenchSession session;

		private readonly Dictionary<int, string> opened = new Dictionary<int, string>();

		private StudioApp app;

		private RectTransform root;

		private RectTransform top;

		private RectTransform body;

		private NameLine status;

		private TextMeshProUGUI said;

		private ThemedButton saveButton;

		private ThemedButton undoButton;

		private ThemedButton redoButton;

		private readonly List<ThemedButton> levelButtons = new List<ThemedButton>();

		private ThemedButton fieldsChip;

		private ThemedButton jsonChip;

		private bool saving;

		private bool refillDue;

		private float pageHeight;

		/// <summary>A character's unit file page.</summary>
		public UnitFilePage(WorkbenchSession session, bool json = false)
		{
			this.session = session;
			if (json)
			{
				jsonView = true;
			}
		}

		/// <summary>The session it edits.</summary>
		public WorkbenchSession Session => session;

		/// <summary>Whether it shows the level's unit as JSON (else its fields' controls).</summary>
		public bool JsonView => jsonView;

		/// <summary>The code box of the JSON view, while it shows.</summary>
		public CodeBox Box { get; private set; }

		/// <summary>The fields' cards, by their field's key, while the fields view shows.</summary>
		public Dictionary<string, RectTransform> Cards { get; } = new Dictionary<string, RectTransform>(StringComparer.Ordinal);

		/// <summary>What the status line says now.</summary>
		public string Said => said != null ? said.text : "";

		/// <summary>The window's bar's words.</summary>
		public override string Title => StudioText.Get("unit_fields.title", ("name", WorkbenchPage.NameOf(session)));

		/// <summary>The character's mod's folder.</summary>
		public string ModRoot => session.ModRoot;

		/// <summary>The level shown (0 for the first).</summary>
		public int Level => Math.Min(session.Level, session.Draft.Levels.Count - 1);

		/// <summary>Lays the page out over the page and its margins.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			pageHeight = page != null && page.rect.height > 1f ? page.rect.height : Ui.Reference.y;
			root = Ui.Stretch(Ui.Node("Unit file", page), 24f - StudioApp.PageMargin, -10f, 24f - StudioApp.PageMargin, -18f);
			VerticalLayoutGroup column = root.gameObject.AddComponent<VerticalLayoutGroup>();
			column.spacing = 8f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			RectTransform built = root;
			session.Changed -= OnChanged;
			session.Changed += OnChanged;
			root.gameObject.AddComponent<WorkbenchHook>().Gone = () =>
			{
				if (root == built)
				{
					session.Changed -= OnChanged;
				}
			};
			UnitFileHook hook = root.gameObject.AddComponent<UnitFileHook>();
			hook.Page = this;
			top = Ui.Row(root, 8f, null, "Top").GetComponent<RectTransform>();
			Ui.Size(top, height: TopHeight);
			FillTop();
			HorizontalLayoutGroup statusRow = Ui.Row(root, 12f, Ui.Pad(4, 0, 0, 0), "Status");
			Ui.Size(statusRow, height: WorkbenchPage.StatusHeight);
			status = NameLine.Make(statusRow.transform, WorkbenchUi.NoteSize, false, "onBackgroundMuted", "Status line");
			Ui.Size(status, flexibleWidth: 1f).minWidth = 0f;
			said = Ui.Text(statusRow.transform, "", WorkbenchUi.NoteSize, false, "onBackground", TextAlignmentOptions.MidlineRight);
			said.name = "Said";
			said.enableWordWrapping = false;
			said.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(said, flexibleWidth: 1f).minWidth = 0f;
			body = Ui.Node("Body", root);
			Ui.Size(body, flexibleWidth: 1f, flexibleHeight: 1f);
			FillBody();
			UpdateTop();
			UpdateStatus();
		}

		private void FillTop()
		{
			levelButtons.Clear();
			HorizontalLayoutGroup row = top.GetComponent<HorizontalLayoutGroup>();
			row.childAlignment = TextAnchor.MiddleLeft;
			ThemedButton back = UiAnchors.Register("page.back", WorkbenchUi.Small(top, "", Back, ButtonKind.Plain, TopHeight - 4f, TopHeight - 4f));
			back.name = "Back";
			Image arrow = Ui.Image(back.transform, "arrow_left", StudioTheme.Current.ColorOf("text"), "Arrow");
			arrow.raycastTarget = false;
			Ui.Stretch(arrow.rectTransform, 13f, 12f, 13f, 14f);
			TextMeshProUGUI title = Ui.Text(top, Title, 26f, true, "onBackground", TextAlignmentOptions.MidlineLeft);
			title.name = "Title";
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(title, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI levelWord = Ui.Text(top, StudioText.Get("unit_fields.level"), WorkbenchUi.RowSize, true, "onBackground", TextAlignmentOptions.MidlineRight);
			levelWord.enableWordWrapping = false;
			Ui.Size(levelWord).minWidth = levelWord.preferredWidth;
			for (int i = 0; i < CharacterIds.MaxLevels; i++)
			{
				int level = i;
				ThemedButton button = WorkbenchUi.Small(top, (i + 1).ToString(CultureInfo.InvariantCulture), () => session.ShowLevel(level), ButtonKind.Plain, 46f, TopHeight - 6f);
				button.name = "Level " + (i + 1).ToString(CultureInfo.InvariantCulture);
				levelButtons.Add(button);
			}
			fieldsChip = WorkbenchUi.Small(top, StudioText.Get("unit_fields.view.fields"), () => ShowJson(false), ButtonKind.Plain, 90f, TopHeight - 6f);
			fieldsChip.name = "Fields view";
			jsonChip = WorkbenchUi.Small(top, StudioText.Get("unit_fields.view.json"), () => ShowJson(true), ButtonKind.Plain, 100f, TopHeight - 6f);
			jsonChip.name = "JSON view";
			undoButton = WorkbenchUi.Small(top, StudioText.Get("workbench.undo"), Undo, ButtonKind.Plain, 70f, TopHeight - 6f);
			undoButton.name = "Undo";
			redoButton = WorkbenchUi.Small(top, StudioText.Get("workbench.redo"), Redo, ButtonKind.Plain, 70f, TopHeight - 6f);
			redoButton.name = "Redo";
			Ui.WhyDisabled(undoButton, () => StudioText.Sentence(StudioText.Get("workbench.why.no_undo")));
			Ui.WhyDisabled(redoButton, () => StudioText.Sentence(StudioText.Get("workbench.why.no_redo")));
			saveButton = WorkbenchUi.Small(top, StudioText.Get("workbench.save"), Save, ButtonKind.Primary, 110f, TopHeight - 6f);
			saveButton.name = "Save";
			LayoutElement saveSize = saveButton.GetComponent<LayoutElement>();
			saveSize.preferredWidth = WorkbenchPage.SaveWidth(saveButton);
			saveSize.minWidth = saveSize.preferredWidth;
			Ui.WhyDisabled(saveButton, () => StudioText.Get("common.nothing_to_save"));
			WorkbenchUi.Yielding(top, 60f);
		}

		private void UpdateTop()
		{
			if (saveButton == null)
			{
				return;
			}
			for (int i = 0; i < levelButtons.Count; i++)
			{
				WorkbenchPage.Face(levelButtons[i], i == Level ? ButtonKind.Primary : ButtonKind.Plain);
				if (i >= session.Draft.Levels.Count)
				{
					levelButtons[i].labelColor = StudioTheme.Current.ColorOf("muted");
					levelButtons[i].label.color = levelButtons[i].labelColor;
				}
			}
			WorkbenchPage.Face(fieldsChip, jsonView ? ButtonKind.Plain : ButtonKind.Primary);
			WorkbenchPage.Face(jsonChip, jsonView ? ButtonKind.Primary : ButtonKind.Plain);
			undoButton.interactable = session.CanUndo;
			redoButton.interactable = session.CanRedo;
			saveButton.interactable = session.Unsaved && !saving;
			saveButton.label.text = saving ? StudioText.Get("workbench.saving") : session.Unsaved ? StudioText.Get("workbench.save") : StudioText.Get("workbench.saved");
			WorkbenchPage.Face(saveButton, session.Unsaved || saving ? ButtonKind.Primary : ButtonKind.Plain);
		}

		private void UpdateStatus()
		{
			if (status == null)
			{
				return;
			}
			if (!session.Draft.Saved)
			{
				status.Show(StudioText.Get("workbench.status.new", ("id", NameLine.Marker)), session.Draft.Id);
				return;
			}
			string name = WorkbenchPage.NameOf(session);
			status.Show(session.Unsaved ? StudioText.Get("workbench.status.changed", ("name", NameLine.Marker)) : StudioText.Get("workbench.status.saved", ("name", NameLine.Marker)), name);
		}

		/// <summary>Shows the level's unit as JSON, or its fields' controls.</summary>
		public void ShowJson(bool json)
		{
			if (Box != null && jsonView && !json)
			{
				Box.Commit();
			}
			jsonView = json;
			FillBody();
			UpdateTop();
		}

		/// <summary>Lays out the view shown again (after a change), its columns kept where they were scrolled to.</summary>
		public void FillBody()
		{
			if (body == null)
			{
				return;
			}
			refillDue = false;
			Dictionary<string, Vector2> scrolled = body.GetComponentsInChildren<ScrollRect>().Where(r => r.content != null).GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First().content.anchoredPosition);
			Box = null;
			Cards.Clear();
			for (int i = body.childCount - 1; i >= 0; i--)
			{
				GameObject child = body.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(child);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(child);
				}
			}
			if (jsonView)
			{
				FillJson();
			}
			else
			{
				FillFields();
			}
			if (scrolled.Count > 0)
			{
				LayoutRebuilder.ForceRebuildLayoutImmediate(body);
				foreach (ScrollRect list in body.GetComponentsInChildren<ScrollRect>())
				{
					if (list.content != null && scrolled.TryGetValue(list.name, out Vector2 at))
					{
						list.content.anchoredPosition = at;
					}
				}
			}
		}

		private void FillFields()
		{
			HorizontalLayoutGroup columns = Ui.Row(body, 12f, null, "Columns");
			columns.childForceExpandHeight = true;
			columns.childAlignment = TextAnchor.UpperLeft;
			Ui.Stretch((RectTransform)columns.transform);
			RectTransform left = Column(columns.transform, "Left");
			RectTransform right = Column(columns.transform, "Right");
			int level = Level;
			CharacterFieldNames names = session.FieldNames;
			LevelNote(left, level);
			UnitFileControls controls = new UnitFileControls(this, session, app, level, names);
			Cards[CharacterFields.States] = controls.States(left);
			Cards[CharacterFields.Tags] = controls.Tags(left);
			Cards["problems"] = controls.Problems(left);
			Cards["look"] = controls.Look(right);
			Cards[CharacterFields.Configs] = controls.Configs(right);
			Cards[CharacterFields.SkillPool] = controls.Pool(right);
			Cards["stats"] = controls.Stats(right);
		}

		private static RectTransform Column(Transform parent, string name)
		{
			ScrollRect list = Ui.List(parent, out RectTransform content, 12f);
			list.name = name;
			Ui.Size(list, flexibleWidth: 1f, flexibleHeight: 1f);
			return content;
		}

		/// <summary>Says which unit the level is and what it inherits from.</summary>
		private void LevelNote(Transform parent, int level)
		{
			string parentId = CharacterFields.ParentOf(session.Draft, level);
			string unit = session.Draft.Levels[level].UnitId;
			string note = parentId == null ? StudioText.Get("unit_fields.level_note_none", ("level", level + 1), ("unit", unit)) : StudioText.Get("unit_fields.level_note", ("level", level + 1), ("unit", unit), ("parent", ParentName(parentId)));
			TextMeshProUGUI text = Ui.Text(parent, note, NoteSize, false, "onBackgroundMuted");
			text.name = "Level note";
		}

		private string ParentName(string unitId)
		{
			for (int i = 0; i < session.Draft.Levels.Count; i++)
			{
				if (session.Draft.Levels[i].UnitId == unitId)
				{
					return StudioText.Get("unit_fields.level_name", ("level", i + 1));
				}
			}
			return GameNames.Unit(unitId, null) ?? unitId;
		}

		private void FillJson()
		{
			int level = Level;
			VerticalLayoutGroup column = Ui.Column(body, 6f, null, "JSON");
			Ui.Stretch((RectTransform)column.transform);
			column.childForceExpandHeight = false;
			TextMeshProUGUI heading = Ui.Text(column.transform, StudioText.Get("unit_fields.json.title", ("level", level + 1)), 22f, true, "onBackground");
			heading.name = "JSON title";
			LevelNote(column.transform, level);
			if (level == 0 && CharacterFiles.ImpliedParent(session.Draft, 0) != null)
			{
				Ui.Text(column.transform, StudioText.Get("unit_fields.json.base", ("base", session.Draft.Base ?? "")), NoteSize, false, "onBackgroundMuted").name = "Base note";
			}
			Ui.Text(column.transform, StudioText.Get("unit_fields.json.hint"), NoteSize, false, "onBackgroundMuted").name = "JSON hint";
			string text = session.UnitText(level) ?? "{}";
			if (!opened.ContainsKey(level))
			{
				opened[level] = text;
			}
			CharacterFieldNames names = session.FieldNames;
			Box = CodeBox.Make(column.transform, new CodeBoxOptions
			{
				Language = CodeLanguage.Json,
				Text = text,
				Original = opened[level],
				Title = StudioText.Get("unit_fields.json.title", ("level", level + 1)),
				TextSize = 16f,
				Height = Mathf.Max(240f, pageHeight - JsonRoom),
				Apply = typed => ApplyJson(level, typed),
				Check = typed => Marks(typed, names),
				Hover = (typed, place) => UnitFieldWords.HoverAt(typed, place, names)
			});
			Box.name = "Unit JSON";
		}

		/// <summary>Takes a level's JSON typed in the box as one change; returns why not, or null.</summary>
		public string ApplyJson(int level, string typed)
		{
			string why = session.ApplyUnit(level, typed);
			if (why == null)
			{
				Say(StudioText.Get("unit_fields.applied", ("level", level + 1)));
			}
			return why;
		}

		/// <summary>The parser's checks of a JSON text as marks on their lines (none while it doesn't read).</summary>
		public static IEnumerable<CodeMark> Marks(string text, CharacterFieldNames names)
		{
			JSONNode own = CharacterJson.Read(text);
			if (CodeJson.Mistake(text) != null || CharacterJson.Missing(own) || !own.IsObject)
			{
				return Enumerable.Empty<CodeMark>();
			}
			Dictionary<string, int> lines = CodeJson.Lines(text);
			return CharacterFieldChecks.Check(own, names).Select(p => CodeMark.At(CodeJson.LineOf(lines, p.Path), 0, 0, StudioText.Sentence(CharacterFieldChecks.Words(p.Code, n => p[n])), p.Severity == ProblemSeverity.Error ? CodeMarkLevel.Error : CodeMarkLevel.Warning)).ToList();
		}

		/// <summary>Says something on the status line's right.</summary>
		public void Say(string text)
		{
			if (said != null)
			{
				said.text = text ?? "";
			}
		}

		/// <summary>Back to the workbench (the changes stay with the session).</summary>
		public void Back()
		{
			Box?.Commit();
			app.Show(new WorkbenchPage(session));
		}

		/// <summary>Goes back one change of the character.</summary>
		public void Undo()
		{
			if (session.Undo())
			{
				Say(StudioText.Get("workbench.caption.undone_last"));
			}
		}

		/// <summary>Does the last change undone again.</summary>
		public void Redo()
		{
			if (session.Redo())
			{
				Say(StudioText.Get("workbench.caption.redone"));
			}
		}

		/// <summary>Saves the character, as the workbench does.</summary>
		public void Save()
		{
			if (saving)
			{
				return;
			}
			Box?.Commit();
			saving = true;
			UpdateTop();
			StudioFrames.AfterDrawn(app, () =>
			{
				saving = false;
				string why = session.Save();
				UpdateTop();
				UpdateStatus();
				if (why != null)
				{
					Say(StudioText.Get("workbench.save.failed", ("why", why)));
				}
			});
		}

		private void OnChanged(WorkbenchChange change)
		{
			if (root == null)
			{
				return;
			}
			UpdateTop();
			UpdateStatus();
			if (Application.isPlaying)
			{
				refillDue = true;
			}
			else
			{
				FillBody();
			}
		}

		/// <summary>Lays the view out again on the frame after a change (not inside the click or the code box's apply that made it).</summary>
		public void Tick()
		{
			if (refillDue)
			{
				FillBody();
			}
		}

		/// <summary>Ctrl+Z undoes, Ctrl+Shift+Z or Ctrl+Y redoes while nothing is typed into and no dialog is open; returns whether it used the key.</summary>
		public bool Key(Event pressed)
		{
			if (pressed == null || pressed.type != EventType.KeyDown || !(pressed.control || pressed.command) || (pressed.keyCode != KeyCode.Z && pressed.keyCode != KeyCode.Y))
			{
				return false;
			}
			if (!Application.isPlaying || app == null || app.Page != this || app.Dialog != null || FilePicker.HoldsKeys)
			{
				return false;
			}
			GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField typing = selected != null ? selected.GetComponent<TMP_InputField>() : null;
			if (typing != null && typing.isFocused)
			{
				return false;
			}
			if (pressed.keyCode == KeyCode.Y || pressed.shift)
			{
				Redo();
			}
			else
			{
				Undo();
			}
			return true;
		}
	}

	/// <summary>Hands its unit file page the frame (a change's lay-out) and the key events (Undo and Redo).</summary>
	public sealed class UnitFileHook : MonoBehaviour
	{
		/// <summary>The page.</summary>
		public UnitFilePage Page;

		private void LateUpdate()
		{
			Page?.Tick();
		}

		private void OnGUI()
		{
			if (Page != null && Page.Key(Event.current))
			{
				Event.current.Use();
			}
		}
	}
}
