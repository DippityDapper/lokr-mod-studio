using System.Collections.Generic;
using System.Linq;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The workbench's stage set up like a fight's start (WorkbenchSession.Setup, edited on the stage by EncounterStageView): with nothing picked a click on a hex moves the first enemy there, as before; a unit picked on the stage is what Try it and an ability's card are aimed at (an enemy, or an ally for an ability that helps), and the character picked shows the reach of the ability picked, else of its basic attack; every edit kept for the character, the stage framed again and the aim tinted again, the units the aim reaches coloured at their feet; "What happened" names every unit when more than one stands against or beside the character.</summary>
	public sealed partial class WorkbenchPage
	{
		private EncounterStageView encounter;

		private CastRecord shownAim;

		private Dictionary<SetupUnit, string> stageNames;

		private int stageNamesVersion = -1;

		private string stageNamesCaster;

		/// <summary>The character's name as the stage says it (over it, in what happened, in its pickers' words): shortened in its middle past CasterNameMost, the caption's tooltip giving it whole.</summary>
		public string CasterName()
		{
			return caption != null ? WorkbenchUi.ShortName(caption, NameOf(session), CasterNameMost) : NameOf(session);
		}

		/// <summary>The widest the character's name gets in what the stage says (and its pickers' words), in canvas units: a longer one is shortened in its middle, the caption's tooltip giving it whole.</summary>
		public const float CasterNameMost = 300f;

		/// <summary>Whether the stage takes the workbench's whole middle (the body and stats columns put away, the abilities folded to their line; Bigger stage over the stage, kept while the program runs).</summary>
		public static bool WideStage { get; private set; }

		/// <summary>Gives the stage the workbench's whole middle, or gives the columns back.</summary>
		public void ToggleWideStage()
		{
			WideStage = !WideStage;
			ShowColumns();
			FillAbilities();
			encounter?.Relabel("Bigger stage", WideStage ? StudioText.Get("encounter.smaller") : StudioText.Get("encounter.bigger"));
			Forget();
			ShowCaption(WideStage ? StudioText.Get("encounter.bigger_said") : StudioText.Get("workbench.caption.hint"));
		}

		/// <summary>The stage's editing (the stage set up like a fight's start).</summary>
		public EncounterStageView Encounter => encounter;

		/// <summary>The aim tinted on the stage now (the picked ability's, or the basic attack's with the character picked), or null.</summary>
		public CastRecord ShownAim => shownAim;

		private void BuildEncounter(RawImage picture)
		{
			encounter = picture.gameObject.AddComponent<EncounterStageView>();
			encounter.Picture = picture;
			encounter.App = app;
			encounter.Editing = new EncounterEditing(session.Setup);
			encounter.Editing.GroundClicked = GroundClick;
			encounter.Editing.UnitClicked = unit =>
			{
				if (!session.Setup.IsCaster(unit))
				{
					session.AimedHex = null;
				}
				ShowAim();
				return true;
			};
			encounter.NameOf = StageName;
			encounter.NumberOf = unit => session.Setup.NumberOf(unit, session.UnitName);
			encounter.CasterName = CasterName;
			encounter.Playing = () => view != null && view.Casting;
			encounter.StopPlaying = () => view?.StopCast();
			encounter.Choices = () => CataloguePicker.Units(session.Content, session.Source, false);
			encounter.ResetSetup = ResetStage;
			encounter.BadgeRole = AimRole;
			encounter.BadgeCross = unit => AimRole(unit) == "error";
			encounter.MarkUnnumbered = false;
			encounter.ToolsGiveWay = true;
			encounter.AfterChange = StageEdited;
			encounter.ShowSaying = false;
			encounter.Said = (text, refused) =>
			{
				Forget();
				ShowCaption(refused ? "<color=#" + UnityEngine.ColorUtility.ToHtmlStringRGB(StudioTheme.Current.ColorOf("error")) + ">" + text + "</color>" : text);
			};
			encounter.Hushed = () => ShowCaption(StudioText.Get("workbench.caption.hint"));
			encounter.Reframe = () => view?.Frame();
			view.Encounter = true;
			view.Editing = encounter;
			encounter.Build();
			encounter.AddTool(WideStage ? StudioText.Get("encounter.smaller") : StudioText.Get("encounter.bigger"), ToggleWideStage, "Bigger stage");
		}

		/// <summary>With nothing picked, a click on a free hex aims the picked ability there when it is aimed at a hex (AimsAtHex: a blink, a leap, a blast on a hex), saying where it is aimed or why not; else it moves the first enemy there.</summary>
		public bool GroundClick(BoardHex hex)
		{
			if (session.Picked == null || !session.AimsAtHex(session.Picked))
			{
				return MoveFirstEnemy(hex);
			}
			session.AimedHex = hex;
			session.Happened = null;
			ShowAim();
			if (shownAim != null && shownAim.answer == CastAnswers.Aimed && string.IsNullOrEmpty(session.Happened))
			{
				session.Happened = StudioText.Plural("ability_screen.readout.aimed", shownAim.distance, ("target", StudioText.Get("ability_screen.word.that_hex")));
			}
			ShowCaption(StudioText.Get("workbench.caption.aimed_hex", ("ability", WorkbenchAbilities.Name(session.Content, session.Picked) ?? "")));
			return true;
		}

		/// <summary>With nothing picked, a click on a free hex moves the first enemy there (as the workbench always did); said when there is no enemy.</summary>
		private bool MoveFirstEnemy(BoardHex hex)
		{
			SetupUnit first = session.Setup.Enemies.FirstOrDefault();
			if (first == null)
			{
				encounter.Say(StudioText.Get("workbench.stage.no_enemy"), true);
				return false;
			}
			return encounter.DragTo(first, hex) == null;
		}

		/// <summary>Puts the stage back to its start (the character against its opponent) and forgets the one kept.</summary>
		public void ResetStage()
		{
			session.ResetStage();
			encounter?.Editing.Use(session.Setup);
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
						session.SaveStage();
					}
					view?.Resync();
					if (change == EncounterChanges.Added || change == EncounterChanges.Reset || change == EncounterChanges.Side)
					{
						view?.FrameSoon();
					}
					string was = opponent?.Unit;
					RefreshOpponent();
					if (opponent?.Unit != was)
					{
						FillStats();
					}
					ShowAim();
					break;
				case EncounterChanges.Picked:
					ShowAim();
					SetupUnit picked = encounter?.Editing.Picked;
					if (picked != null && session.Setup.IsCaster(picked) && shownAim != null && shownAim.range.Count > 0)
					{
						string ability = WorkbenchAbilities.Name(session.Content, session.Picked ?? session.Draft.BasicAttack) ?? "";
						ShowCaption(StudioText.Get("workbench.stage.picked_caster", ("unit", StageName(picked)), ("ability", ability)));
					}
					break;
				case EncounterChanges.LetGo:
					ShowAim();
					break;
			}
		}

		/// <summary>A unit's name as the workbench says it on the stage and in what happened: the character's own name (CasterName), the others numbered when more than one has a name.</summary>
		public string StageName(SetupUnit unit)
		{
			if (unit == null)
			{
				return null;
			}
			if (session.Setup.IsCaster(unit))
			{
				return CasterName();
			}
			string caster = NameOf(session);
			if (stageNames == null || stageNamesVersion != session.Setup.Version || stageNamesCaster != caster || !stageNames.ContainsKey(unit))
			{
				stageNames = session.StageNames();
				stageNamesVersion = session.Setup.Version;
				stageNamesCaster = caster;
			}
			return stageNames.TryGetValue(unit, out string name) ? name : session.UnitName(unit.unit);
		}

		/// <summary>The unit picked on the stage when it isn't the character (what casts are aimed at), or null.</summary>
		private SetupUnit PickedTarget()
		{
			SetupUnit picked = encounter?.Editing.Picked;
			return picked != null && !session.Setup.IsCaster(picked) ? picked : null;
		}

		/// <summary>The name of what an ability (null: the basic attack) is aimed at: the hex clicked for one aimed at a hex, the character for a cast aimed at itself (its record given), the unit of the stage, else the hero put beside the character for one that helps.</summary>
		private string TargetName(string abilityId, CastRecord record = null)
		{
			if (session.HexAimed(abilityId, PickedTarget()))
			{
				return StudioText.Get("ability_screen.word.that_hex");
			}
			if (WorkbenchSession.AimedAtItself(record))
			{
				return NameOf(session);
			}
			SetupUnit target = session.TargetOf(abilityId, PickedTarget());
			return target != null ? StageName(target) : session.CastHelps(abilityId) ? AllyName : opponent?.Name ?? session.Opponent;
		}

		/// <summary>Tints the aim of the picked ability against the stage as it is set up (at the unit picked on the stage, else the nearest), or with the character picked and no ability picked its basic attack's reach; the units it reaches coloured at their feet; nothing tinted otherwise, or while a cast plays.</summary>
		public void ShowAim()
		{
			if (view == null || view.Stage == null || view.Casting)
			{
				return;
			}
			SetupUnit picked = encounter?.Editing.Picked;
			string ability = session.Picked ?? (picked != null && session.Setup.IsCaster(picked) ? session.Draft.BasicAttack ?? "" : null);
			if (ability == null)
			{
				shownAim = null;
				view.ClearReach();
				encounter?.RefreshBadges();
				return;
			}
			CastRecord aim = session.Cast(ability.Length == 0 ? null : ability, true, PickedTarget());
			shownAim = aim;
			if (aim.range.Count > 0 || aim.area.Count > 0)
			{
				view.ShowReach(aim);
			}
			else
			{
				view.ClearReach();
			}
			if (session.Picked != null && (aim.answer != CastAnswers.Aimed || WorkbenchWords.SteppedIn(aim, session.Setup.Caster.hex) && string.IsNullOrEmpty(session.Happened)))
			{
				Happened(aim, session.Picked);
			}
			encounter?.RefreshBadges();
		}

		/// <summary>The colour of a unit's number at its feet by the aim shown: the one aimed at (in the error colour out of reach), those its area takes, else none.</summary>
		private string AimRole(SetupUnit unit)
		{
			if (shownAim == null)
			{
				return null;
			}
			int index = session.Setup.OtherIndex(unit);
			if (index < 0 || index + 1 >= shownAim.units.Count)
			{
				return null;
			}
			UnitRecord record = shownAim.units[index + 1];
			bool reaches = shownAim.answer == CastAnswers.Aimed || shownAim.answer == CastAnswers.Done;
			if (record.aimedAt)
			{
				return !reaches ? "error" : shownAim.positive ? "ok" : "target";
			}
			return reaches && record.inArea ? shownAim.positive ? "ok" : "area" : null;
		}

		/// <summary>What happened to every unit of a cast, each named as the stage names it (the hero put beside the character by its name), on one line after another.</summary>
		private string EveryoneHappened(CastRecord record)
		{
			List<SetupUnit> others = session.Setup.Others.ToList();
			string caster = CasterName();
			List<ReadoutLine> lines = CastWords.Lines(record, unit =>
			{
				int index = record.units.IndexOf(unit);
				if (index == 0)
				{
					return caster;
				}
				return index - 1 < others.Count ? StageName(others[index - 1]) : AllyName;
			}, caster);
			string said = string.Join(" ", lines.Select(l => l.Who == null ? l.What : StudioText.Get("ability_screen.readout.line", ("who", l.Who), ("what", l.What))));
			string stop = StudioText.Get("common.full_stop");
			return stop.Length > 0 && said.EndsWith(stop, System.StringComparison.Ordinal) ? said.Substring(0, said.Length - stop.Length) : said;
		}
	}
}
