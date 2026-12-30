using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A stage set up like a fight's start, on the picture of the stage's texture (the workbench's and the ability screen's): the setup's units drawn (SetupActors) and edited by pointing (EncounterEditing): a click on a unit picks it up (a pulsing ring and its name over it), a click on a free hex or a drag puts it there (the hex under the pointer lit where it can go and red where it can't), Escape or a click on it again lets go, Delete takes it off; over the picture, + Enemy, + Ally (the game's units and the open mods', from a picker), + Rock and Reset the stage at the top, the picked unit's name and side with Change side and Take off in their place while one is picked (the strip they take kept clear of units by the frame), and what each edit did or why it was refused over the bottom for a moment; a number at each unit's feet when its name is numbered, coloured as the screen says (the aim's colours); the unit under the pointer ringed faintly and named. Each edit is said, the setup drawn again and handed to the screen (AfterChange); a cast playing stops when the stage is pointed at.</summary>
	public sealed class EncounterStageView : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
	{
		/// <summary>How much of the picture's top the encounter frame keeps clear of units (for the buttons over it), in canvas units.</summary>
		public const float TopStrip = 40f;

		/// <summary>How much of the picture's bottom the encounter frame keeps clear of units, in canvas units (none: the picked unit's bar and what the stage says only show for a moment).</summary>
		public const float BottomStrip = 0f;

		/// <summary>A hex's width on the picture, in canvas units, while the canvas is Ui.Reference's size (any window up to 1920x1080 at Auto, about 100 pixels there; 2560x1440 at 133%): the stage scales with the window as the rest of it does, and grows further with the room a larger canvas gives its picture (RoomGrowth), so a larger window shows the same board, its units and hexes larger.</summary>
		public const float HexAtReference = 84f;

		/// <summary>How long what an edit did stays said, in seconds.</summary>
		public const float SaySeconds = 4f;

		/// <summary>The text size of what is laid over the stage.</summary>
		public const float OverSize = 16f;

		/// <summary>The widest a name gets in the picked unit's bar (its own, and the caster's in which side it is on), in canvas units: a longer one is shortened in its middle, so the bar keeps to one line inside the stage.</summary>
		public const float PickedNameMost = 260f;

		/// <summary>Called when the strip kept clear over the units changes height (the picked unit's bar on more lines than the buttons, or fewer), so the screen frames the units again; null: nothing.</summary>
		public Action Reframe;

		private float framedTop = -1f;

		/// <summary>How much the strip kept clear over the units must change (a line of buttons more or fewer) before the screen frames them again, in canvas units, so picking a unit (its bar a little taller than the buttons) doesn't move the camera.</summary>
		public const float ReframeStep = 20f;

		private readonly Dictionary<SetupUnit, (Image back, TextMeshProUGUI number, Image cross)> badges = new Dictionary<SetupUnit, (Image, TextMeshProUGUI, Image)>();

		private RectTransform layer;

		private RectTransform tools;

		private ThemedButton addEnemy;

		private ThemedButton addAlly;

		private ThemedButton addRock;

		private RectTransform bottom;

		private RectTransform pickedBar;

		private TextMeshProUGUI pickedName;

		private TextMeshProUGUI pickedSide;

		private ThemedButton sideButton;

		private ThemedButton offButton;

		private RectTransform saidBox;

		private TextMeshProUGUI said;

		private Image saidCross;

		private float saidUntil;

		private bool saidStays;

		private TextMeshProUGUI pointerName;

		private TextMeshProUGUI pickedOverName;

		private SetupUnit dragging;

		private BoardHex? draggingRock;

		private Vector2 grab;

		private StagePick pressed;

		private Vector3 lastMouse = new Vector3(-1f, -1f, -1f);

		private SetupUnit pointed;

		private int drawnVersion = -1;

		private int sided = -1;

		/// <summary>The stage shown.</summary>
		public StudioStage Stage;

		/// <summary>The picture showing the stage's texture whole.</summary>
		public RawImage Picture;

		/// <summary>The setup's editing.</summary>
		public EncounterEditing Editing;

		/// <summary>The setup's units drawn on the stage.</summary>
		public SetupActors Actors;

		/// <summary>The program, for the unit pickers (null: no pickers).</summary>
		public StudioApp App;

		/// <summary>Each unit's name as the screen says it.</summary>
		public Func<SetupUnit, string> NameOf;

		/// <summary>The number a unit wears at its feet (0: none).</summary>
		public Func<SetupUnit, int> NumberOf;

		/// <summary>The caster's name.</summary>
		public Func<string> CasterName;

		/// <summary>Whether a cast is playing on the stage.</summary>
		public Func<bool> Playing;

		/// <summary>Stops the cast playing (everyone stood up), before the stage is edited.</summary>
		public Action StopPlaying;

		/// <summary>The units that can be added (the game's and the open mods').</summary>
		public Func<List<PickerItem>> Choices;

		/// <summary>Puts the setup back to its start (the screen's own start).</summary>
		public Action ResetSetup;

		/// <summary>The theme colour of a unit's number at its feet (the aim's colours), null for the plain one.</summary>
		public Func<SetupUnit, string> BadgeRole;

		/// <summary>Whether a unit's number shows a cross (aimed at but out of reach).</summary>
		public Func<SetupUnit, bool> BadgeCross;

		/// <summary>The size of a unit's mark at its feet when it has no number (a unit the area covers whose name is its own): a small square in the aim's colour, as the legend's.</summary>
		public const float BadgeMark = 14f;

		/// <summary>Whether the buttons over the stage keep to one row when a long translation is short of room by taking a slightly smaller text (down to ToolLeastSize; past that they wrap onto a second line, never cutting a word), so they keep less of the stage clear of units (the workbench).</summary>
		public bool ToolsGiveWay;

		/// <summary>Whether a unit without a number still wears the aim's colour at its feet as a small square (BadgeMark; the ability screen, whose legend says what the colours are); off, only numbers and the cross of a unit out of reach show (the workbench, where the tinted hexes say what is aimed at and a lone square read as a stray block).</summary>
		public bool MarkUnnumbered = true;

		/// <summary>Called after each change of the setup has been drawn, with what it was (EncounterChanges).</summary>
		public Action<string> AfterChange;

		/// <summary>Called with what the stage says (an edit done or refused), for a screen that says it elsewhere too.</summary>
		public Action<string, bool> Said;

		/// <summary>Called when what the stage said while a unit was picked no longer holds (it was let go).</summary>
		public Action Hushed;

		/// <summary>Whether the stage says things itself over its bottom (off: only Said hears them, as the workbench says them under the stage).</summary>
		public bool ShowSaying = true;

		/// <summary>What the stage says now over its bottom (an edit done or refused), or null.</summary>
		public string Saying => saidBox != null && saidBox.gameObject.activeSelf ? said.text : null;

		/// <summary>Whether what it says now is a refusal.</summary>
		public bool SayingRefusal => saidCross != null && saidCross.gameObject.activeSelf && Saying != null;

		/// <summary>Whether the picked unit's bar (its name, side, Change side and Take off) shows.</summary>
		public bool PickedShown => pickedBar != null && pickedBar.gameObject.activeSelf;

		/// <summary>The unit under the pointer (ringed faintly), or null.</summary>
		public SetupUnit Pointed => pointed;

		/// <summary>The canvas's scale (1 at its reference size).</summary>
		public float CanvasScale => Picture != null && Picture.canvas != null ? Picture.canvas.scaleFactor : 1f;

		/// <summary>A hex's width on the stage's texture, in its pixels (HexPixelsAt the canvas's scale times RoomGrowth).</summary>
		public float HexPixels => HexPixelsAt(CanvasScale * RoomGrowth);

		/// <summary>A hex's width on a stage's texture at a scale (canvas pixels per unit, times the picture's RoomGrowth), in its pixels: HexAtReference grown with it, so a 2560x1440 window shows what a 1920x1080 one does a third larger or more.</summary>
		public static float HexPixelsAt(float scale)
		{
			return HexAtReference * Mathf.Max(0.25f, scale);
		}

		/// <summary>The most RoomGrowth gets.</summary>
		public const float RoomMost = 2.5f;

		/// <summary>How much larger the stage's picture is than in a canvas of Ui.Reference's size (RoomGrowthOf its size and its canvas's); 1 before it is laid out.</summary>
		public float RoomGrowth
		{
			get
			{
				if (Picture == null || Picture.canvas == null)
				{
					return 1f;
				}
				Canvas root = Picture.canvas.rootCanvas != null ? Picture.canvas.rootCanvas : Picture.canvas;
				return RoomGrowthOf(Picture.rectTransform.rect.size, ((RectTransform)root.transform).rect.size);
			}
		}

		/// <summary>How much larger a stage's picture of this size is than it would be in a canvas of Ui.Reference's size (a 1920x1080 window at Auto, or a 2560x1440 one at 133%), so its hexes grow by as much and it shows the same board as there, its units larger, rather than more empty board: the room a larger canvas has past Ui.Reference (Auto past 1920x1080, a smaller UI size) goes to the stage's picture, the panels round it keeping their size, so there the picture is its size less that room; the smaller of its two ways, from 1 (a canvas no larger than Ui.Reference, a picture not laid out yet) to RoomMost.</summary>
		public static float RoomGrowthOf(Vector2 picture, Vector2 canvas)
		{
			if (picture.x < 1f || picture.y < 1f)
			{
				return 1f;
			}
			Vector2 room = UiScale.Spare(canvas);
			float across = picture.x / Mathf.Max(picture.x - room.x, picture.x / RoomMost);
			float down = picture.y / Mathf.Max(picture.y - room.y, picture.y / RoomMost);
			return Mathf.Clamp(Mathf.Min(across, down), 1f, RoomMost);
		}

		/// <summary>How much of the texture's top the encounter frame keeps clear, in its pixels: the buttons over it or the picked unit's bar in their place (on one line or more), whichever shows (a hidden bar keeps the height it last had, which a long name may have made several lines), at least TopStrip.</summary>
		public float TopPixels => Mathf.Max(TopStrip, Mathf.Max(Shown(tools), Shown(pickedBar)) + 10f) * CanvasScale;

		private static float Shown(RectTransform piece)
		{
			return piece != null && piece.gameObject.activeSelf ? piece.rect.height : 0f;
		}

		/// <summary>How much of the texture's bottom the encounter frame keeps clear, in its pixels.</summary>
		public float BottomPixels => BottomStrip * CanvasScale;

		/// <summary>Lays the controls over the picture (under its parent, over it) and starts following the editing.</summary>
		public void Build()
		{
			if (Picture == null || Editing == null)
			{
				return;
			}
			layer = Ui.Stretch(Ui.Node("Encounter", Picture.transform.parent));
			layer.SetSiblingIndex(Picture.transform.GetSiblingIndex() + 1);
			BuildTools();
			BuildBottom();
			pointerName = NameChip("Pointer name");
			pickedOverName = NameChip("Picked name");
			if (Stage != null)
			{
				Stage.Overhead = Overhead;
			}
			Editing.Changed -= Edited;
			Editing.Changed += Edited;
			Refresh();
		}

		private void OnDestroy()
		{
			if (Editing != null)
			{
				Editing.Changed -= Edited;
			}
			if (Stage != null && Stage.Overhead == (Func<StageActor, float?>)Overhead)
			{
				Stage.Overhead = null;
			}
		}

		private void BuildTools()
		{
			FlowLayout row = SentenceView.Flow(layer, "Stage tools");
			row.wordGap = 6f;
			row.lineGap = 4f;
			tools = (RectTransform)row.transform;
			tools.anchorMin = new Vector2(0f, 1f);
			tools.anchorMax = new Vector2(0f, 1f);
			tools.pivot = new Vector2(0f, 1f);
			tools.anchoredPosition = new Vector2(8f, -6f);
			ContentSizeFitter fit = row.gameObject.AddComponent<ContentSizeFitter>();
			fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			addEnemy = OverButton(tools, StudioText.Get("encounter.add_enemy"), () => PickUnit(false), "Add enemy");
			addAlly = OverButton(tools, StudioText.Get("encounter.add_ally"), () => PickUnit(true), "Add ally");
			addRock = OverButton(tools, StudioText.Get("encounter.add_rock"), AddRock, "Add rock");
			Ui.Tooltip(addEnemy, () => WhyNot(Editing.Setup.WhyNotAdd(false)));
			Ui.Tooltip(addAlly, () => WhyNot(Editing.Setup.WhyNotAdd(true)));
			Ui.Tooltip(addRock, () => WhyNot(Editing.Setup.WhyNotAddRock()));
			OverButton(tools, StudioText.Get("encounter.reset"), Reset, "Reset the stage");
			UiAnchors.Register("stage.tools", tools);
		}

		private void BuildBottom()
		{
			VerticalLayoutGroup column = Ui.Column(layer, 4f, null, "Stage bottom");
			bottom = (RectTransform)column.transform;
			bottom.anchorMin = Vector2.zero;
			bottom.anchorMax = Vector2.zero;
			bottom.pivot = Vector2.zero;
			bottom.anchoredPosition = new Vector2(8f, 6f);
			column.childForceExpandWidth = false;
			column.childAlignment = TextAnchor.LowerLeft;
			ContentSizeFitter fit = column.gameObject.AddComponent<ContentSizeFitter>();
			fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			Image saidBack = Ui.Image(bottom, "card", null, "Stage says");
			saidBack.color = new Color(1f, 1f, 1f, 0.96f);
			saidBox = saidBack.rectTransform;
			HorizontalLayoutGroup saidRow = saidBack.gameObject.AddComponent<HorizontalLayoutGroup>();
			saidRow.padding = Ui.Pad(10, 12, 5, 6);
			saidRow.spacing = 6f;
			saidRow.childAlignment = TextAnchor.MiddleLeft;
			saidRow.childControlWidth = true;
			saidRow.childControlHeight = true;
			saidRow.childForceExpandWidth = false;
			saidCross = Ui.Image(saidBox, "icon_cross", StudioTheme.Current.ColorOf("error"), "Refused");
			Ui.Size(saidCross, 14f, 14f);
			said = Ui.Text(saidBox, "", OverSize, false, "text", TextAlignmentOptions.MidlineLeft);
			said.enableWordWrapping = true;
			saidBox.gameObject.SetActive(false);
			Image barBack = Ui.Image(layer, "card", null, "Picked unit");
			barBack.color = new Color(1f, 1f, 1f, 0.96f);
			pickedBar = barBack.rectTransform;
			pickedBar.anchorMin = new Vector2(0f, 1f);
			pickedBar.anchorMax = new Vector2(0f, 1f);
			pickedBar.pivot = new Vector2(0f, 1f);
			pickedBar.anchoredPosition = new Vector2(8f, -6f);
			ContentSizeFitter barFit = barBack.gameObject.AddComponent<ContentSizeFitter>();
			barFit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
			barFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			FlowLayout bar = barBack.gameObject.AddComponent<FlowLayout>();
			bar.padding = Ui.Pad(10, 6, 4, 4);
			bar.wordGap = 8f;
			bar.lineGap = 4f;
			bar.childAlignment = TextAnchor.UpperLeft;
			pickedName = Ui.Text(pickedBar, "", OverSize, true, "text", TextAlignmentOptions.MidlineLeft);
			pickedName.enableWordWrapping = false;
			pickedSide = Ui.Text(pickedBar, "", OverSize, false, "muted", TextAlignmentOptions.MidlineLeft);
			pickedSide.enableWordWrapping = false;
			sideButton = OverButton(pickedBar, StudioText.Get("encounter.change_side"), ChangeSide, "Change side");
			offButton = OverButton(pickedBar, StudioText.Get("encounter.take_off"), TakeOff, "Take off");
			pickedBar.gameObject.SetActive(false);
			UiAnchors.Register("stage.picked", pickedBar);
		}

		private static ThemedButton OverButton(Transform parent, string text, Action click, string name)
		{
			ThemedButton button = WorkbenchUi.Small(parent, text, click, ButtonKind.Plain, 40f, 32f);
			button.name = name;
			button.label.fontSize = OverSize;
			LayoutElement size = button.GetComponent<LayoutElement>();
			float wide = Mathf.Max(40f, button.label.preferredWidth + 24f);
			size.minWidth = wide;
			size.preferredWidth = wide;
			return button;
		}

		private TextMeshProUGUI NameChip(string name)
		{
			Image back = Ui.Image(layer, "card", null, name);
			back.color = new Color(1f, 1f, 1f, 0.94f);
			back.raycastTarget = false;
			RectTransform rect = back.rectTransform;
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.zero;
			rect.pivot = new Vector2(0.5f, 0f);
			HorizontalLayoutGroup row = back.gameObject.AddComponent<HorizontalLayoutGroup>();
			row.padding = Ui.Pad(8, 8, 2, 4);
			row.childControlWidth = true;
			row.childControlHeight = true;
			ContentSizeFitter fit = back.gameObject.AddComponent<ContentSizeFitter>();
			fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			TextMeshProUGUI text = Ui.Text(back.transform, "", OverSize - 1f, true, "text", TextAlignmentOptions.Midline);
			text.enableWordWrapping = false;
			text.raycastTarget = false;
			CanvasGroup group = back.gameObject.AddComponent<CanvasGroup>();
			group.blocksRaycasts = false;
			back.gameObject.SetActive(false);
			return text;
		}

		/// <summary>Adds a button of the screen's own at the end of the buttons over the stage.</summary>
		public ThemedButton AddTool(string text, Action click, string name)
		{
			if (tools == null)
			{
				return null;
			}
			ThemedButton button = OverButton(tools, text, click, name);
			RefreshControls();
			return button;
		}

		/// <summary>Gives a button over the stage (by its name) other words.</summary>
		public void Relabel(string name, string text)
		{
			ThemedButton button = tools != null ? tools.GetComponentsInChildren<ThemedButton>(true).FirstOrDefault(b => b.name == name) : null;
			if (button == null)
			{
				return;
			}
			button.label.text = text;
			LayoutElement size = button.GetComponent<LayoutElement>();
			float wide = Mathf.Max(40f, button.label.preferredWidth + 24f);
			size.minWidth = wide;
			size.preferredWidth = wide;
			RefreshControls();
		}

		/// <summary>Opens the picker of units to add on a side (the game's and the open mods'); a cast playing plays on behind it (only adding a unit cuts it short, Add), so a picker cancelled leaves the stage as it was.</summary>
		public void PickUnit(bool ally)
		{
			string problem = Editing.Setup.WhyNotAdd(ally);
			if (problem != null)
			{
				Refuse(problem, null, null);
				return;
			}
			if (App == null || Choices == null)
			{
				return;
			}
			string caster = CasterName?.Invoke() ?? "";
			App.ShowDialog(new CataloguePicker(ally ? StudioText.Get("encounter.picker.ally_title") : StudioText.Get("encounter.picker.enemy_title"), ally ? StudioText.Get("encounter.picker.ally_intro", ("caster", caster)) : StudioText.Get("encounter.picker.enemy_intro", ("caster", caster)), Choices(), item => Add(item.Id, ally)));
		}

		/// <summary>Adds a unit on a side (as the picker does); why not (SetupProblems), or null.</summary>
		public string Add(string unitId, bool ally)
		{
			StopCast();
			addingUnit = true;
			string problem = Editing.Add(unitId, ally);
			addingUnit = false;
			if (problem == null)
			{
				StudioEvents.Raise("stage.unit_added", ("unit", unitId), ("side", ally ? "ally" : "enemy"));
			}
			return problem;
		}

		/// <summary>Adds a rock near the caster.</summary>
		public void AddRock()
		{
			StopCast();
			Editing.AddRock();
		}

		/// <summary>Puts the setup back to its start.</summary>
		public void Reset()
		{
			StopCast();
			ResetSetup?.Invoke();
		}

		/// <summary>Puts the unit picked on the other side.</summary>
		public void ChangeSide()
		{
			StopCast();
			if (Editing.Picked != null)
			{
				Editing.ChangeSide(Editing.Picked);
			}
		}

		/// <summary>Takes the unit or rock picked off.</summary>
		public void TakeOff()
		{
			StopCast();
			removedName = Editing.Picked != null ? Name(Editing.Picked) : null;
			Editing.TakeOffPicked();
		}

		private void StopCast()
		{
			if (Playing != null && Playing())
			{
				StopPlaying?.Invoke();
			}
		}

		private SetupUnit movedUnit;

		private bool addingUnit;

		private string removedName;

		private void Edited(string change)
		{
			Refresh();
			string caster = CasterName?.Invoke() ?? Editing.Setup.Caster.unit;
			switch (change)
			{
				case EncounterChanges.Picked:
					saidStays = true;
					Hide();
					Said?.Invoke(Editing.PickedRock.HasValue ? StudioText.Get("encounter.picked_rock") : StudioText.Get("encounter.picked", ("unit", Name(Editing.Picked))), false);
					break;
				case EncounterChanges.LetGo:
					if (saidStays)
					{
						Hush();
					}
					break;
				case EncounterChanges.Refused:
					SetupUnit standing = Editing.RefusedHex.HasValue ? Editing.Setup.At(Editing.RefusedHex.Value) : null;
					Refuse(Editing.Refusal, Editing.Refused ?? (Editing.Refusal == SetupProblems.Blocked || Editing.Refusal == SetupProblems.Taken ? movedUnit : null), standing);
					break;
				case EncounterChanges.Moved:
					saidStays = false;
					Say(StageSetupWords.Done(change, Editing.Setup, Editing.Setup.Has(movedUnit) ? movedUnit : null, Editing.Setup.Has(movedUnit) ? Name(movedUnit) : null, caster), false);
					break;
				case EncounterChanges.Added:
					SetupUnit added = addingUnit ? Editing.Setup.Units.LastOrDefault() : null;
					Say(StageSetupWords.Done(change, Editing.Setup, added, added != null ? Name(added) : null, caster), false);
					break;
				case EncounterChanges.Removed:
					saidStays = false;
					Say(StageSetupWords.Done(change, Editing.Setup, null, removedName, caster), false);
					break;
				case EncounterChanges.Side:
					Say(StageSetupWords.Done(change, Editing.Setup, Editing.Picked, Name(Editing.Picked), caster), false);
					saidStays = false;
					break;
				case EncounterChanges.Reset:
					saidStays = false;
					Say(StageSetupWords.Done(change, Editing.Setup, null, null, caster), false);
					break;
			}
			if (change != EncounterChanges.Picked)
			{
				movedUnit = null;
			}
			AfterChange?.Invoke(change);
		}

		/// <summary>Why an add button over the stage does nothing now, in words (its tooltip while it is muted), or null.</summary>
		private string WhyNot(string problem)
		{
			return problem == null || Editing == null ? null : StageSetupWords.Refusal(problem, null, null, CasterName?.Invoke());
		}

		private void Refuse(string problem, SetupUnit unit, SetupUnit standing)
		{
			saidStays = false;
			Say(StageSetupWords.Refusal(problem, unit != null ? Name(unit) : null, standing != null ? Name(standing) : null, CasterName?.Invoke()), true);
		}

		/// <summary>Says something over the stage's bottom (with a cross when it is a refusal) for SaySeconds; Said hears it too.</summary>
		public void Say(string text, bool refusal)
		{
			if (string.IsNullOrEmpty(text))
			{
				return;
			}
			Said?.Invoke(text, refusal);
			if (saidBox == null || !ShowSaying)
			{
				return;
			}
			said.text = text;
			saidCross.gameObject.SetActive(refusal);
			saidBox.gameObject.SetActive(true);
			saidUntil = Time.unscaledTime + SaySeconds;
			LayoutElement size = Ui.Size(said);
			float room = Mathf.Max(160f, layer.rect.width - 60f);
			float wide = Mathf.Min(room, said.GetPreferredValues(text).x + 2f);
			size.preferredWidth = wide;
			size.preferredHeight = said.GetPreferredValues(text, wide, 0f).y;
		}

		/// <summary>Takes away what the stage says over its bottom (the picked unit's bar says enough).</summary>
		private void Hide()
		{
			if (saidBox != null)
			{
				saidBox.gameObject.SetActive(false);
			}
		}

		private void Hush()
		{
			if (saidStays)
			{
				Hushed?.Invoke();
			}
			saidStays = false;
			if (saidBox != null)
			{
				saidBox.gameObject.SetActive(false);
			}
		}

		private string Name(SetupUnit unit)
		{
			return unit == null ? null : NameOf?.Invoke(unit) ?? unit.unit;
		}

		/// <summary>Draws the setup as it is (SetupActors.Sync), rings the picked unit and the one pointed at, and brings the controls up to date (the add buttons muted on a full side, the picked unit's bar, the numbers at the units' feet).</summary>
		public void Refresh()
		{
			if (Stage != null && Actors != null)
			{
				Actors.Setup = Editing.Setup;
				if (dragging == null && !draggingRock.HasValue)
				{
					Actors.Sync();
					Stage.SetMarks(null);
					lastMouse = new Vector3(-1f, -1f, -1f);
				}
			}
			RefreshControls();
			RefreshBadges(true);
			Ring();
			drawnVersion = Editing.Setup.Version;
		}

		private void RefreshControls()
		{
			if (tools == null)
			{
				return;
			}
			Mute(addEnemy, Editing.Setup.WhyNotAdd(false) != null);
			Mute(addAlly, Editing.Setup.WhyNotAdd(true) != null);
			Mute(addRock, Editing.Setup.WhyNotAddRock() != null);
			SetupUnit picked = Editing.Picked;
			bool rock = Editing.PickedRock.HasValue;
			pickedBar.gameObject.SetActive(picked != null || rock);
			tools.gameObject.SetActive(picked == null && !rock);
			if (picked != null || rock)
			{
				string caster = WorkbenchUi.ShortName(pickedSide, CasterName?.Invoke() ?? Editing.Setup.Caster.unit, PickedNameMost);
				pickedName.text = rock ? StudioText.Get("encounter.rock") : WorkbenchUi.ShortName(pickedName, Name(picked), PickedNameMost);
				pickedSide.text = rock ? StudioText.Get("encounter.rock_note") : StageSetupWords.Side(Editing.Setup, picked, caster);
				bool caster0 = picked != null && Editing.Setup.IsCaster(picked);
				sideButton.gameObject.SetActive(!rock && !caster0);
				offButton.gameObject.SetActive(!caster0);
				Hug(pickedBar, Room);
			}
			GiveWay(Room);
			Hug(tools, Room);
			hugged = Room;
		}

		/// <summary>With ToolsGiveWay, keeps the buttons over the stage to one row of a width while it can without cutting a word: each as wide as its words while they fit, else every label a little smaller (down to ToolLeastSize, all the same size); when even that is too wide, every button as wide as its words at their own size, wrapping onto a second line (the frame keeps the units clear of it, TopPixels).</summary>
		private void GiveWay(float room)
		{
			if (!ToolsGiveWay || tools == null)
			{
				return;
			}
			FlowLayout flow = tools.GetComponent<FlowLayout>();
			List<ThemedButton> buttons = tools.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.GetComponent<ThemedButton>()).Where(b => b != null).ToList();
			if (buttons.Count == 0)
			{
				return;
			}
			float gaps = (flow != null ? flow.padding.horizontal + flow.wordGap * (buttons.Count - 1) : 0f) + 6f + ToolPad * buttons.Count;
			List<float> words = buttons.Select(b => b.label.GetPreferredValues(b.label.text).x * OverSize / Mathf.Max(1f, b.label.fontSize)).ToList();
			float size = OverSize;
			if (words.Sum() + gaps > room)
			{
				size = Mathf.Floor(OverSize * (room - gaps) / Mathf.Max(1f, words.Sum()) * 4f) / 4f;
				size = size >= ToolLeastSize ? Mathf.Min(size, OverSize) : OverSize;
			}
			for (int i = 0; i < buttons.Count; i++)
			{
				float wide = Mathf.Max(40f, Mathf.Ceil(words[i] * size / OverSize) + ToolPad);
				LayoutElement layout = buttons[i].GetComponent<LayoutElement>();
				layout.minWidth = wide;
				layout.preferredWidth = wide;
				buttons[i].label.fontSize = size;
				buttons[i].label.enableAutoSizing = false;
				buttons[i].label.overflowMode = TextOverflowModes.Ellipsis;
			}
		}

		/// <summary>The room a button over the stage keeps beside its words, in canvas units.</summary>
		public const float ToolPad = 24f;

		/// <summary>The smallest text size the buttons over the stage shrink to with ToolsGiveWay before they wrap onto a second line.</summary>
		public const float ToolLeastSize = 14f;

		/// <summary>Gives a flowing row of pieces the width they take on one line, at most room (beyond it they wrap onto more lines).</summary>
		private static void Hug(RectTransform row, float room)
		{
			if (row == null)
			{
				return;
			}
			FlowLayout flow = row.GetComponent<FlowLayout>();
			float total = flow != null ? flow.padding.horizontal : 0f;
			int shown = 0;
			foreach (RectTransform child in row)
			{
				if (!child.gameObject.activeSelf)
				{
					continue;
				}
				total += LayoutUtility.GetPreferredWidth(child) + (shown > 0 && flow != null ? flow.wordGap : 0f);
				shown++;
			}
			LayoutElement size = row.GetComponent<LayoutElement>() ?? row.gameObject.AddComponent<LayoutElement>();
			size.preferredWidth = Mathf.Min(Mathf.Max(40f, room), Mathf.Ceil(total) + 4f);
		}

		private float hugged = -1f;

		/// <summary>The room the rows over the picture may take across it.</summary>
		private float Room => layer != null ? Mathf.Max(120f, layer.rect.width - 16f) : 600f;

		private static void Mute(ThemedButton button, bool muted)
		{
			if (button == null)
			{
				return;
			}
			button.labelColor = StudioTheme.Current.ColorOf(muted ? "disabledText" : "text");
			button.label.color = button.labelColor;
		}

		/// <summary>Rings the picked unit (pulsing) and the one under the pointer (faintly), and each unit in its side's colour but one whose feet a unit standing in front covers (its ring would be drawn over that unit).</summary>
		private void Ring()
		{
			if (Stage == null || Actors == null)
			{
				return;
			}
			Stage.Ring(Actors.Of(Editing.Picked), Actors.Of(pointed));
			Stage.SideRings(Editing.Setup.Units.Where(u => Actors.Of(u) != null && !InFront(Actors.Of(u), (Vector2)Actors.Of(u).transform.position - new Vector2(0f, RulesBoard.HexHeight * RingBelow))).Select(u => (Actors.Of(u), u.ally)));
			SeeThrough();
		}

		/// <summary>How opaque a unit is drawn while its figure covers the body of another unit standing behind it (StudioStage.SeeThroughAlpha); the caster is always drawn whole.</summary>
		public const float SeeThroughAlpha = StudioStage.SeeThroughAlpha;

		/// <summary>Draws see-through each unit whose figure covers the body of a unit standing behind it (StudioStage.SeeThrough), the caster whole.</summary>
		private void SeeThrough()
		{
			StudioStage.SeeThrough(Actors.Drawn.Values, Actors.Of(Editing.Setup.Caster));
		}

		/// <summary>How far up a unit's figure the point lies that a unit standing in front must cover to be drawn see-through (StudioStage.HiddenAt).</summary>
		public const float HiddenAt = StudioStage.HiddenAt;

		/// <summary>The numbers at the units' feet: made for the units the setup has (the caster has none), coloured as the screen says; made again when the units changed (rebuild).</summary>
		public void RefreshBadges(bool rebuild = false)
		{
			if (layer == null)
			{
				return;
			}
			List<SetupUnit> others = Editing.Setup.Others.ToList();
			if (rebuild || badges.Count != others.Count || others.Any(u => !badges.ContainsKey(u)))
			{
				foreach ((Image back, TextMeshProUGUI number, Image cross) badge in badges.Values)
				{
					if (badge.back != null)
					{
						if (Application.isPlaying)
						{
							Destroy(badge.back.gameObject);
						}
						else
						{
							DestroyImmediate(badge.back.gameObject);
						}
					}
				}
				badges.Clear();
				foreach (SetupUnit unit in others)
				{
					badges[unit] = Badge();
				}
			}
			foreach (KeyValuePair<SetupUnit, (Image back, TextMeshProUGUI number, Image cross)> badge in badges)
			{
				int number = NumberOf?.Invoke(badge.Key) ?? 0;
				string role = BadgeRole?.Invoke(badge.Key);
				bool cross = BadgeCross?.Invoke(badge.Key) ?? false;
				bool shown = number > 0 || role != null && MarkUnnumbered || cross;
				badge.Value.back.gameObject.SetActive(shown);
				if (!shown)
				{
					continue;
				}
				Color color = StudioTheme.Current.ColorOf(role ?? "shade");
				color.a = 0.95f;
				badge.Value.back.color = color;
				badge.Value.number.text = number > 0 ? number.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
				badge.Value.number.gameObject.SetActive(number > 0);
				badge.Value.cross.gameObject.SetActive(cross);
				RectTransform face = badge.Value.back.rectTransform;
				bool mark = number <= 0 && !cross;
				face.sizeDelta = new Vector2(face.sizeDelta.x, mark ? BadgeMark : 20f);
				HorizontalLayoutGroup inside = badge.Value.back.GetComponent<HorizontalLayoutGroup>();
				if (inside != null)
				{
					inside.padding = mark ? Ui.Pad((int)(BadgeMark / 2f), (int)(BadgeMark / 2f), 0, 0) : Ui.Pad(6, 6, 1, 1);
				}
				Color words = StudioTheme.Current.ColorOf(role == null && badge.Key.ally ? "ok" : Ui.TextOn(color));
				badge.Value.number.color = words;
				badge.Value.cross.color = words;
			}
			PlaceBadges();
			OverlaysOnTop();
		}

		/// <summary>Keeps the buttons, the picked unit's bar, what the stage says and the names over the numbers at the units' feet.</summary>
		private void OverlaysOnTop()
		{
			tools?.SetAsLastSibling();
			pickedBar?.SetAsLastSibling();
			bottom?.SetAsLastSibling();
			pointerName?.transform.parent.SetAsLastSibling();
			pickedOverName?.transform.parent.SetAsLastSibling();
		}

		private (Image, TextMeshProUGUI, Image) Badge()
		{
			Image back = Ui.Fill(layer, "shade", 0.95f, "Badge");
			back.raycastTarget = false;
			RectTransform rect = back.rectTransform;
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.sizeDelta = new Vector2(24f, 20f);
			HorizontalLayoutGroup inside = back.gameObject.AddComponent<HorizontalLayoutGroup>();
			inside.padding = Ui.Pad(6, 6, 1, 1);
			inside.spacing = 3f;
			inside.childAlignment = TextAnchor.MiddleCenter;
			inside.childControlWidth = true;
			inside.childControlHeight = true;
			inside.childForceExpandWidth = false;
			ContentSizeFitter fit = back.gameObject.AddComponent<ContentSizeFitter>();
			fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
			TextMeshProUGUI number = Ui.Text(rect, "", 14f, true, "onBackground", TextAlignmentOptions.Center);
			number.enableWordWrapping = false;
			number.raycastTarget = false;
			Image cross = Ui.Image(rect, "icon_cross", Color.white, "Can't reach");
			Ui.Size(cross, 12f, 12f);
			cross.raycastTarget = false;
			cross.gameObject.SetActive(false);
			return (back, number, cross);
		}

		/// <summary>Puts each number at its unit's feet (on the other side when a unit in front covers it), sized with the hexes and faded as it is covered; hidden until the stage's picture shows its unit (StageActor.InPicture: a unit made again on a switch draws a moment later), so no number shows over an empty hex.</summary>
		private void PlaceBadges()
		{
			if (Stage == null || Actors == null)
			{
				return;
			}
			foreach (KeyValuePair<SetupUnit, (Image back, TextMeshProUGUI number, Image cross)> badge in badges)
			{
				StageActor actor = Actors.Of(badge.Key);
				if (badge.Value.back == null)
				{
					continue;
				}
				Vector2 spot = actor != null ? (Vector2)actor.transform.position : Stage.Center(badge.Key.hex);
				Vector2 world = StudioStage.BadgeSpot(spot);
				int covered = actor != null ? Covered(actor, world) : 0;
				if (covered > 0)
				{
					Vector2 other = spot + new Vector2(spot.x - world.x, world.y - spot.y);
					int there = Covered(actor, other);
					if (there < covered)
					{
						world = other;
						covered = there;
					}
				}
				Vector2 at = Stage.ViewportOf(world);
				RectTransform rect = badge.Value.back.rectTransform;
				rect.anchorMin = at;
				rect.anchorMax = at;
				rect.anchoredPosition = Vector2.zero;
				float scale = BadgeScale;
				if (!Mathf.Approximately(rect.localScale.x, scale))
				{
					rect.localScale = new Vector3(scale, scale, 1f);
				}
				CanvasGroup fade = badge.Value.back.GetComponent<CanvasGroup>();
				if (fade == null)
				{
					fade = badge.Value.back.gameObject.AddComponent<CanvasGroup>();
				}
				float alpha = actor != null && !actor.InPicture ? 0f : covered >= 2 ? BadgeBehind : covered == 1 ? BadgeOverBar : 1f;
				if (!Mathf.Approximately(fade.alpha, alpha))
				{
					fade.alpha = alpha;
				}
			}
		}

		/// <summary>How large the numbers at the units' feet are drawn: full size while a hex shows at least HexAtReference canvas units wide, smaller with the hexes when the stage is zoomed out to show many units (never under BadgeLeast), so a number never covers its unit.</summary>
		public float BadgeScale
		{
			get
			{
				if (Stage == null || layer == null || layer.rect.width <= 0f)
				{
					return 1f;
				}
				Vector2 centre = Stage.Center(new BoardHex(0, 0));
				float across = (Stage.ViewportOf(centre + new Vector2(Mathf.Abs(RulesBoard.Pitch.x), 0f)).x - Stage.ViewportOf(centre).x) * layer.rect.width;
				return Mathf.Clamp(across / HexAtReference, BadgeLeast, 1f);
			}
		}

		/// <summary>The smallest the numbers at the units' feet are drawn, as a share of their size.</summary>
		public const float BadgeLeast = 0.6f;

		/// <summary>How often the rings are put round the units again, in seconds (a unit's figure is known only once it has drawn standing, so which rings a unit in front covers can change after the units are drawn).</summary>
		public const float RingSeconds = 0.5f;

		private float ringAgain;

		/// <summary>How far under a unit's feet its side's ring reaches, in hex heights: a unit standing in front whose figure covers that point would have the ring drawn over it, so the ring is left off.</summary>
		public const float RingBelow = 0.2f;

		/// <summary>How opaque a unit's number is drawn when a unit standing in front of it covers both of its places (low on the left of its hex, else low on the right) with its figure: faint, so it doesn't seem to be worn by the unit in front.</summary>
		public const float BadgeBehind = 0.3f;

		/// <summary>How opaque a unit's number is drawn when the health bar of a unit standing in front of it (shown while a cast plays) covers both of its places, but no figure does: dimmed, so the bar reads, and the number still can.</summary>
		public const float BadgeOverBar = 0.6f;

		/// <summary>How much of a unit's place its number covers round where it is put, in units of the drawing's plane (half its width), for whether a health bar covers it.</summary>
		public const float BadgeHalf = 0.1f;

		/// <summary>How much a place of a unit's number is covered by the units standing in front of it: 2 by a figure (InFront), 1 by a health bar shown over one (StageBar: Lift over where it stands, its width and height), else 0.</summary>
		private int Covered(StageActor actor, Vector2 point)
		{
			if (InFront(actor, point))
			{
				return 2;
			}
			float y = actor.transform.position.y;
			foreach (KeyValuePair<StageActor, StageBar> shown in Stage.Bars)
			{
				StageActor other = shown.Key;
				if (other == null || shown.Value == null || other == actor || other.transform.position.y >= y - 0.01f)
				{
					continue;
				}
				Vector3 bar = shown.Value.transform.position;
				if (point.x + BadgeHalf >= bar.x && point.x - BadgeHalf <= bar.x + StageBar.Width && point.y + BadgeHalf >= bar.y - 0.02f && point.y - BadgeHalf <= bar.y + StageBar.Height + 0.02f)
				{
					return 1;
				}
			}
			return 0;
		}

		/// <summary>Whether a point of the drawing's plane lies on the figure of a unit standing in front of an actor (on a lower row, drawn over it).</summary>
		private bool InFront(StageActor actor, Vector2 point)
		{
			if (Actors == null)
			{
				return false;
			}
			float y = actor.transform.position.y;
			foreach (StageActor other in Actors.Drawn.Values)
			{
				if (other == null || other == actor || other.transform.position.y >= y - 0.01f)
				{
					continue;
				}
				Bounds figure = other.Figure();
				if (point.x >= figure.min.x && point.x <= figure.max.x && point.y >= figure.min.y && point.y <= figure.max.y)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>The badge at a unit's feet, for checks (null when it has none).</summary>
		public Image BadgeOf(SetupUnit unit)
		{
			return unit != null && badges.TryGetValue(unit, out (Image back, TextMeshProUGUI number, Image cross) badge) ? badge.back : null;
		}

		private bool Over(Vector2 screen, Camera eye)
		{
			return Picture != null && RectTransformUtility.RectangleContainsScreenPoint(Picture.rectTransform, screen, eye);
		}

		private StagePick? PickAt(Vector2 screen, Camera eye)
		{
			if (Stage == null || Picture == null)
			{
				return null;
			}
			Vector2? viewport = StudioStage.ViewportPoint(Picture.rectTransform, screen, eye);
			return viewport.HasValue ? Stage.Pick(viewport.Value) : (StagePick?)null;
		}

		private SetupUnit UnitAt(StagePick pick)
		{
			SetupUnit unit = Actors?.UnitOf(Nearest(pick) ?? pick.actor);
			if (unit == null && pick.onBoard && pick.rock == null)
			{
				unit = Editing.Setup.At(pick.hex);
			}
			return unit;
		}

		/// <summary>Of the units drawn under a point, the one standing nearest it across (by half hexes), so a unit beside a wide figure drawn over it is picked where it stands; among those standing as near, the one in front, unless it is drawn see-through (SeeThrough) and the point is on the figure of one behind it, which then shows and is picked; null when none is under the point.</summary>
		private StageActor Nearest(StagePick pick)
		{
			if (Actors == null)
			{
				return null;
			}
			float half = Mathf.Max(0.01f, Mathf.Abs(RulesBoard.Pitch.x) / 2f);
			List<(StageActor actor, float across)> under = new List<(StageActor, float)>();
			foreach (StageActor actor in Actors.Drawn.Values)
			{
				if (actor != null && Holds(actor.Drawn(), pick.point))
				{
					under.Add((actor, Mathf.Round(Mathf.Abs(pick.point.x - actor.transform.position.x) / half)));
				}
			}
			if (under.Count == 0)
			{
				return null;
			}
			float least = under.Min(u => u.across);
			List<StageActor> nearest = under.Where(u => Mathf.Approximately(u.across, least)).Select(u => u.actor).OrderBy(a => a.transform.position.y).ToList();
			StageActor front = nearest[0];
			if (front.Opacity < 1f)
			{
				StageActor behind = nearest.Skip(1).Where(a => Holds(a.Figure(), pick.point)).OrderBy(a => a.Figure().size.x * a.Figure().size.y).FirstOrDefault();
				if (behind != null)
				{
					return behind;
				}
			}
			return front;
		}

		private static bool Holds(Bounds bounds, Vector2 point)
		{
			return point.x >= bounds.min.x && point.x <= bounds.max.x && point.y >= bounds.min.y && point.y <= bounds.max.y;
		}

		/// <summary>A press on the stage stops a cast playing and notes what is under it (a drag may follow).</summary>
		public void OnPointerDown(PointerEventData eventData)
		{
			StopCast();
			StagePick? pick = PickAt(eventData.position, eventData.pressEventCamera);
			pressed = pick ?? default;
		}

		/// <summary>A drag from a unit or a rock picks it up and carries it with the pointer.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			if (Stage == null)
			{
				return;
			}
			SetupUnit unit = UnitAt(pressed);
			StagePick? now = PickAt(eventData.position, eventData.pressEventCamera);
			Vector2 point = now?.point ?? pressed.point;
			if (unit != null && Actors.Of(unit) != null)
			{
				dragging = unit;
				grab = (Vector2)Actors.Of(unit).transform.position - pressed.point;
				Editing.Pick(unit);
			}
			else if (pressed.rock != null)
			{
				draggingRock = pressed.rock.Hex;
				grab = (Vector2)pressed.rock.transform.position - pressed.point;
				Editing.PickRock(pressed.rock.Hex);
			}
			OnDrag(eventData);
		}

		/// <summary>The unit or rock dragged follows the pointer, the hex under it lit where it can go and red where it can't.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			if (dragging == null && !draggingRock.HasValue || Stage == null)
			{
				return;
			}
			StagePick? pick = PickAt(eventData.position, eventData.pressEventCamera);
			if (!pick.HasValue)
			{
				Stage.SetMarks(null);
				return;
			}
			Vector2 at = pick.Value.point + grab;
			if (dragging != null)
			{
				Actors.Of(dragging)?.DrawAt(at);
			}
			else if (Stage.Rocks.TryGetValue(draggingRock.Value, out StageRock rock) && rock != null)
			{
				rock.DrawAt(at);
			}
			Mark(pick.Value.onBoard ? pick.Value.hex : (BoardHex?)null);
		}

		/// <summary>The drop: the unit or rock dragged goes to the hex under the pointer when it can, else back where it stood with the reason said.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			if (dragging == null && !draggingRock.HasValue)
			{
				return;
			}
			SetupUnit unit = dragging;
			BoardHex? rock = draggingRock;
			dragging = null;
			draggingRock = null;
			Stage?.SetMarks(null);
			StagePick? pick = PickAt(eventData.position, eventData.pressEventCamera);
			BoardHex? hex = pick.HasValue && pick.Value.onBoard ? pick.Value.hex : (BoardHex?)null;
			movedUnit = unit;
			if (!hex.HasValue)
			{
				Editing.LetGo();
				Refresh();
				return;
			}
			if (unit != null)
			{
				if (Editing.Drop(unit, hex.Value) != null)
				{
					Refresh();
				}
			}
			else if (Editing.DropRock(rock.Value, hex.Value) != null)
			{
				Refresh();
			}
		}

		/// <summary>A click (not a drag): on a unit picks it up (again: lets go), on a free hex moves what is picked there or does the screen's own, off the board lets go.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (eventData.dragging || Stage == null)
			{
				return;
			}
			StagePick? pick = PickAt(eventData.position, eventData.pressEventCamera);
			if (!pick.HasValue)
			{
				Editing.LetGo();
				return;
			}
			ClickAt(pick.Value);
		}

		/// <summary>What a click on the stage does at what is under it (OnPointerClick's work, for checks).</summary>
		public void ClickAt(StagePick pick)
		{
			SetupUnit unit = UnitAt(pick);
			movedUnit = Editing.Picked;
			Editing.Click(unit, pick.onBoard ? pick.hex : (BoardHex?)null, pick.rock != null ? pick.rock.Hex : (BoardHex?)null);
		}

		/// <summary>Clicks a hex of the board, as a click on the picture there does (the unit or rock on it, else the hex).</summary>
		public void ClickHex(BoardHex hex)
		{
			if (Stage == null)
			{
				movedUnit = Editing.Picked;
				Editing.Click(Editing.Setup.At(hex), hex, Editing.Setup.HasRock(hex) ? hex : (BoardHex?)null);
				return;
			}
			StagePick pick = new StagePick { onBoard = RulesBoard.Contains(hex), hex = hex, actor = Actors?.Of(Editing.Setup.At(hex)), rock = Stage.Rocks.TryGetValue(hex, out StageRock rock) ? rock : null, point = Stage.Center(hex) };
			ClickAt(pick);
		}

		/// <summary>Drags a unit to a hex, as a drag on the picture does (for checks); why not (SetupProblems), or null.</summary>
		public string DragTo(SetupUnit unit, BoardHex hex)
		{
			StopCast();
			movedUnit = unit;
			Editing.Pick(unit);
			string problem = Editing.Drop(unit, hex);
			if (problem != null)
			{
				Refresh();
			}
			return problem;
		}

		/// <summary>Shows a unit being dragged over a hex, as mid-drag (for pictures of it): picked, drawn there and the hex marked; EndShowDrag puts it back.</summary>
		public void ShowDrag(SetupUnit unit, BoardHex over)
		{
			if (Stage == null || Actors?.Of(unit) == null)
			{
				return;
			}
			Editing.Pick(unit);
			dragging = unit;
			Actors.Of(unit).DrawAt(Stage.Center(over) + new Vector2(0.08f, 0.1f));
			Mark(over);
		}

		/// <summary>Ends a drag shown by ShowDrag, the unit back where it stands and let go.</summary>
		public void EndShowDrag()
		{
			dragging = null;
			Stage?.SetMarks(null);
			Editing.LetGo();
			Refresh();
		}

		private void Mark(BoardHex? hex)
		{
			string mark = Editing.MarkFor(hex, dragging, draggingRock);
			Stage.SetMarks(mark == null || !hex.HasValue ? null : new Dictionary<BoardHex, string> { { hex.Value, mark } });
		}

		private void Update()
		{
			if (Editing == null || Stage == null)
			{
				return;
			}
			if (drawnVersion != Editing.Setup.Version)
			{
				Refresh();
			}
			if (Actors != null && (Actors.Drawn.Count != sided || Time.unscaledTime >= ringAgain))
			{
				sided = Actors.Drawn.Count;
				ringAgain = Time.unscaledTime + RingSeconds;
				Ring();
			}
			Keys();
			Hover();
			if (saidBox != null && saidBox.gameObject.activeSelf && !saidStays && Time.unscaledTime > saidUntil)
			{
				saidBox.gameObject.SetActive(false);
			}
			if (saidStays && Editing.Picked == null && !Editing.PickedRock.HasValue)
			{
				Hush();
			}
		}

		private void Keys()
		{
			if (!Application.isPlaying || App != null && App.Dialog != null || FilePicker.HoldsKeys)
			{
				return;
			}
			GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField typing = selected != null ? selected.GetComponent<TMP_InputField>() : null;
			if (typing != null && typing.isFocused)
			{
				return;
			}
			if (Input.GetKeyDown(KeyCode.Escape))
			{
				Editing.LetGo();
			}
			else if ((Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace)) && (Editing.Picked != null && !Editing.Setup.IsCaster(Editing.Picked) || Editing.PickedRock.HasValue))
			{
				TakeOff();
			}
		}

		private void Hover()
		{
			if (!Application.isPlaying || dragging != null || draggingRock.HasValue)
			{
				return;
			}
			Vector3 mouse = Input.mousePosition;
			if (mouse == lastMouse)
			{
				return;
			}
			lastMouse = mouse;
			SetupUnit was = pointed;
			pointed = null;
			if (Over(mouse, null) && (App == null || App.Dialog == null))
			{
				StagePick? pick = PickAt(mouse, null);
				if (pick.HasValue)
				{
					pointed = UnitAt(pick.Value);
					Mark(pick.Value.onBoard && pointed == null && pick.Value.rock == null ? pick.Value.hex : (BoardHex?)null);
				}
			}
			else
			{
				Stage.SetMarks(null);
			}
			if (was != pointed)
			{
				Ring();
			}
		}

		private void LateUpdate()
		{
			if (Stage == null || layer == null)
			{
				return;
			}
			PlaceBadges();
			if (Mathf.Abs(hugged - Room) > 1f)
			{
				RefreshControls();
			}
			Hug(tools, Room);
			Hug(pickedBar, Room);
			float top = TopPixels;
			if (Reframe != null && Mathf.Abs(top - framedTop) > ReframeStep * CanvasScale)
			{
				bool first = framedTop < 0f;
				framedTop = top;
				if (!first)
				{
					Reframe();
				}
			}
			Chip(pickedOverName, Editing.Picked);
			Chip(pointerName, pointed != null && pointed != Editing.Picked && dragging == null ? pointed : null);
		}

		/// <summary>The gap between a unit's name and what it sits over or under (its health bar's room, or its hex), in canvas units.</summary>
		public const float NameGap = 3f;

		private readonly Dictionary<TextMeshProUGUI, (StageActor actor, float top)> overheads = new Dictionary<TextMeshProUGUI, (StageActor, float)>();

		/// <summary>The highest point on the drawing's plane a name laid over an actor's head covers now (StudioStage.Overhead), or null when no name is over it (none shown, or one put under its hex).</summary>
		private float? Overhead(StageActor actor)
		{
			float? top = null;
			foreach ((StageActor over, float at) in overheads.Values)
			{
				if (over == actor)
				{
					top = top.HasValue ? Mathf.Max(top.Value, at) : at;
				}
			}
			return top;
		}

		/// <summary>Where the name of the unit picked is drawn, in the layer's units (from its bottom left), or null when none shows.</summary>
		public Rect? PickedNameArea => Area(pickedOverName);

		/// <summary>How opaque the name of the unit picked is drawn now (FadedName while words lie under it).</summary>
		public float PickedNameAlpha => pickedOverName != null && pickedOverName.transform.parent.GetComponent<CanvasGroup>() != null ? pickedOverName.transform.parent.GetComponent<CanvasGroup>().alpha : 1f;

		/// <summary>Where the name of the unit under the pointer is drawn, in the layer's units (from its bottom left), or null when none shows.</summary>
		public Rect? PointerNameArea => Area(pointerName);

		/// <summary>Where a name chip is drawn, in the layer's units, or null when it is hidden.</summary>
		private static Rect? Area(TextMeshProUGUI chip)
		{
			if (chip == null || !chip.transform.parent.gameObject.activeSelf)
			{
				return null;
			}
			RectTransform place = (RectTransform)chip.transform.parent;
			Vector2 size = place.rect.size * place.localScale.x;
			return new Rect(place.anchoredPosition.x - size.x / 2f, place.anchoredPosition.y, size.x, size.y);
		}

		/// <summary>Where the picked unit's bar over the stage (its name, side and buttons) is drawn, in the layer's units (from its bottom left), or null when none shows.</summary>
		public Rect? PickedBarArea => pickedBar != null && pickedBar.gameObject.activeInHierarchy ? InLayer(pickedBar) : (Rect?)null;

		/// <summary>The point of the drawing's plane under a point of the layer (in its units from its bottom left).</summary>
		public Vector2 PlanePoint(Vector2 layerPoint)
		{
			Rect rect = layer.rect;
			return Stage.PointOf(new Vector2(layerPoint.x / Mathf.Max(1f, rect.width), layerPoint.y / Mathf.Max(1f, rect.height)));
		}

		/// <summary>A rect of the drawing's plane (a health bar's area) as the layer's units draw it over the stage's picture (from its bottom left).</summary>
		public Rect LayerArea(Rect plane)
		{
			Rect rect = layer.rect;
			Vector2 min = Stage.ViewportOf(plane.min);
			Vector2 max = Stage.ViewportOf(plane.max);
			return Rect.MinMaxRect(min.x * rect.width, min.y * rect.height, max.x * rect.width, max.y * rect.height);
		}

		/// <summary>How high a name between two points across the layer may reach (in the layer's units from its bottom): under the buttons or the picked unit's bar over the stage where it would meet them, else under the stage's top.</summary>
		private float Roof(float left, float right)
		{
			float roof = layer.rect.height - 4f;
			foreach (RectTransform strip in new[] { tools, pickedBar })
			{
				if (strip == null || !strip.gameObject.activeInHierarchy)
				{
					continue;
				}
				Rect over = InLayer(strip);
				if (left < over.xMax + 4f && right > over.xMin - 4f)
				{
					roof = Mathf.Min(roof, over.yMin - 4f);
				}
			}
			return roof;
		}

		/// <summary>Where a part laid over the stage is, in the layer's units from its bottom left.</summary>
		private Rect InLayer(RectTransform part)
		{
			Vector3[] corners = new Vector3[4];
			part.GetWorldCorners(corners);
			Vector2 min = layer.InverseTransformPoint(corners[0]);
			Vector2 max = layer.InverseTransformPoint(corners[2]);
			Rect rect = layer.rect;
			return Rect.MinMaxRect(min.x - rect.xMin, min.y - rect.yMin, max.x - rect.xMin, max.y - rect.yMin);
		}

		/// <summary>Lays a unit's name chip out (hidden without a unit drawn): over its head clear of its health bar, whether one shows yet or not and whatever its pose or an effect on it draws (StudioStage.HeadTop, as the game hangs nothing over a unit's bar but its words); just under its hex when there is no room over it (the stage's top, the buttons or the picked unit's bar over the stage) and nothing of another unit is there, else over it, kept inside the stage; across, at the unit. The words floated over the unit start over the name when there is room for them (StudioStage.Overhead, WordsFitOver); where there isn't, the name is drawn faint while words lie under it (FadedName), so it never hides the bar nor the words.</summary>
		private void Chip(TextMeshProUGUI chip, SetupUnit unit)
		{
			if (chip == null)
			{
				return;
			}
			StageActor actor = Actors?.Of(unit);
			GameObject back = chip.transform.parent.gameObject;
			back.SetActive(actor != null);
			if (actor == null)
			{
				overheads.Remove(chip);
				return;
			}
			string text = Name(unit);
			if (chip.text != text)
			{
				chip.text = text;
			}
			Vector3 at = actor.transform.position;
			Vector2 head = Stage.ViewportOf(new Vector2(at.x, Stage.HeadTop(actor)));
			Rect rect = layer.rect;
			RectTransform place = (RectTransform)back.transform;
			float scale = BadgeScale;
			if (!Mathf.Approximately(place.localScale.x, scale))
			{
				place.localScale = new Vector3(scale, scale, 1f);
			}
			Vector2 size = place.rect.size * scale;
			float x = Mathf.Clamp(head.x * rect.width, size.x / 2f + 4f, Mathf.Max(size.x / 2f + 4f, rect.width - size.x / 2f - 4f));
			float y = head.y * rect.height + NameGap * scale;
			float left = x - size.x / 2f;
			bool over = true;
			if (y + size.y > Roof(left, x + size.x / 2f))
			{
				float feet = Stage.ViewportOf(new Vector2(at.x, at.y - Mathf.Abs(RulesBoard.HexSize.y))).y * rect.height;
				float under = Mathf.Max(4f, feet - size.y - NameGap * scale);
				if (!CoversAnother(new Rect(left, under, size.x, size.y), actor))
				{
					y = under;
					over = false;
				}
				else
				{
					y = Mathf.Min(y, rect.height - size.y - 4f);
				}
			}
			place.anchoredPosition = new Vector2(x, y);
			float top = PlanePoint(new Vector2(x, y + size.y)).y;
			if (over && Stage.WordsFitOver(actor, top))
			{
				overheads[chip] = (actor, top);
			}
			else
			{
				overheads.Remove(chip);
			}
			Rect area = new Rect(left, y, size.x, size.y);
			bool hiding = Stage.GetComponentsInChildren<StageNumber>().Any(n => n.Showing && area.Overlaps(LayerArea(n.Area)));
			CanvasGroup group = back.GetComponent<CanvasGroup>();
			float alpha = hiding ? FadedName : 1f;
			if (group != null && !Mathf.Approximately(group.alpha, alpha))
			{
				group.alpha = alpha;
			}
		}

		/// <summary>How opaque a unit's name is drawn while words floated on the stage lie under it (a unit at the stage's top, with no room for them over its name), so the words show through.</summary>
		public const float FadedName = 0.15f;

		/// <summary>Whether a name at a place (in the layer's units) would lie over another unit than its own: its figure, or its health bar's room over it (StudioStage.HeadTop).</summary>
		private bool CoversAnother(Rect area, StageActor own)
		{
			foreach (StageActor other in Stage.Actors)
			{
				if (other == null || other == own)
				{
					continue;
				}
				Bounds figure = other.Figure();
				Rect drawn = LayerArea(Rect.MinMaxRect(Mathf.Min(figure.min.x, other.transform.position.x - StageBar.Width / 2f - 0.012f), figure.min.y, Mathf.Max(figure.max.x, other.transform.position.x + StageBar.Width / 2f + 0.012f), Stage.HeadTop(other)));
				if (area.Overlaps(drawn))
				{
					return true;
				}
			}
			return false;
		}
	}
}
