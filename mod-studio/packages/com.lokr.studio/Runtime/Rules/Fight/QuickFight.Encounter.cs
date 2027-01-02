using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Ironhide.AssetBundles;
using Ironhide.Battlechest.Common.Game.Gameboard;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.ExoSkeleton;
using Ironhide.IronJSON;
using Ironhide.Legends;
using Ironhide.Legends.Controller.Game;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Encounters;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Game.Fight;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Dialogs;
using Ironhide.Legends.Services.Diagnostics;
using Lokr.Studio.Adventures;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A quick fight on an encounter's battlefield (FightSetup.encounter): the game's own test fight of it (StudioLinkPlaytest.Plan and EncounterSession.Start: its rooms and stages, the party each at its level with its picks, the seed, unsaved encounter files), set up and played as the game's headless fight plays it (EncounterScenario.Build and Begin, EncounterFlow.StartFight, the game's AI, the rules, events, scripts and rooms by the game's code) on the game's own metagame made for it (an empty profile, no file read or written), the player's orders through the party (QuickFightParty); what its cutscenes show recorded as cues (SceneCues) in their own beats, with the handlers played, the steps skipped for absent roles and the rooms gone on to.</summary>
	public sealed partial class QuickFight
	{
		/// <summary>The most game frames a fight on its battlefield plays before it counts as stuck (the game's headless fight's: thirty minutes).</summary>
		public const int MostEncounterFrames = 60 * 60 * 30;

		private MetagameManager gameMetagame;

		private EncounterSession session;

		private EncounterFlow flow;

		private List<EncounterRoom> rooms;

		private readonly Dictionary<string, string> fightOverrides = new Dictionary<string, string>();

		private IVariantPicker fightPicker;

		private int firedSeen;

		private int skippedSeen;

		private int roomSeen;

		private readonly List<string> battlefields = new List<string>();

		private readonly List<string> variants = new List<string>();

		private readonly List<int> roomColumns = new List<int>();

		/// <summary>Whether the fight plays an encounter on its battlefield.</summary>
		public bool OnBattlefield => Setup.OnBattlefield;

		/// <summary>The battlefield of each room (its encounter's, by the game's EncounterFile.Battlefield), in order; empty on the rules' board or before it is set up.</summary>
		public IReadOnlyList<string> Battlefields => battlefields;

		/// <summary>The variant of each room's battlefield the fight picked (its encounter definition's name), in order.</summary>
		public IReadOnlyList<string> Variants => variants;

		/// <summary>How many columns of the fight's board each room starts after the first's (a room's hexes on a stage showing only it are this many columns to the left).</summary>
		public IReadOnlyList<int> RoomColumns => roomColumns;

		/// <summary>The rooms the fight plays (the encounters, with their stages), in order.</summary>
		public IReadOnlyList<string> Rooms => session?.Rooms ?? (IReadOnlyList<string>)new List<string>();

		/// <summary>The room the party is in (0: the first).</summary>
		public int Room => flow?.CurrentIndex ?? 0;

		/// <summary>The roles its battlefield named that no unit has this fight, with why (the game's FightRoles.Absent).</summary>
		public IReadOnlyDictionary<string, string> AbsentRoles => stage?.Roles?.Absent ?? new Dictionary<string, string>();

		/// <summary>The event handlers its script played so far, in order (the game's EncounterEvents.Fired).</summary>
		public IReadOnlyList<string> HandlersPlayed => flow?.ScriptEvents?.Fired ?? (IReadOnlyList<string>)new List<string>();

		/// <summary>The cutscenes it ran so far, by name, in order (the game's headless cinematic presenter's).</summary>
		public IReadOnlyList<string> CutscenesRun => simulation?.Cinematics?.CinematicsRun ?? (IReadOnlyList<string>)new List<string>();

		/// <summary>How a fight on its battlefield ended as the game's encounter flow says it (Victory, Defeat, LeftToMap; None while it goes on or on the rules' board).</summary>
		public EncounterFlow.Outcome Outcome => flow?.Result ?? EncounterFlow.Outcome.None;

		/// <summary>The last lines of the fight's combat log, as the game's headless fight records them (FightRecording: its last thousand), or empty.</summary>
		public string CombatLogText(int lines = 1000)
		{
			if (scope == null || scope.Disposed)
			{
				return "";
			}
			string text = "";
			using (scope.Enter())
			{
				text = CombatLog.instance?.Tail(lines) ?? "";
			}
			return text;
		}

		/// <summary>Whether a hex is on the fight's board (the rules' board, or the battlefield's with the room round it).</summary>
		public bool OnBoard(BoardHex hex)
		{
			if (stage?.board == null)
			{
				return RulesBoard.Contains(hex);
			}
			return hex.column >= 0 && hex.row >= 0 && hex.column < stage.board.width && hex.row < stage.board.height;
		}

		/// <summary>The hexes of the fight's board a unit could be put on now: walkable (on a battlefield, inside the room the party is in), with no obstacle and nobody standing there.</summary>
		public List<BoardHex> FreeHexes()
		{
			List<BoardHex> free = new List<BoardHex>();
			if (stage?.board == null || scope == null || scope.Disposed)
			{
				return free;
			}
			using (scope.Enter())
			{
				HashSet<BoardHex> standing = new HashSet<BoardHex>(stage.units.Where(u => !u.states.IsOn("DEAD") && u.HexGridItem != null).Select(u => Hex(u.HexGridItem)));
				EncounterRoom room = rooms != null && Room < rooms.Count ? rooms[Room] : null;
				IEnumerable<HexGridItem<GameHexGridItemData>> hexes = stage.board.HexGrid.mapData;
				if (room?.Background?.boardMetadata != null)
				{
					OffsetCoord origin = stage.board.HexGrid.CubeToOffset(room.BoardOrigin);
					int width = room.Background.boardMetadata.hexWidth;
					int height = room.Background.boardMetadata.hexHeight;
					hexes = hexes.Where(h => h.offsetCoord.col >= origin.col && h.offsetCoord.col < origin.col + width && h.offsetCoord.row >= origin.row && h.offsetCoord.row < origin.row + height);
				}
				foreach (var hex in hexes)
				{
					BoardHex at = Hex(hex);
					if (hex.data.isPassable && !hex.data.hasObstacle && !standing.Contains(at))
					{
						free.Add(at);
					}
				}
			}
			return free;
		}

		private FightScope MakeScope(ContentSet set)
		{
			if (!Setup.OnBattlefield)
			{
				metagame = new RulesMetagame(Setup.seed);
				return new FightScope(set, metagame, Setup.seed);
			}
			bool files = SaveGameManager.disableFileAccess;
			SaveGameManager.disableFileAccess = true;
			try
			{
				using (ContentSet.Use(set))
				{
					GameBundles.Ensure();
					AssetBundleManager.LoadAssetBundle(FightLoadouts.TemplatesBundle);
					gameMetagame = AdventureRuns.FreshMetagame();
				}
			}
			finally
			{
				SaveGameManager.disableFileAccess = files;
			}
			return new FightScope(set, () => new GameInUse(this), Setup.seed);
		}

		/// <summary>The request the game's own play test works the fight out from (StudioLinkPlaytest.Plan): the rooms, the party at its levels with its picks, the seed.</summary>
		private JSONObject Request()
		{
			PlayTestRequest request = new PlayTestRequest { Encounter = Setup.encounter, Seed = Setup.seed };
			foreach (FightPartyMember member in Setup.party.Where(m => !string.IsNullOrEmpty(m.unit)))
			{
				PlayTestMember sent = new PlayTestMember { Unit = member.unit, Level = Math.Max(1, member.level) };
				foreach (KeyValuePair<int, string> pick in (member.picks ?? new Dictionary<int, string>()).Where(p => p.Key >= 1 && p.Key <= sent.Level && !string.IsNullOrEmpty(p.Value)))
				{
					sent.Pick(pick.Key, pick.Value);
				}
				request.Party.Add(sent);
			}
			JSONObject json = request.ToJson();
			List<string> more = (Setup.rooms ?? new List<string>()).Where(r => !string.IsNullOrEmpty(r)).ToList();
			if (more.Count > 0)
			{
				JSONArray all = new JSONArray();
				all.Add(Setup.encounter);
				foreach (string room in more)
				{
					all.Add(room);
				}
				json["encounter"] = all;
			}
			return json;
		}

		/// <summary>The party's ability slots as the game's play test gives them, with each member's given ability (the one being made) in the first slot after its own, or in its last when all four are taken.</summary>
		private Dictionary<string, IReadOnlyList<string>> Slots(StudioLinkPlaytest.Setup plan)
		{
			Dictionary<string, IReadOnlyList<string>> slots = plan.abilities.ToDictionary(p => p.Key, p => p.Value);
			for (int i = 0; i < Setup.party.Count && i < plan.party.Count; i++)
			{
				string given = Setup.party[i].given;
				string def = plan.party[i];
				if (string.IsNullOrEmpty(given) || !AbilitiesDefinitions.instance.abilities.ContainsKey(given) || PartyLevels.IsPassive(given))
				{
					continue;
				}
				UnitDefinition definition = EncounterSession.PartyDefinition(def, slots.TryGetValue(def, out IReadOnlyList<string> had) ? had : null);
				if (definition.defaultSkill == given || (definition.skills ?? new List<string>()).Contains(given))
				{
					continue;
				}
				List<string> list = had?.ToList() ?? new List<string>();
				int own = (definition.skills ?? new List<string>()).Count(s => s != definition.defaultSkill && !PartyLevels.IsPassive(s));
				while (list.Count < own && list.Count < 4)
				{
					list.Add(null);
				}
				if (list.Count >= 4)
				{
					list[3] = given;
				}
				else
				{
					list.Add(given);
				}
				slots[def] = list;
			}
			return slots;
		}

		private void BuildEncounter()
		{
			if (Setup.party.Count == 0 || Setup.party.All(m => string.IsNullOrEmpty(m.unit)))
			{
				Problems.Add(CastProblem.Of(FightProblems.Encounter, "needsParty"));
				State = FightStates.Failed;
				Finish();
				return;
			}
			StudioLinkPlaytest.Setup plan = StudioLinkPlaytest.Plan(Request());
			if (plan.why != null)
			{
				Problems.Add(CastProblem.Of(FightProblems.Encounter, plan.why + ": " + plan.words));
				State = FightStates.Failed;
				Finish();
				return;
			}
			session = EncounterSession.Start(plan.rooms, plan.party, Setup.seed, rules: Setup.walkAround ? new FightRules() : null, scripts: Setup.scripts, abilities: Slots(plan));
			DuelScenario.ResetGlobalState();
			stage = new Stage();
			Stage.instance = stage;
			simulation = new CombatSimulation(stage, Setup.seed);
			rooms = EncounterScenario.Build(stage, Setup.seed);
			foreach (string room in session.Rooms)
			{
				battlefields.Add(EncounterFile.Battlefield(room));
			}
			HexCoord first = rooms.Count > 0 ? rooms[0].BoardOrigin : new HexCoord(0, 0, 0);
			foreach (EncounterRoom room in rooms)
			{
				variants.Add(room.Definition?.name);
				roomColumns.Add(stage.board.HexGrid.CubeToOffset(room.BoardOrigin).col - stage.board.HexGrid.CubeToOffset(first).col);
			}
			party = new QuickFightParty(this, Setup.seed + 1) { SharedAI = true };
			if (Setup.walkAround)
			{
				foreach (Unit other in stage.units.Where(u => u.unitGroup != UnitGroup.TurnMaker && !(u.unitGroup == UnitGroup.GoodSide && !u.isAI)).ToList())
				{
					stage.Control.Remove(other);
				}
			}
			foreach (Unit unit in stage.units.Where(u => u.unitGroup != UnitGroup.TurnMaker && (!Setup.walkAround || u.unitGroup == UnitGroup.GoodSide && !u.isAI)).ToList())
			{
				Join(unit);
				if (unit.unitGroup == UnitGroup.GoodSide)
				{
					sideOfPlayer.Add(unit);
				}
			}
			List<Unit> heroes = stage.units.Where(u => u.unitGroup == UnitGroup.GoodSide && !u.isAI).ToList();
			for (int i = 0; i < plan.party.Count && i < Setup.party.Count; i++)
			{
				Unit hero = heroes.FirstOrDefault(u => u.unitDefinition?.id == plan.party[i]);
				if (hero == null)
				{
					continue;
				}
				heroes.Remove(hero);
				made[hero] = (hero.unitDefinition.id, hero.unitDefinition.skills?.ToList());
				if (Setup.party[i].player)
				{
					players.Add(hero);
				}
			}
			try
			{
				FirstCards = players.Count > 0 ? CardsOf(players.First()) : new List<PlayerAbility>();
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_QUICKFIGHT the player's cards couldn't be read before the fight: " + exception.Message);
			}
			control = stage.Control;
			Listen();
			LookRecorder looks = new LookRecorder(stage.Presentation, heard, () => current != null, () => simulation.Clock.FrameCount - beatStart, unit => labels.TryGetValue(unit, out string label) ? (label, Hex(unit.HexGridItem)) : ((string, BoardHex)?)null, sounded);
			stage.Presentation = looks;
			Events.instance.AddListener<EntityAddedEvent>(looks.Added);
			stage.Cinematics = new SceneCues(this, simulation.Cinematics);
			ai = new AITurnRunner(stage) { Party = party };
			ai.BeforeDecision = Decided;
			stage.TurnDriver = ai;
			flow = new EncounterFlow(stage, rooms, new HeadlessEncounterPresenter(stage), runCinematics: true);
			stage.Encounter = flow;
			Open(FightBeatKinds.Start, -1);
			Cue(new FightCue { kind = FightCueKinds.Room, amount = 1, name = battlefields.FirstOrDefault() });
			EncounterScenario.Begin(stage);
			flow.StartFight();
			ai.LateUpdate();
			NoteScript();
			EncounterEnded();
		}

		/// <summary>After a frame of a fight on its battlefield: the handlers its script played, the steps it skipped for absent roles and the room the party went on to since, as cues of the beat open.</summary>
		private void NoteScript()
		{
			IReadOnlyList<string> fired = flow?.ScriptEvents?.Fired;
			for (; fired != null && firedSeen < fired.Count; firedSeen++)
			{
				Cue(new FightCue { kind = FightCueKinds.Handler, name = fired[firedSeen] });
			}
			IReadOnlyList<string> skipped = stage?.Roles?.Skipped;
			for (; skipped != null && skippedSeen < skipped.Count; skippedSeen++)
			{
				Cue(new FightCue { kind = FightCueKinds.Absent, name = skipped[skippedSeen] });
			}
			if (flow != null && flow.CurrentIndex != roomSeen)
			{
				roomSeen = flow.CurrentIndex;
				Cue(new FightCue { kind = FightCueKinds.Room, amount = roomSeen + 1, name = roomSeen < battlefields.Count ? battlefields[roomSeen] : null });
			}
		}

		/// <summary>Ends a fight on its battlefield once the game's encounter flow has an outcome (Victory: won, Defeat: lost, LeftToMap: left); whether it ended.</summary>
		private bool EncounterEnded()
		{
			if (flow == null || flow.Result == EncounterFlow.Outcome.None)
			{
				return false;
			}
			End(flow.Result == EncounterFlow.Outcome.Victory ? FightStates.Won : flow.Result == EncounterFlow.Outcome.Defeat ? FightStates.Lost : FightStates.Left);
			return true;
		}

		/// <summary>Adds a cue to the beat open (dropped when none is), timed from its start.</summary>
		private void Cue(FightCue cue)
		{
			if (current == null || cue == null)
			{
				return;
			}
			cue.frame = simulation.Clock.FrameCount - beatStart;
			current.cues.Add(cue);
		}

		/// <summary>A cutscene started: the beat open closed and the cutscene's own opened (a lightweight one, played beside the fight, opens none).</summary>
		private void CutsceneStarted(string name)
		{
			Open(FightBeatKinds.Scene, -1);
			current.scene = name;
			current.room = Room;
		}

		/// <summary>Puts the game's encounter parts the fight left away (its session ended, its metagame's encounter manager let go).</summary>
		private void PutEncounterAway()
		{
			if (gameMetagame == null)
			{
				return;
			}
			try
			{
				if (stage != null)
				{
					stage.Encounter = null;
				}
				flow?.Dispose();
				session?.End();
				gameMetagame.UseEncounterSession(null);
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_QUICKFIGHT putting the fight's encounter away threw: " + exception.Message);
			}
		}

		/// <summary>The game's metagame made for a fight on its battlefield, in use for one of its steps (no file read or written, MetagameSession and MetagameManager both seeing it), with the encounter files and the variant picker its session set (the game keeps both in statics), the program's put back after.</summary>
		private sealed class GameInUse : IDisposable
		{
			private readonly QuickFight fight;

			private readonly bool files;

			private readonly Func<IMetagame> provider;

			private readonly IDisposable used;

			private readonly Dictionary<string, string> programOverrides;

			private readonly IVariantPicker programPicker;

			private bool done;

			public GameInUse(QuickFight fight)
			{
				this.fight = fight;
				files = SaveGameManager.disableFileAccess;
				SaveGameManager.disableFileAccess = true;
				provider = MetagameSession.Provider;
				MetagameManager metagame = fight.gameMetagame;
				MetagameSession.Provider = () => metagame;
				used = MetagameManager.Use(metagame);
				programOverrides = new Dictionary<string, string>(EncounterJsonLoader.Overrides);
				EncounterJsonLoader.Overrides.Clear();
				foreach (KeyValuePair<string, string> file in fight.fightOverrides)
				{
					EncounterJsonLoader.Overrides[file.Key] = file.Value;
				}
				programPicker = EncounterSetup.VariantPicker;
				if (fight.fightPicker != null)
				{
					EncounterSetup.VariantPicker = fight.fightPicker;
				}
			}

			public void Dispose()
			{
				if (done)
				{
					return;
				}
				done = true;
				fight.fightOverrides.Clear();
				foreach (KeyValuePair<string, string> file in EncounterJsonLoader.Overrides)
				{
					fight.fightOverrides[file.Key] = file.Value;
				}
				fight.fightPicker = EncounterSetup.VariantPicker;
				EncounterJsonLoader.Overrides.Clear();
				foreach (KeyValuePair<string, string> file in programOverrides)
				{
					EncounterJsonLoader.Overrides[file.Key] = file.Value;
				}
				EncounterSetup.VariantPicker = programPicker;
				used.Dispose();
				MetagameSession.Provider = provider;
				SaveGameManager.disableFileAccess = files;
			}
		}

		/// <summary>The fight's cinematic presenter on its battlefield: every call goes to the game's headless one (so the fight plays and takes its time exactly as the game's headless fight does), and what it shows is kept as cues of the beat open (a cutscene opening a beat of its own): balloons over units, the camera's looks, zooms and shakes, dialogs (their first line and the replies the headless fight took), comics, notifications, music, sounds and effects (the beat's sounds and looks, which the stage plays), the battlefield's scenery changed and pieces spawned, the Fight! sign and the end screens.</summary>
		private sealed class SceneCues : ICinematicPresenter
		{
			private readonly QuickFight fight;

			private readonly HeadlessCinematicPresenter inner;

			public SceneCues(QuickFight fight, HeadlessCinematicPresenter inner)
			{
				this.fight = fight;
				this.inner = inner;
			}

			private void Cue(string kind, string name = null, Unit unit = null, string text = null, float seconds = 0f, string state = null, IEnumerable<Vector3> points = null)
			{
				fight.Cue(new FightCue
				{
					kind = kind,
					name = name,
					unit = fight.IndexOf(unit),
					text = text,
					seconds = seconds,
					state = state,
					points = (points ?? Enumerable.Empty<Vector3>()).Select(p => (Vector2)p).ToList()
				});
			}

			private int Frame => fight.simulation.Clock.FrameCount - fight.beatStart;

			public bool IsCinematicRunning { get => inner.IsCinematicRunning; set => inner.IsCinematicRunning = value; }

			public bool ExitToMap { get => inner.ExitToMap; set => inner.ExitToMap = value; }

			public string ChainNextQuest { get => inner.ChainNextQuest; set => inner.ChainNextQuest = value; }

			public bool WaitingForSkipping => inner.WaitingForSkipping;

			public string CapturedCinematicId { get => inner.CapturedCinematicId; set => inner.CapturedCinematicId = value; }

			public bool IsCameraShaking => inner.IsCameraShaking;

			public void RunCinematic(Cinematic cinematic, bool hideCinematicBars)
			{
				fight.CutsceneStarted(cinematic?.name ?? "UNKNOWN");
				inner.RunCinematic(cinematic, hideCinematicBars);
			}

			public void RunLightweightCinematic(Cinematic cinematic)
			{
				inner.RunLightweightCinematic(cinematic);
			}

			public void FinishSkip()
			{
				inner.FinishSkip();
			}

			public void TriggerSkip()
			{
				inner.TriggerSkip();
			}

			public void MakeSkipCoverTransparent()
			{
				inner.MakeSkipCoverTransparent();
			}

			public Unit FindCinematicUnit(string cinematicId)
			{
				return inner.FindCinematicUnit(cinematicId);
			}

			public List<Unit> FindCinematicUnits(string cinematicId)
			{
				return inner.FindCinematicUnits(cinematicId);
			}

			public IEnumerable<string> FindAllUniqueIds(string cinematicId)
			{
				return inner.FindAllUniqueIds(cinematicId);
			}

			public GameObject FindCinematicGO(string cinematicId)
			{
				return inner.FindCinematicGO(cinematicId);
			}

			public List<GameObject> FindCinematicGOs(string cinematicId)
			{
				return inner.FindCinematicGOs(cinematicId);
			}

			public void PlayDialogAnimation(string cinematicId, string animation)
			{
				inner.PlayDialogAnimation(cinematicId, animation);
			}

			public void SetCinematicBarsVisibility(bool visible, Action done)
			{
				inner.SetCinematicBarsVisibility(visible, done);
			}

			public void SetCurtain(bool up)
			{
				inner.SetCurtain(up);
			}

			public void SetCurtainOverWorld(Action done)
			{
				inner.SetCurtainOverWorld(done);
			}

			public void FadeScreen(bool fadeIn, bool withLoading)
			{
				inner.FadeScreen(fadeIn, withLoading);
			}

			public void ShowFightSign(Action done)
			{
				Cue(FightCueKinds.FightSign, seconds: 1f);
				inner.ShowFightSign(done);
			}

			public void CameraZoom(string typeOfZoom, Action done)
			{
				Cue(FightCueKinds.Zoom, typeOfZoom, seconds: HeadlessCinematicPresenter.CameraZoomSeconds);
				inner.CameraZoom(typeOfZoom, done);
			}

			public void CameraFollowGroups(IList<UnitGroup> groups, float minX, float minY, float maxX, float maxY)
			{
				inner.CameraFollowGroups(groups, minX, minY, maxX, maxY);
			}

			public void CameraStartsAtPosition(Vector3 position)
			{
				Cue(FightCueKinds.Camera, points: new[] { position });
				inner.CameraStartsAtPosition(position);
			}

			public void SetCameraEase(Ease ease)
			{
				inner.SetCameraEase(ease);
			}

			public void CameraLooksAtPositions(List<Vector3> positions, float time, CinematicItemWithDelegate item)
			{
				Cue(FightCueKinds.Camera, seconds: time, points: positions);
				inner.CameraLooksAtPositions(positions, time, item);
			}

			public void ShakeCamera(float duration, CinematicItemWithDelegate item)
			{
				Cue(FightCueKinds.Shake, seconds: duration);
				inner.ShakeCamera(duration, item);
			}

			public void ShakeCameraInstant(float duration)
			{
				Cue(FightCueKinds.Shake, seconds: duration);
				inner.ShakeCameraInstant(duration);
			}

			public void BugShakeCamera()
			{
				inner.BugShakeCamera();
			}

			public void SetCameraTakenOver(bool takenOver)
			{
				inner.SetCameraTakenOver(takenOver);
			}

			public void OverrideCinematicOrthoSize(float orthoSize)
			{
				inner.OverrideCinematicOrthoSize(orthoSize);
			}

			public void OverrideIngameOrthoSize(float orthoSize)
			{
				inner.OverrideIngameOrthoSize(orthoSize);
			}

			public void RestoreCameraLimits()
			{
				inner.RestoreCameraLimits();
			}

			public void SetIngameHudVisibility(bool visible)
			{
				inner.SetIngameHudVisibility(visible);
			}

			public void SetIngameHudVisibilityFixed(bool visible)
			{
				inner.SetIngameHudVisibilityFixed(visible);
			}

			public void SetAutoShowHud(bool autoShow)
			{
				inner.SetAutoShowHud(autoShow);
			}

			public void ShowDialog(Dialog dialog, Action done)
			{
				FightCue cue = new FightCue { kind = FightCueKinds.Dialog, name = dialog?.id, text = dialog?.info?.mainText ?? dialog?.info?.narrator, frame = Frame };
				if (dialog?.info != null && !string.IsNullOrEmpty(dialog.info.mainWhoId))
				{
					cue.unit = fight.IndexOf(inner.FindCinematicUnit(dialog.info.mainWhoId));
				}
				int before = inner.RepliesTaken.Count;
				inner.ShowDialog(dialog, done);
				List<string> replies = inner.RepliesTaken.Skip(before).ToList();
				cue.state = replies.Count == 0 ? null : string.Join(", ", replies);
				fight.Cue(cue);
			}

			public void ShowComment(string cinematicId, string text, float time, Unit unit)
			{
				Cue(FightCueKinds.Comment, cinematicId, unit, text, time);
				inner.ShowComment(cinematicId, text, time, unit);
			}

			public void ShowMoveForwardButton(Action done)
			{
				inner.ShowMoveForwardButton(done);
			}

			public void ShowFightResume(Action done)
			{
				Cue(FightCueKinds.Screen, "victory");
				inner.ShowFightResume(done);
			}

			public void ShowDefeated(Action done)
			{
				Cue(FightCueKinds.Screen, "defeat");
				inner.ShowDefeated(done);
			}

			public void ShowNotification(string prefabName, Action done)
			{
				Cue(FightCueKinds.Notification, prefabName);
				inner.ShowNotification(prefabName, done);
			}

			public void ShowComic(string prefabName, Action done)
			{
				Cue(FightCueKinds.Comic, prefabName);
				inner.ShowComic(prefabName, done);
			}

			public void GoToVictoryScreen()
			{
				Cue(FightCueKinds.Screen, "victory");
				inner.GoToVictoryScreen();
			}

			public void PlaySound(string soundId)
			{
				if (fight.current != null && !string.IsNullOrWhiteSpace(soundId))
				{
					fight.sounded.Add(new SoundRecord { name = soundId.Trim(), frame = Frame });
				}
				inner.PlaySound(soundId);
			}

			public void PlayLoopableSound(string soundName, string id)
			{
				if (fight.current != null && !string.IsNullOrWhiteSpace(soundName))
				{
					fight.sounded.Add(new SoundRecord { name = soundName.Trim(), frame = Frame });
				}
				inner.PlayLoopableSound(soundName, id);
			}

			public void StopLoopableSound(string id)
			{
				inner.StopLoopableSound(id);
			}

			public void StopPlaylistMusic()
			{
				Cue(FightCueKinds.Music, "");
				inner.StopPlaylistMusic();
			}

			public void NextMusicInPlaylist()
			{
				inner.NextMusicInPlaylist();
			}

			public void PlayMusic(string track)
			{
				Cue(FightCueKinds.Music, track ?? "");
				inner.PlayMusic(track);
			}

			public void LoadSoundGroup(string groupName)
			{
				inner.LoadSoundGroup(groupName);
			}

			public void SetScenery(string id, string action, string state)
			{
				Cue(FightCueKinds.Scenery, id, text: state, state: action);
				inner.SetScenery(id, action, state);
			}

			public void SpawnPiece(string name, Vector3 position, string id)
			{
				Cue(FightCueKinds.Piece, name, state: id, points: new[] { position });
				inner.SpawnPiece(name, position, id);
			}

			public IEffect AddFxToPosition(string fxName, Vector3 position)
			{
				if (fight.current != null && !string.IsNullOrEmpty(fxName))
				{
					fight.heard.Add(new LookRecord { kind = LookRecords.AtPlace, name = fxName, frame = Frame, from = position, to = position, hex = Hex(fight.stage.board.PointToHexItem(position)) });
					Cue(FightCueKinds.Effect, fxName, points: new[] { position });
				}
				return inner.AddFxToPosition(fxName, position);
			}

			public IEffect AddFxToUnit(string fxName, Unit unit, bool independent)
			{
				if (fight.current != null && !string.IsNullOrEmpty(fxName) && unit != null && fight.labels.TryGetValue(unit, out string label))
				{
					fight.heard.Add(new LookRecord { kind = LookRecords.OnUnit, name = fxName, unit = label, hex = Hex(unit.HexGridItem), frame = Frame, from = unit.position, to = unit.position });
					Cue(FightCueKinds.Effect, fxName, unit);
				}
				return inner.AddFxToUnit(fxName, unit, independent);
			}

			public void SendEventToFXMega(GameObject target, string eventName)
			{
				inner.SendEventToFXMega(target, eventName);
			}

			public GameObject InstantiateGenericPrefab(string instanceName, string prefabName)
			{
				return inner.InstantiateGenericPrefab(instanceName, prefabName);
			}

			public GameObject SpawnProp(string propName, Vector3 position)
			{
				Cue(FightCueKinds.Piece, propName, points: new[] { position });
				return inner.SpawnProp(propName, position);
			}

			public void DestroyObject(GameObject target)
			{
				inner.DestroyObject(target);
			}

			public void AddClickInteraction(GameObject target, Action<GameObject> action)
			{
				inner.AddClickInteraction(target, action);
			}

			public IClickInteractive GetClickInteractive(GameObject target)
			{
				return inner.GetClickInteractive(target);
			}

			public void AddCinematicIds(GameObject target, List<string> cinematicIds)
			{
				inner.AddCinematicIds(target, cinematicIds);
			}

			public ExoSkeletonData ExoSkeletonDataFromUnit(Unit unit)
			{
				return inner.ExoSkeletonDataFromUnit(unit);
			}

			public void SpawnDebugSphere(Vector3 position, float size, Color color, float duration)
			{
				inner.SpawnDebugSphere(position, size, color, duration);
			}

			public GameObject FindGO(string name)
			{
				return inner.FindGO(name);
			}

			public void SendMessage(GameObject target, string methodName, object option, bool hasOption)
			{
				inner.SendMessage(target, methodName, option, hasOption);
			}
		}
	}
}
