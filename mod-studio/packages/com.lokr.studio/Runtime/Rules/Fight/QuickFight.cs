using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Battlechest.Common.Game.Gameboard;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends;
using Ironhide.Legends.Controller.Game;
using Ironhide.Legends.Controller.Game.Activities;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Game.Fight;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Ironhide.Legends.Model.Game.Units.Activities;
using Ironhide.Legends.Model.Game.Units.ActivityInterfaces;
using Ironhide.Legends.Model.Game.Units.Projectiles;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A quick fight with the game's own fight rules, headless, many turns long, kept apart from the stage's views between its steps (FightScope): its units on the rules' board (RulesBoard), the enemies played by the game's AI, the player's side by the player's orders (QuickFightParty) or the AI; Advance plays it on, beat by beat (a turn's start, an action, a round's end: FightBeat), until the player must give an order (Waiting: PlayerTurn, Reach, Use, UseAt, Walk, EndTurn) or it ends (won, lost, a draw after the most rounds, stuck); seeded, so the same setup and orders give the same beats. Dispose leaves nothing of it in the game's globals.</summary>
	public sealed partial class QuickFight : IDisposable
	{
		/// <summary>The most game frames one Advance plays before the fight counts as stuck (ten minutes of game time).</summary>
		public const int MostFrames = 60 * 60 * 10;

		/// <summary>The most problems kept (the game's errors repeat).</summary>
		public const int MostProblems = 40;

		/// <summary>The beats an Advance closes at most before it returns.</summary>
		public const int MostBeatsAtOnce = 64;

		private readonly List<Unit> units = new List<Unit>();

		private readonly Dictionary<Unit, string> labels = new Dictionary<Unit, string>();

		private readonly Dictionary<Unit, int> lastHitBy = new Dictionary<Unit, int>();

		private readonly HashSet<Unit> players = new HashSet<Unit>();

		private readonly HashSet<Unit> sideOfPlayer = new HashSet<Unit>();

		private readonly List<FightBeat> beats = new List<FightBeat>();

		private readonly List<FightBeat> closedNow = new List<FightBeat>();

		private readonly HashSet<(int unit, string status)> shown = new HashSet<(int unit, string status)>();

		private FightScope scope;

		private RulesMetagame metagame;

		private Stage stage;

		private CombatSimulation simulation;

		private AITurnRunner ai;

		private QuickFightParty party;

		private FightControl control;

		private FightBeat current;

		/// <summary>The looks the fight showed in the beat open now (LookRecorder), handed to it as it closes.</summary>
		private readonly List<LookRecord> heard = new List<LookRecord>();

		/// <summary>The sounds the fight asked for in the beat open now (LookRecorder), handed to it as it closes.</summary>
		private readonly List<SoundRecord> sounded = new List<SoundRecord>();

		/// <summary>The units passing their turn now on the way to another's (JumpTo), each passing until its turn ends.</summary>
		private readonly HashSet<Unit> passing = new HashSet<Unit>();

		/// <summary>The unit whose turn the fight is heading for (JumpTo, PlayUpTo), or null.</summary>
		private Unit headingTo;

		/// <summary>Whether the turns before headingTo's are skipped (JumpTo), else played by the AI (PlayUpTo).</summary>
		private bool skipping;

		private int beatStart;

		private UnitGroup? winner;

		private PlayerTurn turn;

		private bool carriedNothing;

		private (Unit user, Unit target, string ability)? walkUp;

		private QuickFight(FightSetup setup)
		{
			Setup = setup.Copy();
			started = setup.Copy();
		}

		/// <summary>The fight as it was set up.</summary>
		public FightSetup Setup { get; }

		/// <summary>How it stands (FightStates).</summary>
		public string State { get; private set; } = FightStates.Playing;

		/// <summary>Whether it has ended.</summary>
		public bool Over => FightStates.Over(State);

		/// <summary>Every beat closed so far, in order.</summary>
		public IReadOnlyList<FightBeat> Beats => beats;

		/// <summary>The round being played.</summary>
		public int Round { get; private set; } = 1;

		/// <summary>The player's turn while it waits for an order, or null.</summary>
		public PlayerTurn Turn => State == FightStates.Waiting ? turn : null;

		/// <summary>The cards of the player's unit as the fight began (its abilities the player can order, as a turn of its lists them), so the page keeps their room before its first turn; empty when it has none or the fight couldn't start.</summary>
		public List<PlayerAbility> FirstCards { get; private set; } = new List<PlayerAbility>();

		/// <summary>Why the fight failed or stopped, as codes with a value (CastProblem: unknown units, a hex taken or off the board, the game's errors and exceptions).</summary>
		public List<CastProblem> Problems { get; } = new List<CastProblem>();

		/// <summary>When it is stuck: who was acting and what was still busy, in the game's words.</summary>
		public string Stall { get; private set; }

		/// <summary>The last order the player gave did nothing (the unit stayed idle); cleared by the next order.</summary>
		public bool OrderDidNothing => carriedNothing;

		/// <summary>The fight's end in numbers once it is over (else null).</summary>
		public FightSummary Summary { get; private set; }

		/// <summary>The fight's units as they stand now (the last closed beat's, or as they started).</summary>
		public IReadOnlyList<FightUnitState> Units => beats.Count > 0 ? beats[beats.Count - 1].units : new List<FightUnitState>();

		/// <summary>The real time Advance took last, in milliseconds.</summary>
		public double LastAdvanceMs { get; private set; }

		/// <summary>The real time every Advance took together, in milliseconds.</summary>
		public double AdvanceMs { get; private set; }

		/// <summary>Sets a fight up in this content and starts it (its first beat, the units standing where they start, closed; Advance plays on); a setup that can't be played comes back failed, with its problems.</summary>
		public static QuickFight Start(ContentSet content, FightSetup setup)
		{
			QuickFight fight = new QuickFight(setup ?? throw new ArgumentNullException(nameof(setup)));
			fight.content = content;
			fight.scope = fight.MakeScope(content ?? throw new ArgumentNullException(nameof(content)));
			using (fight.scope.Enter())
			{
				fight.Guarded(fight.Build);
			}
			return fight;
		}

		/// <summary>Whether the player plays a unit now: one played by hand (PlayByHand: the player's own, or any other, an enemy too), unless the AI plays the player's side and it is on it, or the fight is heading for another unit's turn (PlayUpTo, JumpTo).</summary>
		internal bool PlayerPlays(Unit unit)
		{
			return players.Contains(unit) && !Over && !(Setup.aiPlaysPlayer && sideOfPlayer.Contains(unit)) && (headingTo == null || headingTo == unit);
		}

		/// <summary>Whether a unit (an index into Units) is played by hand (else by the game's AI).</summary>
		public bool ByHand(int unit)
		{
			return unit >= 0 && unit < units.Count && players.Contains(units[unit]);
		}

		/// <summary>Has the player play a unit (an index into Units) by hand from now on, an enemy too (so an enemy character is tried as the player plays it), or gives it to the game's AI (an enemy to the fight's own AI, as it starts; one of the player's side to the AI deciding as the side's does); the unit waiting for the player's order, given to the AI, has the rest of its turn played by it. The round marker always plays itself.</summary>
		public void PlayByHand(int unit, bool byHand)
		{
			if (unit < 0 || unit >= units.Count || Over || units[unit].unitGroup == UnitGroup.TurnMaker)
			{
				return;
			}
			Note(f => f.PlayByHand(unit, byHand));
			Unit played = units[unit];
			if (byHand)
			{
				players.Add(played);
			}
			else
			{
				players.Remove(played);
			}
			if (!sideOfPlayer.Contains(played))
			{
				played.isAI = !byHand;
			}
			if (!byHand && State == FightStates.Waiting && party.WaitingUnit == played)
			{
				State = FightStates.Playing;
			}
		}

		/// <summary>The unit (an index) whose turn the fight is heading for (JumpTo, PlayUpTo), or -1.</summary>
		public int HeadingTo => headingTo == null ? -1 : IndexOf(headingTo);

		/// <summary>Whether the fight heads for a unit's turn by skipping the turns between (JumpTo), else by playing them (PlayUpTo).</summary>
		public bool Skipping => headingTo != null && skipping;

		/// <summary>Makes it a unit's turn (an index into Units) straight away, the game's own turn order kept: the turn playing now ends (an action already under way finishes first) and every turn between is skipped, each unit passing its turn at once as the game passes a unit no one plays (FightControl.PassesTurn: its statuses, cooldowns and burns still tick, and a round's end between ticks as it does); null when taken (Advance gets there), else why not (FightJumps).</summary>
		public string JumpTo(int unit)
		{
			return Head(unit, true);
		}

		/// <summary>Plays every turn before a unit's (an index into Units) with the game's AI, the units played by hand too, until that unit's turn starts; null when taken (Advance gets there), else why not (FightJumps).</summary>
		public string PlayUpTo(int unit)
		{
			return Head(unit, false);
		}

		private string Head(int unit, bool skip)
		{
			if (Over || scope == null || scope.Disposed || control == null)
			{
				return FightJumps.Over;
			}
			if (unit < 0 || unit >= units.Count)
			{
				return FightJumps.NotInOrder;
			}
			Unit target = units[unit];
			if (target.states.IsOn("DEAD") || !stage.units.Contains(target))
			{
				return FightJumps.Defeated;
			}
			if (target.unitGroup == UnitGroup.TurnMaker || target.states.IsOn("NOT_IN_INITIATIVE_BAR") || !stage.initiative.units.Contains(target))
			{
				return FightJumps.NotInOrder;
			}
			if (control.ActiveUnit == target)
			{
				return FightJumps.ItsTurn;
			}
			Note(f => f.Head(unit, skip));
			headingTo = target;
			skipping = skip;
			if (!skip)
			{
				if (State == FightStates.Waiting)
				{
					State = FightStates.Playing;
				}
				return null;
			}
			using (scope.Enter())
			{
				Guarded(() =>
				{
					Unit active = control.ActiveUnit;
					if (State == FightStates.Waiting && party.WaitingUnit != null && party.WaitingUnit == active)
					{
						carriedNothing = false;
						party.Pending = new FightOrder { kind = FightOrder.EndTurn };
					}
					else if (active != null && active.unitGroup != UnitGroup.TurnMaker)
					{
						Pass(active);
					}
				});
			}
			if (State == FightStates.Waiting)
			{
				State = FightStates.Playing;
			}
			return null;
		}

		/// <summary>Has a unit pass its turn (the game's PASSES_TURN) until its turn ends.</summary>
		private void Pass(Unit unit)
		{
			if (passing.Add(unit) && !unit.states.IsOn(FightControl.PassesTurn))
			{
				unit.states.Enable(FightControl.PassesTurn);
			}
		}

		/// <summary>A unit's turn started while heading for another's: reached (the heading ends), or one between, skipped (it passes, said in its beat) when jumping.</summary>
		private void Heading(Unit unit, int index)
		{
			if (headingTo == null || unit.unitGroup == UnitGroup.TurnMaker)
			{
				return;
			}
			if (unit == headingTo)
			{
				headingTo = null;
				return;
			}
			if (skipping)
			{
				Pass(unit);
				Add(new FightEvent { kind = FightEventKinds.Skipped, unit = index });
			}
		}

		/// <summary>Has the game's AI play the player's side from now on, or gives it back to the player.</summary>
		public void AiPlaysPlayer(bool on)
		{
			Note(f => f.AiPlaysPlayer(on));
			Setup.aiPlaysPlayer = on;
			if (on && State == FightStates.Waiting)
			{
				State = FightStates.Playing;
			}
		}

		/// <summary>Plays on until at least one more beat closes (at most most), the player must give an order (Waiting) or the fight ends; returns the beats closed meanwhile.</summary>
		public IReadOnlyList<FightBeat> Advance(int most = 1)
		{
			closedNow.Clear();
			if (Over || scope == null || scope.Disposed)
			{
				return closedNow.ToList();
			}
			(int frame, string state, int closed) before = (Frame, State, beats.Count);
			System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
			using (scope.Enter())
			{
				AIExperiment.Decided += Thought;
				try
				{
					Guarded(() => Run(Math.Max(1, Math.Min(MostBeatsAtOnce, most))));
				}
				finally
				{
					AIExperiment.Decided -= Thought;
				}
			}
			if (before != (Frame, State, beats.Count))
			{
				Note(f => f.Advance(most), advance: true);
			}
			KeepTurnStart();
			LastAdvanceMs = watch.Elapsed.TotalMilliseconds;
			AdvanceMs += LastAdvanceMs;
			return closedNow.ToList();
		}

		/// <summary>Plays the fight to its end (at most mostAdvances Advances): each time the player's unit waits, order gives it an order through Use, UseAt, Walk or EndTurn (null, or one refused or doing nothing: the turn is ended); returns the state it ended in.</summary>
		public string PlayOut(Func<QuickFight, string> order = null, int mostAdvances = 4000)
		{
			for (int i = 0; i < mostAdvances && !Over; i++)
			{
				if (State == FightStates.Waiting)
				{
					string refused = OrderDidNothing || order == null ? FightRefusals.NothingHappened : order(this);
					if (refused != null || State == FightStates.Waiting)
					{
						EndTurn();
					}
				}
				Advance(MostBeatsAtOnce);
			}
			return State;
		}

		/// <summary>Uses an ability of the player's unit on a unit (an index into Units); null when the order is taken (Advance carries it out), else why not (FightRefusals). A melee ability on a unit farther than next to it only walks up to it, as the game's confirm does: the turn then waits again (Turn.walkedUpTo), and a second Use uses it. One aimed at a hex is aimed at the unit's hex, as the game's click on a unit aims it (an area put down there; one that needs an empty hex refused as Taken).</summary>
		public string Use(string ability, int target)
		{
			return Order(new FightOrder { kind = FightOrder.UseOnUnit, ability = ability, target = target });
		}

		/// <summary>Uses an ability of the player's unit at a hex (on the unit standing there for an ability aimed at units); null when the order is taken, else why not (FightRefusals).</summary>
		public string UseAt(string ability, BoardHex hex)
		{
			return Order(new FightOrder { kind = FightOrder.UseAtHex, ability = ability, hex = hex });
		}

		/// <summary>Walks the player's unit to a hex it can reach this action; null when the order is taken, else why not (FightRefusals).</summary>
		public string Walk(BoardHex hex)
		{
			return Order(new FightOrder { kind = FightOrder.Walk, hex = hex });
		}

		/// <summary>Ends the player's unit's turn; null when the order is taken, else why not (FightRefusals).</summary>
		public string EndTurn()
		{
			return Order(new FightOrder { kind = FightOrder.EndTurn });
		}

		/// <summary>Where an ability of the player's unit reaches from where it stands (its hexes and the units it can be used on now), and aimed at a unit (an index, -1: none) or a hex, its area there and why it can't be used on it (FightRefusals, or null); null while the fight isn't waiting for the player.</summary>
		public PlayerReach Reach(string ability, int aimUnit = -1, BoardHex? aimHex = null)
		{
			if (State != FightStates.Waiting || party.WaitingUnit == null)
			{
				return null;
			}
			PlayerReach reach = null;
			using (scope.Enter())
			{
				Guarded(() => reach = ReachOf(party.WaitingUnit, ability, aimUnit, aimHex));
			}
			return reach;
		}

		/// <summary>Puts the fight away: what it left in the game's globals reset, the program's put back.</summary>
		public void Dispose()
		{
			if (scope == null || scope.Disposed)
			{
				return;
			}
			using (scope.Enter())
			{
				try
				{
					simulation?.Dispose();
				}
				catch (Exception exception)
				{
					Debug.LogWarning("STUDIO_QUICKFIGHT putting the fight away threw: " + exception);
				}
				PutEncounterAway();
				metagame?.UseEncounterSession(null);
			}
			scope.Dispose();
		}

		private void Guarded(Action step)
		{
			Application.LogCallback collect = (message, stack, type) =>
			{
				if (Problems.Count < MostProblems && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !ShippedErrors.Patterns.Any(known => known.IsMatch(message)))
				{
					Problems.Add(CastProblem.Of(CastProblems.GameError, message.Split('\n')[0]));
				}
			};
			Application.logMessageReceived += collect;
			try
			{
				step();
			}
			catch (Exception exception)
			{
				State = FightStates.Failed;
				Problems.Add(CastProblem.Of(CastProblems.Exception, exception.GetType().Name + ": " + exception.Message));
				Debug.LogWarning("STUDIO_QUICKFIGHT the fight threw: " + exception);
				Finish();
			}
			finally
			{
				Application.logMessageReceived -= collect;
			}
		}

		private void Build()
		{
			if (Setup.OnBattlefield)
			{
				BuildEncounter();
				return;
			}
			IDictionary<string, UnitDefinition> definitions = UnityDefinitionsParser.instance.Definitions;
			foreach (FightMember member in Setup.members)
			{
				if (string.IsNullOrEmpty(member.unit) || !definitions.ContainsKey(member.unit))
				{
					Problems.Add(CastProblem.Of(CastProblems.UnknownUnit, member.unit ?? ""));
				}
				else if (!RulesBoard.Contains(member.hex) || Setup.rocks != null && Setup.rocks.Contains(member.hex))
				{
					Problems.Add(CastProblem.Of(CastProblems.OffTheBoard, member.hex.ToString()));
				}
				foreach (string skill in member.skills ?? new List<string>())
				{
					if (!AbilitiesDefinitions.instance.abilities.ContainsKey(skill ?? ""))
					{
						Problems.Add(CastProblem.Of(CastProblems.UnknownAbility, skill ?? ""));
					}
				}
			}
			if (!Setup.members.Any(m => m.ally) || !Setup.members.Any(m => !m.ally))
			{
				Problems.Add(CastProblem.Of(FightProblems.OneSided, ""));
			}
			foreach (IGrouping<BoardHex, FightMember> taken in Setup.members.GroupBy(m => m.hex).Where(g => g.Count() > 1))
			{
				Problems.Add(CastProblem.Of(FightProblems.HexTaken, taken.Key.ToString()));
			}
			if (Problems.Count > 0)
			{
				State = FightStates.Failed;
				Finish();
				return;
			}
			QuickFightEncounter encounter = new QuickFightEncounter(Setup.seed);
			metagame.UseEncounterSession(encounter);
			encounter.StartEncounters();
			metagame.EncounterManager.LoadEncounterLogic(EncounterSession.DefaultLogic);
			stage = new Stage();
			Stage.instance = stage;
			DuelScenario.Seed(stage, Setup.seed);
			simulation = new CombatSimulation(stage, Setup.seed);
			metagame.Clock = simulation.Clock;
			stage.CreateBoard(RulesBoard.HexSize, RulesBoard.Offset, RulesBoard.Width, RulesBoard.Height);
			RulesCaster.Block(stage, Setup.rocks);
			party = new QuickFightParty(this, Setup.seed + 1);
			foreach (FightMember member in Setup.members)
			{
				Unit unit = Place(member);
				if (member.ally)
				{
					sideOfPlayer.Add(unit);
				}
				if (member.player)
				{
					players.Add(unit);
					unit.isAI = false;
				}
			}
			EncounterSetup.AddTurnMarker(stage);
			EncounterScenario.PlaceUnitsOnBoard(stage);
			stage.initiative.RefreshInitiativeOrder();
			try
			{
				FirstCards = players.Count > 0 ? CardsOf(players.First()) : new List<PlayerAbility>();
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("STUDIO_QUICKFIGHT the player's cards couldn't be read before the fight: " + exception.Message);
			}
			control = stage.Control;
			Listen();
			LookRecorder looks = new LookRecorder(stage.Presentation, heard, () => current != null, () => simulation.Clock.FrameCount - beatStart, unit => labels.TryGetValue(unit, out string label) ? (label, Hex(unit.HexGridItem)) : ((string, BoardHex)?)null, sounded);
			stage.Presentation = looks;
			Events.instance.AddListener<EntityAddedEvent>(looks.Added);
			ai = new AITurnRunner(stage) { Party = party };
			ai.BeforeDecision = Decided;
			stage.TurnDriver = ai;
			simulation.Tick();
			Open(FightBeatKinds.Start, -1);
			stage.StartFight();
		}

		private Unit Place(FightMember member)
		{
			UnitDefinition definition = UnityDefinitionsParser.instance.Definitions[member.unit];
			if (member.skills != null)
			{
				definition = definition.Clone();
				definition.skills = member.skills.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
			}
			HexGridItem<GameHexGridItemData> hex = stage.board.GetHexItem(new OffsetCoord(member.hex.column, member.hex.row));
			Unit unit = new Unit(hex.data.position, !member.ally, "", UnitClass.Generic, member.ally ? UnitGroup.GoodSide : UnitGroup.BadSide, definition);
			unit.isAI = !member.ally;
			unit.HexGridItem = hex;
			simulation.AddUnit(unit);
			Join(unit);
			made[unit] = (member.unit, member.skills?.ToList());
			return unit;
		}

		private int Join(Unit unit)
		{
			int index = units.IndexOf(unit);
			if (index >= 0)
			{
				return index;
			}
			string id = unit.unitDefinition?.id ?? "?";
			string label = id;
			for (int n = 2; labels.Values.Contains(label); n++)
			{
				label = id + "#" + n;
			}
			labels[unit] = label;
			units.Add(unit);
			return units.Count - 1;
		}

		private int IndexOf(Unit unit)
		{
			return unit == null ? -1 : units.IndexOf(unit);
		}

		private int IndexOf(Entity source)
		{
			switch (source)
			{
				case Unit unit:
					return IndexOf(unit);
				case Projectile projectile:
					return IndexOf(projectile.ability?.Owner ?? projectile.modifier?.Source);
				default:
					return -1;
			}
		}

		private void Listen()
		{
			control.TurnStarted += unit =>
			{
				walkUp = null;
				if (unit.unitGroup == UnitGroup.TurnMaker)
				{
					Open(FightBeatKinds.Round, -1);
					return;
				}
				int index = Join(unit);
				turnsStarted++;
				Open(FightBeatKinds.Turn, index);
				Heading(unit, index);
			};
			control.TurnEnded += unit =>
			{
				if (passing.Remove(unit) && unit.states.IsOn(FightControl.PassesTurn))
				{
					unit.states.Disable(FightControl.PassesTurn);
				}
				if (unit.unitGroup != UnitGroup.TurnMaker)
				{
					Add(new FightEvent { kind = FightEventKinds.TurnEnded, unit = IndexOf(unit) });
				}
			};
			control.RoundStarted += round =>
			{
				Round = round;
				Add(new FightEvent { kind = FightEventKinds.Round, amount = round });
			};
			control.HexEntered += unit => Add(new FightEvent { kind = FightEventKinds.Step, unit = IndexOf(unit), hex = Hex(unit.HexGridItem), hasHex = unit.HexGridItem != null });
			control.UnitAdded += unit =>
			{
				bool known = units.Contains(unit);
				int index = Join(unit);
				if (!known)
				{
					if (unit.unitGroup == UnitGroup.GoodSide)
					{
						sideOfPlayer.Add(unit);
					}
					Add(new FightEvent { kind = FightEventKinds.Joined, unit = index, hex = Hex(unit.HexGridItem), hasHex = unit.HexGridItem != null });
				}
			};
			control.UnitRemoved += unit =>
			{
				if (unit == headingTo)
				{
					headingTo = null;
				}
				Add(new FightEvent { kind = FightEventKinds.Left, unit = IndexOf(unit) });
			};
			control.UnitDied += unit =>
			{
				if (unit == headingTo)
				{
					headingTo = null;
				}
				Add(new FightEvent { kind = FightEventKinds.Died, unit = IndexOf(unit), other = lastHitBy.TryGetValue(unit, out int by) ? by : -1 });
			};
			control.FightEnded += side => winner = side;
			control.DamageTaken += e =>
			{
				int by = IndexOf(e.source);
				if (by >= 0)
				{
					lastHitBy[e.unit] = by;
				}
				Add(new FightEvent { kind = FightEventKinds.Damage, unit = IndexOf(e.unit), other = by, amount = e.damage, healthLost = e.healthLost, armorBroken = e.armorBroken, damageType = e.damageType.ToString(), ability = e.instigator });
			};
			control.ModifierAdded += e =>
			{
				if (!e.passive)
				{
					shown.Add((IndexOf(e.unit), e.modifierId));
					Add(new FightEvent { kind = FightEventKinds.StatusOn, unit = IndexOf(e.unit), other = IndexOf(e.source), status = e.modifierId, turns = e.duration, ability = e.instigator });
				}
			};
			control.ModifierRemoved += e =>
			{
				if (shown.Remove((IndexOf(e.unit), e.modifierId)))
				{
					Add(new FightEvent { kind = FightEventKinds.StatusOff, unit = IndexOf(e.unit), status = e.modifierId });
				}
			};
			control.AbilityUsed += e =>
			{
				if (e.abilityId == "Move")
				{
					return;
				}
				Unit first = e.targets != null && e.targets.Count > 0 ? e.targets[0] : null;
				HexGridItem<GameHexGridItemData> at = first != null ? first.HexGridItem : stage.board.PointToHexItem(e.point);
				Add(new FightEvent { kind = FightEventKinds.Used, unit = IndexOf(e.unit), other = IndexOf(first), ability = e.abilityId, hex = Hex(at), hasHex = at != null });
				string voice = e.unit?.unitDefinition?.soundConfig?.ClipFor("useSkill");
				if (current != null && !string.IsNullOrWhiteSpace(voice))
				{
					sounded.Add(new SoundRecord { name = voice.Trim(), frame = simulation.Clock.FrameCount - beatStart });
				}
			};
			Events.instance.AddListener<UnitMissedAttack>(e => Add(new FightEvent { kind = FightEventKinds.Missed, unit = IndexOf(e.target), other = IndexOf(e.unit) }));
			Events.instance.AddListener<UnitEvadedAttack>(e => Add(new FightEvent { kind = FightEventKinds.Dodged, unit = IndexOf(e.target), other = IndexOf(e.unit) }));
			Events.instance.AddListener<UnitHealedEvent>(e =>
			{
				if (e.target != null && e.healedAmount > 0)
				{
					Add(new FightEvent { kind = FightEventKinds.Healed, unit = IndexOf(e.target), amount = e.healedAmount });
				}
			});
		}

		private void Decided()
		{
			Unit active = control.ActiveUnit;
			if (active == null || active.unitGroup == UnitGroup.TurnMaker)
			{
				return;
			}
			Open(FightBeatKinds.Action, IndexOf(active));
		}

		/// <summary>Keeps the game's AI's reasoning with the action it chose (the beat Decided opened for its unit), as Watch it think keeps it.</summary>
		private void Thought(AIEvaluationLog log)
		{
			if (current == null || current.kind != FightBeatKinds.Action || log?.unit == null || !labels.ContainsKey(log.unit) || IndexOf(log.unit) != current.actor)
			{
				return;
			}
			try
			{
				current.why = Lokr.Studio.Ai.AiFight.Decision(log, beats.Count + 1, Round, log.unit, labels, stage);
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_QUICKFIGHT the AI's reasoning couldn't be kept: " + exception.Message);
			}
		}

		private void Add(FightEvent e)
		{
			if (current == null || e.unit < 0 && e.kind != FightEventKinds.Round)
			{
				return;
			}
			e.frame = simulation.Clock.FrameCount - beatStart;
			current.events.Add(e);
		}

		private void Open(string kind, int actor)
		{
			Close();
			current = new FightBeat { number = beats.Count, kind = kind, actor = actor, round = Round };
			beatStart = simulation.Clock.FrameCount;
		}

		private void Close()
		{
			if (current == null)
			{
				return;
			}
			current.frames = simulation.Clock.FrameCount - beatStart;
			current.looks = heard.ToList();
			heard.Clear();
			current.sounds = sounded.ToList();
			sounded.Clear();
			if (current.kind == FightBeatKinds.Action && current.events.Count == 0)
			{
				current = null;
				return;
			}
			current.number = beats.Count;
			current.units = Snapshot();
			if (current.kind == FightBeatKinds.Turn && beats.Count > 0)
			{
				ArmorBack(beats[beats.Count - 1].units, current);
			}
			current.order = control == null ? new List<int>() : control.TurnOrder.Select(IndexOf).Where(i => i >= 0).ToList();
			current.roundEnd = RoundEnd();
			beats.Add(current);
			closedNow.Add(current);
			current = null;
		}

		/// <summary>How many units of the turn order (as FightBeat.order lists them, from the unit whose turn it is) play before the round marker's turn ends the round.</summary>
		private int RoundEnd()
		{
			if (stage?.initiative == null)
			{
				return -1;
			}
			List<Unit> order = stage.initiative.units;
			int start = Math.Max(0, stage.initiative.index);
			int before = 0;
			for (int i = 0; i < order.Count; i++)
			{
				Unit unit = order[(start + i) % order.Count];
				if (unit.unitGroup == UnitGroup.TurnMaker)
				{
					return before;
				}
				if (!unit.states.IsOn("DEAD") && IndexOf(unit) >= 0)
				{
					before++;
				}
			}
			return before;
		}

		/// <summary>Notes, at the start of a turn's beat, each unit whose armor rose since the beat before (armor coming back as the turn starts), which no event of the game's says.</summary>
		private static void ArmorBack(List<FightUnitState> before, FightBeat turn)
		{
			if (before == null)
			{
				return;
			}
			List<FightEvent> back = new List<FightEvent>();
			foreach (FightUnitState now in turn.units)
			{
				FightUnitState was = before.FirstOrDefault(u => u.index == now.index);
				if (was != null && !now.dead && !now.gone && now.armor > was.armor + 0.01f)
				{
					back.Add(new FightEvent { kind = FightEventKinds.ArmorBack, unit = now.index, amount = now.armor - was.armor, frame = 0 });
				}
			}
			turn.events.InsertRange(0, back);
		}

		private List<FightUnitState> Snapshot()
		{
			List<FightUnitState> list = new List<FightUnitState>();
			for (int i = 0; i < units.Count; i++)
			{
				Unit unit = units[i];
				FightUnitState state = new FightUnitState
				{
					index = i,
					label = labels[unit],
					unit = unit.unitDefinition?.id,
					ally = sideOfPlayer.Contains(unit) || unit.unitGroup == UnitGroup.GoodSide,
					player = players.Contains(unit),
					hex = Hex(unit.HexGridItem),
					health = unit.stats.GetStatValue("health"),
					healthMax = unit.stats.GetStatValue("health_max"),
					armor = unit.stats.GetStatValue("armor"),
					armorMax = unit.stats.GetStatValue("armor_max"),
					actions = unit.stats.GetStatValue(Unit.ACTIONSAVAILABLE),
					dead = unit.states.IsOn("DEAD"),
					gone = !stage.units.Contains(unit),
					noBar = unit.states.IsOn("NO_LIFEBAR"),
					hidesDamage = unit.states.IsOn("HIDE_DAMAGE"),
					notInOrder = unit.states.IsOn("NOT_IN_INITIATIVE_BAR")
				};
				foreach (ModifierInstance modifier in unit.modifiers.Where(m => m != null && !m.IsPassive))
				{
					state.statuses.Add(modifier.ModifierId);
					state.statusTurns.Add(modifier.DurationCounter);
				}
				foreach (KeyValuePair<string, SkillActivityPointer> skill in unit.skills.Where(s => s.Value?.abilityInstance != null && s.Key != "Move"))
				{
					int left = skill.Value.abilityInstance.TurnsRemainingInCooldown;
					if (left > 0)
					{
						state.cooldowns.Add(skill.Key);
						state.cooldownTurns.Add(left);
					}
				}
				list.Add(state);
			}
			return list;
		}

		private static BoardHex Hex(HexGridItem<GameHexGridItemData> hex)
		{
			return hex == null ? new BoardHex(-1, -1) : new BoardHex(hex.offsetCoord.col, hex.offsetCoord.row);
		}

		private void Run(int most)
		{
			int frames = 0;
			while (true)
			{
				if (Over)
				{
					return;
				}
				if (party.Waiting && party.Pending == null && PlayerPlays(party.WaitingUnit))
				{
					turn = TurnOf(party.WaitingUnit);
					State = FightStates.Waiting;
					return;
				}
				State = FightStates.Playing;
				if (closedNow.Count >= most)
				{
					return;
				}
				simulation.Tick();
				ai.LateUpdate();
				frames++;
				if (flow != null)
				{
					NoteScript();
					if (EncounterEnded())
					{
						return;
					}
					if (frames >= MostFrames || simulation.Clock.FrameCount >= MostEncounterFrames)
					{
						Stall = EncounterScenario.DescribeStall(stage, simulation);
						End(FightStates.Stuck);
						return;
					}
					continue;
				}
				if (winner.HasValue)
				{
					End(winner == UnitGroup.GoodSide ? FightStates.Won : FightStates.Lost);
					return;
				}
				if (!stage.isFighting)
				{
					Stall = EncounterScenario.DescribeStall(stage, simulation);
					End(FightStates.Stuck);
					return;
				}
				if (Round > Setup.maxRounds)
				{
					End(FightStates.Draw);
					return;
				}
				if (frames >= MostFrames)
				{
					Stall = EncounterScenario.DescribeStall(stage, simulation);
					End(FightStates.Stuck);
					return;
				}
			}
		}

		private void End(string state)
		{
			Close();
			State = state;
			Finish();
		}

		private void Finish()
		{
			Summary = FightSummary.Of(beats, State, Round);
		}

		private string Order(FightOrder order)
		{
			if (State != FightStates.Waiting || party?.WaitingUnit == null)
			{
				return FightRefusals.NotYourTurn;
			}
			string refusal = null;
			using (scope.Enter())
			{
				Guarded(() => refusal = Check(party.WaitingUnit, order));
			}
			if (refusal != null)
			{
				return refusal;
			}
			FightOrder kept = order.Copy();
			Note(f => f.Order(kept.Copy()));
			carriedNothing = false;
			party.Pending = order;
			State = FightStates.Playing;
			return null;
		}

		private string Check(Unit unit, FightOrder order)
		{
			switch (order.kind)
			{
				case FightOrder.EndTurn:
					return null;
				case FightOrder.Walk:
					unit.moveController.Calculate();
					return Walkable(unit).Contains(order.hex) ? null : FightRefusals.CantWalk;
				case FightOrder.UseAtHex:
				{
					HexGridItem<GameHexGridItemData> hex = OnBoard(order.hex) ? stage.board.GetHexItem(new OffsetCoord(order.hex.column, order.hex.row)) : null;
					if (hex == null)
					{
						return FightRefusals.OutOfReach;
					}
					MoveAndSkillInterface face = Face(unit, order.ability);
					if (face == null)
					{
						return FightRefusals.UnknownAbility;
					}
					if (face.TargetsUnits)
					{
						Unit there = stage.units.FirstOrDefault(u => u.HexGridItem == hex && !u.states.IsOn("DEAD") && u.unitGroup != UnitGroup.TurnMaker);
						if (there == null)
						{
							return FightRefusals.WrongTarget;
						}
						order.kind = FightOrder.UseOnUnit;
						order.target = IndexOf(there);
						return Check(unit, order);
					}
					PlayerReach reach = ReachOf(unit, order.ability, -1, order.hex);
					return reach.refusal;
				}
				case FightOrder.UseOnUnit:
				{
					if (order.target < 0 || order.target >= units.Count)
					{
						return FightRefusals.WrongTarget;
					}
					MoveAndSkillInterface aimed = Face(unit, order.ability);
					Unit standing = units[order.target];
					if (aimed != null && !aimed.TargetsUnits && standing.HexGridItem != null && !standing.states.IsOn("DEAD"))
					{
						order.kind = FightOrder.UseAtHex;
						order.hex = Hex(standing.HexGridItem);
						return Check(unit, order);
					}
					return ReachOf(unit, order.ability, order.target, null).refusal;
				}
				default:
					return FightRefusals.WrongTarget;
			}
		}

		/// <summary>Carries out an order of the player for its unit as the player's input does (the activity's controller choosing the target, a walk along the unit's path); notes when the unit did nothing with it, and a melee ability ordered on a unit farther than next to it, which the game's confirm only walks up to (a second order uses it).</summary>
		internal void Carry(Unit unit, FightOrder order)
		{
			walkUp = null;
			InterfaceDataRepository.instance.disableRender = true;
			try
			{
				switch (order.kind)
				{
					case FightOrder.EndTurn:
						stage.EndTurnByUser();
						return;
					case FightOrder.Walk:
					{
						unit.moveController.Calculate();
						HexGridItem<GameHexGridItemData> hex = stage.board.GetHexItem(new OffsetCoord(order.hex.column, order.hex.row));
						List<HexGridItem<GameHexGridItemData>> path = unit.moveController.GetPath(hex);
						if (path != null && path.Count > 0)
						{
							unit.UseSkill("Move", new ActivityOptionsMove(MoveAndSkillInterface.WalkablePath(unit, path)));
						}
						break;
					}
					case FightOrder.UseOnUnit:
					{
						MoveAndSkillController controller = Controller(unit, order.ability);
						if (controller != null)
						{
							Unit target = units[order.target];
							MoveAndSkillInterface face = Face(unit, order.ability);
							if (face != null && face.IsMelee && !face.IsCloseToEnemy(unit, target))
							{
								walkUp = (unit, target, order.ability);
							}
							controller.OnSelectUnit(target, confirmButtonPressed: true);
							controller.OnSelectUnit(target, confirmButtonPressed: true);
						}
						break;
					}
					case FightOrder.UseAtHex:
					{
						MoveAndSkillController controller = Controller(unit, order.ability);
						if (controller != null)
						{
							Vector2 point = stage.board.GetHexItem(new OffsetCoord(order.hex.column, order.hex.row)).data.position;
							controller.OnSelectPoint(point);
							controller.OnSelectPoint(point, confirmButtonPressed: true);
						}
						break;
					}
				}
			}
			finally
			{
				InterfaceDataRepository.instance.disableRender = false;
			}
			carriedNothing = unit.isIdle && stage.turnActionController.TurnActionFinished;
		}

		/// <summary>The activity's controller of an ability, readied as the player's click on its button readies it, to hand it the player's selection (a unit twice, once to aim and once to confirm, or a point, as the replay plays a skill); null when the unit has no such ability.</summary>
		private static MoveAndSkillController Controller(Unit unit, string ability)
		{
			if (!unit.skills.TryGetValue(ability ?? "", out SkillActivityPointer skill) || !(skill.activity.GetControllerInstance() is MoveAndSkillController controller) || !(skill.activity.GetInterfaceInstance() is MoveAndSkillInterface face))
			{
				return null;
			}
			controller.ActivityId = skill.activityId;
			controller.SetInterface(face);
			return controller;
		}

		private static MoveAndSkillInterface Face(Unit unit, string ability)
		{
			return unit.skills.TryGetValue(ability ?? "", out SkillActivityPointer pointer) && pointer.IsInteractive ? pointer.activity?.GetInterfaceInstance() as MoveAndSkillInterface : null;
		}

		private static List<BoardHex> Walkable(Unit unit)
		{
			if (!unit.CanDoStuff() || unit.states.IsOn("ROOTED"))
			{
				return new List<BoardHex>();
			}
			return InterfaceDataRepository.instance.reachableHexes.walkables.Where(h => h != null && h.data.isPassable && !h.data.hasObstacle).Select(Hex).Distinct().ToList();
		}

		private PlayerTurn TurnOf(Unit unit)
		{
			PlayerTurn playerTurn = new PlayerTurn
			{
				unit = IndexOf(unit),
				actions = unit.stats.GetStatValue(Unit.ACTIONSAVAILABLE),
				actionsMost = unit.stats.GetStatValue(Unit.ACTIONSAVAILABLE_MAX),
				walkLeft = unit.states.IsOn("ROOTED") ? 0 : Mathf.Max(0, Mathf.RoundToInt(unit.stats.GetStatValue(Unit.WALK_SPEED_AVAILABLE))),
				walkMost = Mathf.Max(0, Mathf.RoundToInt(unit.stats.GetStatValue("walkSpeed")))
			};
			unit.moveController.Calculate();
			playerTurn.walk = Walkable(unit);
			playerTurn.abilities = CardsOf(unit);
			if (walkUp.HasValue && walkUp.Value.user == unit && WalkedUpTo(unit, walkUp.Value.target, walkUp.Value.ability))
			{
				playerTurn.walkedUpTo = IndexOf(walkUp.Value.target);
				playerTurn.walkedUpWith = walkUp.Value.ability;
			}
			return playerTurn;
		}

		/// <summary>Whether a unit stands next to the unit its melee ability's order walked it up to, which still stands and can be aimed at (so a second order uses the ability on it).</summary>
		private static bool WalkedUpTo(Unit unit, Unit target, string ability)
		{
			MoveAndSkillInterface face = Face(unit, ability);
			return face != null && target.HexGridItem != null && unit.HexGridItem != null && !target.states.IsOn("DEAD") && face.IsPossibleTargetIgnoringPosition(target) && face.IsCloseToEnemy(unit, target);
		}

		/// <summary>The abilities a unit of the player's can be ordered to use (its skills the player picks, passive ones and walking left out), its basic one first, then in its unit's order, as the game's skill bar lists them (SkillsBar: the unit's skills as it was given them, the default attack first), each with its icon and the game's tooltip (Tooltip).</summary>
		private static List<PlayerAbility> CardsOf(Unit unit)
		{
			List<PlayerAbility> abilities = new List<PlayerAbility>();
			string basic = unit.unitDefinition?.defaultSkill;
			foreach (KeyValuePair<string, SkillActivityPointer> skill in unit.skills.Where(s => s.Value != null && s.Value.IsInteractive && s.Value.abilityInstance != null && s.Key != "Move"))
			{
				AbilityInstance instance = skill.Value.abilityInstance;
				AbilityBehavior behavior = instance.AbilityBehavior;
				if (behavior.HasFlag(AbilityBehavior.PASSIVE))
				{
					continue;
				}
				abilities.Add(new PlayerAbility
				{
					id = skill.Key,
					basic = skill.Key == basic,
					usable = skill.Value.CanExecute,
					cooldown = instance.TurnsRemainingInCooldown,
					tooFewActions = !instance.HasEnoughAP,
					cost = instance.AbilityAPCost,
					melee = behavior.HasFlag(AbilityBehavior.MELEE),
					atUnit = !behavior.HasFlag(AbilityBehavior.POINT_TARGET),
					self = behavior.HasFlag(AbilityBehavior.SELF_TARGET),
					helps = behavior.HasFlag(AbilityBehavior.POSITIVE_EFFECT),
					area = behavior.HasFlag(AbilityBehavior.AOE),
					team = (int)instance.AbilityTeamFilter,
					reach = behavior.HasFlag(AbilityBehavior.MELEE) ? 1 : Mathf.RoundToInt(instance.AbilityCastRange),
					icon = skill.Value.Icon,
					canMiss = instance.HasChanceToHit
				});
				Tooltip(skill.Value, abilities[abilities.Count - 1]);
			}
			return abilities.OrderBy(a => a.basic ? 0 : 1).ThenBy(a => unit.unitDefinition?.skills?.IndexOf(a.id) ?? 0).ToList();
		}

		private PlayerReach ReachOf(Unit unit, string ability, int aimUnit, BoardHex? aimHex)
		{
			PlayerReach reach = new PlayerReach { ability = ability };
			MoveAndSkillInterface face = Face(unit, ability);
			if (face == null)
			{
				reach.refusal = FightRefusals.UnknownAbility;
				return reach;
			}
			unit.moveController.Calculate();
			List<Unit> standing = stage.units.Where(u => u.unitGroup != UnitGroup.TurnMaker && !u.states.IsOn("DEAD") && u.HexGridItem != null).ToList();
			Dictionary<Unit, bool> reachable = new Dictionary<Unit, bool>();
			if (face.IsMelee)
			{
				List<BoardHex> walk = Walkable(unit);
				foreach (HexGridItem<GameHexGridItemData> next in unit.HexGridItem.neighbours.Where(n => n != null))
				{
					reach.range.Add(Hex(next));
				}
				foreach (BoardHex hex in walk)
				{
					foreach (HexGridItem<GameHexGridItemData> next in stage.board.GetHexItem(new OffsetCoord(hex.column, hex.row)).neighbours.Where(n => n != null))
					{
						BoardHex near = Hex(next);
						if (!reach.range.Contains(near) && near != Hex(unit.HexGridItem))
						{
							reach.range.Add(near);
						}
					}
				}
				foreach (Unit other in standing.Where(face.IsPossibleTargetIgnoringPosition))
				{
					reachable[other] = face.IsCloseToEnemy(unit, other) || walk.Count > 0 && WalksNextTo(face, other);
				}
			}
			else
			{
				foreach (HexGridItem<GameHexGridItemData> hex in AimReach.Hexes(stage, unit, face))
				{
					reach.range.Add(Hex(hex));
				}
				foreach (Unit other in standing.Where(face.IsPossibleTargetIgnoringPosition))
				{
					reachable[other] = face.TargetsUnits && face.IsPossibleTarget(other);
				}
			}
			reach.targets = reachable.Where(p => p.Value).Select(p => IndexOf(p.Key)).Where(i => i >= 0).OrderBy(i => i).ToList();
			bool usable = face.CanExecute();
			HexGridItem<GameHexGridItemData> aimed = null;
			if (aimUnit >= 0 && aimUnit < units.Count)
			{
				Unit target = units[aimUnit];
				aimed = target.HexGridItem;
				reach.refusal = !usable ? FightRefusals.CannotUse : !face.TargetsUnits ? null : !face.IsPossibleTargetIgnoringPosition(target) || target.states.IsOn("DEAD") ? WhyNot(unit, face, target) : reachable.TryGetValue(target, out bool can) && can ? null : face.IsMelee ? (HemmedIn(unit, target, standing) ? FightRefusals.HemmedIn : FightRefusals.CantReach) : FightRefusals.OutOfReach;
				if (!face.TargetsUnits && reach.refusal == null)
				{
					reach.refusal = HexRefusal(unit, face, target.HexGridItem);
				}
				reach.walksFirst = reach.refusal == null && face.IsMelee && face.TargetsUnits && !face.IsCloseToEnemy(unit, target);
			}
			else if (aimHex.HasValue && OnBoard(aimHex.Value))
			{
				aimed = stage.board.GetHexItem(new OffsetCoord(aimHex.Value.column, aimHex.Value.row));
				reach.refusal = !usable ? FightRefusals.CannotUse : face.TargetsUnits ? FightRefusals.WrongTarget : HexRefusal(unit, face, aimed);
			}
			if (aimed != null)
			{
				reach.aimed = true;
				reach.aim = Hex(aimed);
				reach.area = FightAreas.Of(stage, unit, face, aimed);
			}
			return reach;
		}

		/// <summary>Why an ability aimed at units can't be used on a unit whatever the distance, as the game's target filter rules it out (UnitFilter.PassesFilterIgnoringPosition): defeated, on the wrong side (its user itself for one used on enemies), not to be aimed at now (NON_TARGETABLE), else left out by the ability's own condition.</summary>
		private static string WhyNot(Unit unit, MoveAndSkillInterface face, Unit target)
		{
			if (target.states.IsOn("DEAD"))
			{
				return FightRefusals.Defeated;
			}
			TeamFilter team = face.AbilityInstance.AbilityTeamFilter;
			if (team == TeamFilter.TEAM_ENEMY && target.unitGroup == unit.unitGroup)
			{
				return target == unit ? FightRefusals.ItsUser : FightRefusals.OnYourSide;
			}
			if (team == TeamFilter.TEAM_FRIENDLY && target.unitGroup != unit.unitGroup)
			{
				return FightRefusals.AnEnemy;
			}
			if (target.states.IsOn("NON_TARGETABLE"))
			{
				return FightRefusals.NotTargetable;
			}
			return FightRefusals.LeftOut;
		}

		/// <summary>Why an ability aimed at hexes can't be aimed at a hex, as the game's fight lets a player aim it (AimReach): null when it can; a hex in reach it can't be aimed at all the same says why (Taken, OnRock, RockInLine); else out of reach.</summary>
		private string HexRefusal(Unit unit, MoveAndSkillInterface face, HexGridItem<GameHexGridItemData> hex)
		{
			if (AimReach.Allows(face, hex))
			{
				return null;
			}
			switch (AimReach.Blocked(stage, unit, face, hex))
			{
				case AimReach.Taken:
					return FightRefusals.Taken;
				case AimReach.Rock:
					return FightRefusals.OnRock;
				case AimReach.Line:
					return FightRefusals.RockInLine;
				default:
					return FightRefusals.OutOfReach;
			}
		}

		/// <summary>Whether every hex next to a unit is taken by another standing unit, a rock or a hex nobody can stand on, so no unit can walk up to it (the user standing next to it already counts as reaching it).</summary>
		private static bool HemmedIn(Unit unit, Unit target, List<Unit> standing)
		{
			List<HexGridItem<GameHexGridItemData>> round = target.HexGridItem.neighbours.Where(n => n != null).ToList();
			return round.Count > 0 && round.All(n => !n.data.isPassable || n.data.hasObstacle || standing.Any(u => u != unit && u.HexGridItem == n));
		}

		/// <summary>Whether the unit can walk this action to a hex next to another (a melee ability's target), the whole way within its walk.</summary>
		private bool WalksNextTo(MoveAndSkillInterface face, Unit other)
		{
			face.FindPathToUnit(other);
			InterfaceDataRepository data = InterfaceDataRepository.instance;
			return face.willReachTarget && data.canReachEndOfPath && data.foundPath.Count > 0;
		}
	}

	/// <summary>Why the fight can't head for a unit's turn (QuickFight.JumpTo, PlayUpTo), as codes.</summary>
	public static class FightJumps
	{
		/// <summary>The fight is over.</summary>
		public const string Over = "over";

		/// <summary>It is that unit's turn already.</summary>
		public const string ItsTurn = "its_turn";

		/// <summary>The unit is defeated or has left the fight.</summary>
		public const string Defeated = "defeated";

		/// <summary>The unit has no turn of its own (the game leaves it out of the turn order).</summary>
		public const string NotInOrder = "not_in_order";
	}

	/// <summary>Why a quick fight can't be set up, beyond the casts' codes (CastProblems), as codes.</summary>
	public static class FightProblems
	{
		/// <summary>A side has nobody on it.</summary>
		public const string OneSided = "one_sided";

		/// <summary>Two units start on the same hex (value: column,row).</summary>
		public const string HexTaken = "hex_taken";

		/// <summary>The game's play test can't set a fight on its battlefield up (value: its reason code and words, StudioLinkPlaytest.Plan; needsParty without a party).</summary>
		public const string Encounter = "encounter";
	}

	/// <summary>The hexes an ability's area covers aimed at a hex, as the fight works them out (MoveAndSkillController.CalculateAOE): a circle round the aim (or the caster), a line toward it, or a cone.</summary>
	public static class FightAreas
	{
		/// <summary>The area's hexes (empty when the ability has none).</summary>
		public static List<BoardHex> Of(Stage stage, Unit caster, MoveAndSkillInterface skill, HexGridItem<GameHexGridItemData> aimed)
		{
			List<BoardHex> area = new List<BoardHex>();
			AOEInfo info = skill.GetAOEInfo();
			if (!info.isAOE || aimed == null)
			{
				return area;
			}
			GameHexGrid<GameHexGridItemData> grid = stage.board.HexGrid;
			HexGridItem<GameHexGridItemData> center = info.centerOnCaster ? caster.HexGridItem : aimed;
			IEnumerable<HexGridItem<GameHexGridItemData>> hexes;
			switch (info.kind)
			{
				case AOEKind.RANGE_CIRCLE:
					hexes = grid.GetHexsInRange(center, Mathf.RoundToInt(info.range));
					break;
				case AOEKind.RANGE_TUNNEL:
					HexGridItem<GameHexGridItemData> end = info.range != 0f ? stage.board.GetHexItem(HexCoord.GetInLine(center.coord, aimed.coord, Mathf.RoundToInt(info.range))) : aimed;
					hexes = end == null ? new List<HexGridItem<GameHexGridItemData>>() : grid.Line(center, end);
					break;
				case AOEKind.RANGE_CONE:
					hexes = ConeArea.Hexes(grid, caster.HexGridItem, aimed, Mathf.RoundToInt(info.range), Mathf.RoundToInt(info.minRange), info.width);
					break;
				default:
					return area;
			}
			foreach (HexGridItem<GameHexGridItemData> hex in hexes.Where(h => h != null))
			{
				BoardHex at = new BoardHex(hex.offsetCoord.col, hex.offsetCoord.row);
				if (!area.Contains(at))
				{
					area.Add(at);
				}
			}
			return area;
		}
	}
}
