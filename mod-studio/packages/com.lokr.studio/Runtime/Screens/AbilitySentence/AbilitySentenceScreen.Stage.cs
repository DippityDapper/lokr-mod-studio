using Lokr.Studio.Abilities;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The ability screen's stage set up like a fight's start (the board's StageSetup, edited on the stage by EncounterStageView, with Who tries it among the buttons over it: Tried by's picker, as at the side column's foot): a click on a unit picks it up and aims at it (the caster is only picked, unless the ability is used on itself), a click on a free hex moves the unit picked or, with none, aims there, a drag moves a unit; each edit kept for the ability in Mod Studio's own stage-setups.json (StageSetups, never in the mod), the stage framed again, the ability aimed again from where its caster stands and played when Play after every change is on; the units the aim reaches coloured at their feet; the stage's texture kept the picture's own size, so a larger window shows more of the board.</summary>
	public sealed partial class AbilitySentenceScreen
	{
		private EncounterStageView encounter;

		private TMPro.TextMeshProUGUI legendHint;

		private string stageNote;

		private bool stageNoteBad;

		private float stageNoteUntil;

		/// <summary>How long what the stage said stays in the legend's last line, in seconds.</summary>
		public const float NoteSeconds = 5f;

		/// <summary>What the stage says now in the legend's last line in place of the aim's hint (an edit done or refused), or null.</summary>
		public string StageNote => stageNote;

		/// <summary>The stage's editing (the stage set up like a fight's start), or null before the screen is laid out.</summary>
		public EncounterStageView Encounter => encounter;

		private void BuildEncounter(RawImage stagePicture)
		{
			encounter = stagePicture.gameObject.AddComponent<EncounterStageView>();
			encounter.Picture = stagePicture;
			encounter.App = app;
			encounter.Stage = live.Stage;
			encounter.Actors = live.Actors;
			encounter.Editing = new EncounterEditing(live.Board.Setup);
			encounter.Editing.GroundClicked = hex =>
			{
				AimAt(hex);
				return true;
			};
			encounter.Editing.UnitClicked = unit =>
			{
				AbilityForm form = AbilityBoard.AimForm(editor.Draft);
				if (!live.Board.Setup.IsCaster(unit) || form == AbilityForm.Itself || form == AbilityForm.Around)
				{
					AimAt(unit.hex);
				}
				return true;
			};
			encounter.NameOf = live.Board.NameOf;
			encounter.NumberOf = live.Board.NumberOf;
			encounter.CasterName = () => editor.Caster.Name;
			encounter.Playing = () => readoutPlaying;
			encounter.StopPlaying = StopPlaying;
			encounter.Choices = () => CataloguePicker.Units(live.Content, null, false);
			encounter.ResetSetup = ResetStage;
			encounter.BadgeRole = AimRole;
			encounter.BadgeCross = unit => AimRole(unit) == "error";
			encounter.AfterChange = StageEdited;
			encounter.ShowSaying = false;
			encounter.Said = (text, refused) =>
			{
				stageNote = text;
				stageNoteBad = refused;
				stageNoteUntil = Time.unscaledTime + NoteSeconds;
				ShowStageNote();
			};
			encounter.Hushed = () =>
			{
				stageNote = null;
				ShowStageNote();
			};
			encounter.Build();
			ThemedButton triedByTool = encounter.AddTool(StudioText.Get("ability_screen.tried_by.tool"), PickCaster, "Tried by tool");
			if (triedByTool != null)
			{
				UiAnchors.Register("ability.tried_by_tool", triedByTool);
				Ui.Tooltip(triedByTool, () => StudioText.Get("ability_screen.tried_by.tool_hint", ("caster", editor.Caster.Name)));
			}
		}

		/// <summary>Writes the legend's last line: what the stage said last (in the error colour when refused, wrapping inside the legend), else the aim's hint.</summary>
		private void ShowStageNote()
		{
			if (legendHint == null)
			{
				return;
			}
			string text = stageNote ?? StudioText.Get("ability_screen.stage.aim_hint");
			legendHint.text = text;
			legendHint.color = StudioTheme.Current.ColorOf(stageNote != null && stageNoteBad ? "error" : stageNote != null ? "text" : "muted");
			legendHint.enableWordWrapping = stageNote != null;
			LayoutElement size = Ui.Size(legendHint);
			float room = legendBox != null ? Mathf.Max(120f, legendBox.rect.width - 4f) : 400f;
			float wide = legendHint.GetPreferredValues(text).x + 2f;
			size.preferredWidth = stageNote != null && wide > room ? room : -1f;
		}

		/// <summary>Takes what the stage said out of the legend once it has stayed NoteSeconds.</summary>
		private void NoteTick()
		{
			if (stageNote != null && Time.unscaledTime > stageNoteUntil && (encounter == null || encounter.Editing.Picked == null))
			{
				stageNote = null;
				ShowStageNote();
			}
		}

		/// <summary>Uses the stage kept for the ability (StageSetups; the units the content no longer has left out), else the start, aimed where the ability is usually aimed first.</summary>
		private void UseKeptSetup()
		{
			StageSetup kept = StageSetups.Load(SetupOwners.Ability, modRoot, editor.Draft.Id, live.Board.Caster);
			kept?.RemoveWhere(u => !live.Content.HasUnit(u.unit));
			live.Board.Use(kept, editor.Draft);
		}

		/// <summary>Keeps the stage under the ability's id as saved (a new ability's id is made from its name when it is first saved), the one kept under its id before forgotten.</summary>
		private void KeepSetupUnder(string before, string after)
		{
			if (live?.Board == null || string.IsNullOrEmpty(after))
			{
				return;
			}
			StageSetups.Save(SetupOwners.Ability, modRoot, after, live.Board.Setup);
			if (!string.IsNullOrEmpty(before) && before != after)
			{
				StageSetups.Forget(SetupOwners.Ability, modRoot, before);
			}
		}

		/// <summary>Puts the stage back to its start (the caster and three orcs, an ally for an allies' ability) and forgets the one kept for the ability.</summary>
		public void ResetStage()
		{
			StageSetups.Forget(SetupOwners.Ability, modRoot, editor.Draft.Id);
			live.Board.Use(null, editor.Draft);
			if (encounter != null)
			{
				encounter.Editing.Use(live.Board.Setup);
			}
			else
			{
				StageEdited(EncounterChanges.Reset);
			}
		}

		private void StageEdited(string change)
		{
			switch (change)
			{
				case EncounterChanges.Moved:
				case EncounterChanges.Added:
				case EncounterChanges.Removed:
				case EncounterChanges.Side:
				case EncounterChanges.Reset:
					if (change != EncounterChanges.Reset)
					{
						StageSetups.Save(SetupOwners.Ability, modRoot, editor.Draft.Id, live.Board.Setup);
					}
					live.Sync();
					live.Frame();
					if (!live.Board.AtHex && live.Board.AimedUnit != null && !live.Board.Setup.Has(live.Board.AimedUnit) || change == EncounterChanges.Reset)
					{
						live.Board.AimDefault(editor.Draft);
					}
					else
					{
						live.Board.Fit(editor.Draft);
						live.Sync();
					}
					aim = live.Aim(editor.Draft.Id);
					readout = null;
					readoutSize = ReadoutSize;
					encounter?.RefreshBadges(true);
					FillChecks();
					FillReadout();
					RefreshLegend();
					if (replay && change != EncounterChanges.Reset)
					{
						Play();
					}
					Refresh();
					Relayout();
					break;
			}
		}

		/// <summary>Cuts a cast playing short (the stage is being edited): everyone standing where the board puts them, "What happened" back to ready.</summary>
		private void StopPlaying()
		{
			live?.StopPlaying();
			if (readoutPlaying)
			{
				readoutPlaying = false;
				FillReadout();
			}
		}

		/// <summary>The colour of a unit's number at its feet by the aim: the one aimed at in the aim's colour (the error colour, with a cross, when it can't be reached), those the area covers in the area's colour, else none.</summary>
		private string AimRole(SetupUnit unit)
		{
			if (aim == null || unit == null)
			{
				return null;
			}
			bool reaches = aim.answer == CastAnswers.Aimed || aim.answer == CastAnswers.Done;
			bool aimed = live.Board.Aimed == unit.hex;
			if (aimed)
			{
				return reaches ? "target" : "error";
			}
			return reaches && aim.area.Contains(unit.hex) ? "area" : null;
		}

		private int stageShownTicks = ShownSettleTicks;

		/// <summary>How many ticks the stage waits after it is shown again (Show the stage) before it is fitted and framed, so the controls over it have been laid out at its width (their height is the strip kept clear over the units).</summary>
		public const int ShownSettleTicks = 2;

		/// <summary>Keeps the stage's texture the picture's own size in the window's pixels (at most WorkbenchStageView.MostPixels across), the hexes' size and the strips kept clear set from the canvas's scale, framing the stage again when any of them changes (the texture afresh; the strips or the hexes as kept: EncounterStageView.ReframeStep, so picking a unit doesn't move the camera) and once units made again have drawn (AbilityLiveStage.FrameOnceDrawn); nothing while the stage is folded away, nor in its first ticks shown again. True when it framed the stage again.</summary>
		private bool FitStageTexture()
		{
			if (picture == null || live?.Stage == null || encounter == null)
			{
				return false;
			}
			if (!picture.gameObject.activeInHierarchy)
			{
				stageShownTicks = 0;
				return false;
			}
			if (stageShownTicks < ShownSettleTicks)
			{
				stageShownTicks++;
				if (live.FramedHex > 0f)
				{
					return false;
				}
			}
			live.HexPixels = encounter.HexPixels;
			live.TopPixels = encounter.TopPixels;
			live.BottomPixels = encounter.BottomPixels;
			Vector2 size = picture.rectTransform.rect.size * (picture.canvas != null ? picture.canvas.scaleFactor : 1f);
			if (size.x < 16f || size.y < 16f)
			{
				return false;
			}
			float shrink = Mathf.Min(1f, WorkbenchStageView.MostPixels / Mathf.Max(size.x, size.y));
			int width = Mathf.RoundToInt(size.x * shrink);
			int height = Mathf.RoundToInt(size.y * shrink);
			if (Mathf.Abs(live.Stage.Texture.width - width) > 1 || Mathf.Abs(live.Stage.Texture.height - height) > 1)
			{
				live.Stage.Resize(width, height);
				picture.texture = live.Stage.Texture;
				live.Frame(false);
			}
			else if (Mathf.Abs(live.TopPixels - live.FramedTop) > EncounterStageView.ReframeStep * encounter.CanvasScale || Mathf.Abs(live.HexPixels - live.FramedHex) > 0.5f || Mathf.Abs(live.BottomPixels - live.FramedBottom) > 0.5f)
			{
				live.Frame();
			}
			else if (!live.FrameOnceDrawn())
			{
				return false;
			}
			encounter.RefreshBadges();
			return true;
		}
	}
}
