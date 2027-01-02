using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Fight;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;

namespace Lokr.Studio
{
	/// <summary>The quick fight's testing tools (D4), through the game's fight API (FightControl, LiveUnits) where it has one: a unit's actions and walk refilled, cooldowns reset (one unit or all), health set, a status put on or taken off, a level changed in place (keeping its damage, as the game's live refresh does), a unit added or removed, the turn restarted from its start (the fight played again from the seed with the calls it was given, as a replay does), and a change made in the program applied in place (Refresh). Each is a call the fight keeps (so its copies play it again) and closes a beat of its own (FightBeatKinds.Tool or Live) the stage plays at once (TakeOutside).</summary>
	public sealed partial class QuickFight
	{
		/// <summary>The most game frames a tool plays, while the player's unit waits, to let the fight end once a side has nobody standing.</summary>
		public const int SettleFrames = 600;

		private readonly List<FightBeat> outside = new List<FightBeat>();

		private readonly HashSet<int> liveCalls = new HashSet<int>();

		private readonly Dictionary<Unit, (string unit, List<string> skills)> made = new Dictionary<Unit, (string unit, List<string> skills)>();

		private int turnsStarted;

		private int keptTurn = -1;

		private int turnStartCalls = -1;

		private int turnStartUnit = -1;

		private bool onlyAdvances;

		private bool waitingKept;

		/// <summary>The unit (an index) whose turn Restart the turn goes back to the start of, or -1 when there is none yet.</summary>
		public int TurnStartUnit => turnStartCalls >= 0 ? turnStartUnit : -1;

		/// <summary>The beats closed outside Advance since last asked (the tools' and the live changes'), in order, handed over once.</summary>
		public List<FightBeat> TakeOutside()
		{
			List<FightBeat> taken = outside.ToList();
			outside.Clear();
			return taken;
		}

		/// <summary>Keeps where the turn playing now started, for Restart the turn: the calls given up to the first Advance that ended in it, moved on to the first that ended waiting for the player's order when only Advances came between (so a turn played by hand starts again waiting, as it began).</summary>
		private void KeepTurnStart()
		{
			if (control == null)
			{
				return;
			}
			if (turnsStarted == keptTurn)
			{
				if (!waitingKept && onlyAdvances && State == FightStates.Waiting)
				{
					turnStartCalls = calls.Count;
					waitingKept = true;
				}
				return;
			}
			Unit active = control.ActiveUnit;
			if (active == null || active.unitGroup == UnitGroup.TurnMaker || IndexOf(active) < 0)
			{
				return;
			}
			keptTurn = turnsStarted;
			turnStartCalls = calls.Count;
			turnStartUnit = IndexOf(active);
			onlyAdvances = true;
			waitingKept = State == FightStates.Waiting;
		}

		/// <summary>Whether a unit can take a new definition now (LiveUnits.Settled), or is the unit waiting for the player's order with nothing running (the party's turn waits as the AI's thinking, which Settled reads as busy).</summary>
		private bool SettledNow(Unit unit)
		{
			return LiveUnits.Settled(stage, unit) || State == FightStates.Waiting && party.WaitingUnit == unit && unit.isIdle && stage.turnActionController.TurnActionFinished;
		}

		/// <summary>Refills a unit's actions and walk to the most it has a turn (the game's actionsAvailableMax and walkSpeed); null when done, else why not (FightToolRefusals).</summary>
		public string RefillTurn(int unit)
		{
			return InScope(() =>
			{
				Unit target = Standing(unit, out string refused);
				if (target == null)
				{
					return refused;
				}
				Note(f => f.RefillTurn(unit));
				Tool(new FightEvent { kind = FightEventKinds.Tool, tool = FightTools.Refill, unit = unit }, () =>
				{
					control.SetActions(target, target.stats.GetStatValue(Unit.ACTIONSAVAILABLE_MAX));
					target.stats.SetStatValue(Unit.WALK_SPEED_AVAILABLE, target.stats.GetStatValue("walkSpeed"));
					target.stats.SetStatValue("walkSpeedUsed", 0f);
				});
				return null;
			});
		}

		/// <summary>Makes every ability of a unit usable again (FightControl.ResetCooldowns); -1 does it for every unit standing; null when done, else why not.</summary>
		public string ResetCooldowns(int unit)
		{
			return InScope(() =>
			{
				Unit target = null;
				string refused = null;
				if (unit >= 0 && (target = Standing(unit, out refused)) == null)
				{
					return refused;
				}
				if (unit < 0 && (Over || control == null))
				{
					return FightToolRefusals.Over;
				}
				Note(f => f.ResetCooldowns(unit));
				Tool(new FightEvent { kind = FightEventKinds.Tool, tool = unit < 0 ? FightTools.CooldownsAll : FightTools.Cooldowns, unit = unit }, () =>
				{
					foreach (Unit each in target != null ? new List<Unit> { target } : units.Where(u => stage.units.Contains(u) && !u.states.IsOn("DEAD") && u.unitGroup != UnitGroup.TurnMaker).ToList())
					{
						control.ResetCooldowns(each);
					}
				});
				return null;
			});
		}

		/// <summary>Sets a unit's health (FightControl.SetHealth: up to its most; 0 defeats it, the unit whose turn it is once its turn has ended); null when done, else why not.</summary>
		public string SetHealth(int unit, float health)
		{
			return InScope(() =>
			{
				Unit target = Standing(unit, out string refused);
				if (target == null)
				{
					return refused;
				}
				float most = target.stats.GetStatValue("health_max");
				float value = Math.Max(0f, Math.Min(most, (float)Math.Round(health)));
				Note(f => f.SetHealth(unit, health));
				Tool(new FightEvent { kind = FightEventKinds.Tool, tool = FightTools.Health, unit = unit, amount = value }, () =>
				{
					if (value <= 0f)
					{
						EndWaitingTurnOf(target);
					}
					control.SetHealth(target, value);
				});
				return null;
			});
		}

		/// <summary>Puts a status (a modifier of the game's or a mod's, by id) on a unit for some turns (-1: for good; FightControl.ApplyModifier, the unit itself its source); null when done, else why not.</summary>
		public string PutStatus(int unit, string status, int turns)
		{
			return InScope(() =>
			{
				Unit target = Standing(unit, out string refused);
				if (target == null)
				{
					return refused;
				}
				if (turns == 0 || turns < -1)
				{
					return FightToolRefusals.BadTurns;
				}
				bool known = false;
				using (scope.Enter())
				{
					known = !string.IsNullOrEmpty(status) && AbilitiesDefinitions.instance.ability_modifiers.ContainsKey(status);
				}
				if (!known)
				{
					return FightToolRefusals.UnknownStatus;
				}
				Note(f => f.PutStatus(unit, status, turns));
				Tool(new FightEvent { kind = FightEventKinds.Tool, tool = FightTools.StatusOn, unit = unit, status = status, turns = turns }, () => control.ApplyModifier(target, status, turns, target));
				return null;
			});
		}

		/// <summary>Takes every instance of a status off a unit (FightControl.RemoveModifier); null when done, else why not (it isn't on).</summary>
		public string TakeStatus(int unit, string status)
		{
			return InScope(() =>
			{
				Unit target = Standing(unit, out string refused);
				if (target == null)
				{
					return refused;
				}
				if (string.IsNullOrEmpty(status) || !target.modifiers.Any(m => m != null && m.ModifierId == status))
				{
					return FightToolRefusals.NotOn;
				}
				Note(f => f.TakeStatus(unit, status));
				Tool(new FightEvent { kind = FightEventKinds.Tool, tool = FightTools.StatusOff, unit = unit, status = status }, () => control.RemoveModifier(target, status));
				return null;
			});
		}

		/// <summary>Changes a unit's level in place: it takes the definition of that level (by id) with these skills (null: its own), as the game refreshes a unit in place (LiveUnits: the health and armor it lost still lost, its cooldowns, statuses, place and turn kept); level is said in its tool event; null when done, else why not.</summary>
		public string SetLevel(int unit, int level, string unitId, List<string> skills)
		{
			return InScope(() =>
			{
				Unit target = Standing(unit, out string refused);
				if (target == null)
				{
					return refused;
				}
				bool known = false;
				using (scope.Enter())
				{
					known = !string.IsNullOrEmpty(unitId) && UnityDefinitionsParser.instance.Definitions.ContainsKey(unitId);
				}
				if (!known)
				{
					return FightToolRefusals.UnknownUnit;
				}
				List<string> kept = skills?.ToList();
				Note(f => f.SetLevel(unit, level, unitId, kept?.ToList()));
				string before = target.unitDefinition?.id;
				Tool(new FightEvent { kind = FightEventKinds.Tool, tool = FightTools.Level, unit = unit, amount = level, status = before }, () =>
				{
					UnitDefinition fresh = Definition(unitId, kept);
					made[target] = (unitId, kept?.ToList());
					if (SettledNow(target))
					{
						LiveUnits.Apply(stage, target, fresh, null, before != unitId);
					}
					else
					{
						LiveUnits.Refresh(stage, target, fresh, null, before != unitId);
					}
				});
				return null;
			});
		}

		/// <summary>Adds a unit (by id, with these skills: null its own) to the fight on a free hex, on the player's side (played by the side's AI) or the enemies' (by the fight's AI), joining the turn order as the game's spawned units do (FightControl.Spawn); null when done, else why not (an unknown unit, a hex off the board, a rock's or taken).</summary>
		public string AddUnit(string unitId, List<string> skills, bool ally, BoardHex hex)
		{
			return InScope(() =>
			{
				if (Over || control == null)
				{
					return FightToolRefusals.Over;
				}
				string refused = null;
				using (scope.Enter())
				{
					if (string.IsNullOrEmpty(unitId) || !UnityDefinitionsParser.instance.Definitions.ContainsKey(unitId))
					{
						refused = FightToolRefusals.UnknownUnit;
					}
					else if (!OnBoard(hex) || Setup.rocks != null && Setup.rocks.Contains(hex))
					{
						refused = FightToolRefusals.OffBoard;
					}
					else if (stage.units.Any(u => !u.states.IsOn("DEAD") && u.HexGridItem != null && Hex(u.HexGridItem) == hex))
					{
						refused = FightToolRefusals.Taken;
					}
					else if (Setup.OnBattlefield && !FreeHexes().Contains(hex))
					{
						refused = FightToolRefusals.OffBoard;
					}
				}
				if (refused != null)
				{
					return refused;
				}
				List<string> kept = skills?.ToList();
				Note(f => f.AddUnit(unitId, kept?.ToList(), ally, hex));
				FightEvent said = new FightEvent { kind = FightEventKinds.Tool, tool = FightTools.Add, hex = hex, hasHex = true, turns = ally ? 1 : 0 };
				Tool(said, () =>
				{
					UnitDefinition definition = Definition(unitId, kept);
					UnityEngine.Vector2 at = stage.board.GetHexItem(new OffsetCoord(hex.column, hex.row)).data.position;
					Unit added = control.Spawn(definition, ally ? UnitGroup.GoodSide : UnitGroup.BadSide, at, ally ? UnitControl.Player : UnitControl.AI);
					made[added] = (unitId, kept?.ToList());
					said.unit = Join(added);
				});
				return null;
			});
		}

		/// <summary>Takes a unit out of the fight (FightControl.Remove: the unit whose turn it is has its turn ended first); null when done, else why not.</summary>
		public string RemoveUnit(int unit)
		{
			return InScope(() =>
			{
				Unit target = Standing(unit, out string refused);
				if (target == null)
				{
					return refused;
				}
				Note(f => f.RemoveUnit(unit));
				Tool(new FightEvent { kind = FightEventKinds.Tool, tool = FightTools.Remove, unit = unit }, () =>
				{
					EndWaitingTurnOf(target);
					control.Remove(target);
					control.Pump();
				});
				return null;
			});
		}

		/// <summary>The fight back at the start of the turn playing now (TurnStartUnit's): a fight set up again from the seed and every call given up to that turn's start played again, as a replay plays its orders (a change made in the program since kept: its calls played after), its restart said in a tool beat; null when it can't be (why: FightToolRefusals).</summary>
		public QuickFight RestartTurn(out string refused)
		{
			refused = null;
			if (content == null || scope == null || scope.Disposed || State == FightStates.Failed)
			{
				refused = FightToolRefusals.Over;
				return null;
			}
			if (turnStartCalls < 0)
			{
				refused = FightToolRefusals.NoTurnStart;
				return null;
			}
			QuickFight again = new QuickFight(started) { content = content };
			again.metagame = new RulesMetagame(started.seed);
			again.scope = new FightScope(content, again.metagame, started.seed);
			using (again.scope.Enter())
			{
				again.Guarded(again.Build);
			}
			List<Action<QuickFight>> replay = calls.Take(turnStartCalls).ToList();
			replay.AddRange(Enumerable.Range(turnStartCalls, calls.Count - turnStartCalls).Where(liveCalls.Contains).Select(i => calls[i]));
			foreach (Action<QuickFight> call in replay)
			{
				if (again.State == FightStates.Failed)
				{
					break;
				}
				call(again);
			}
			if (again.State == FightStates.Failed || again.Over)
			{
				refused = FightToolRefusals.Failed;
				again.Dispose();
				return null;
			}
			again.TurnRestarted(turnStartUnit);
			return again;
		}

		/// <summary>Says in a tool beat that the turn of a unit (an index) started again.</summary>
		private void TurnRestarted(int unit)
		{
			Note(f => f.TurnRestarted(unit));
			Tool(new FightEvent { kind = FightEventKinds.Tool, tool = FightTools.RestartTurn, unit = unit }, () => { });
		}

		/// <summary>Applies a change made in the program to the fight in place, as the game's live refresh does (LiveUnits): the fight's content becomes set, and each unit standing whose definition or abilities changed takes them (a unit the fight was set up with as setup now gives it: its skills at its level; one added or levelled by a tool with the skills it was given; any other by its id), keeping the damage it took, its cooldowns, statuses, place and turn; closes a live beat saying who changed (the stage then draws each unit again from the content as read now). Null when applied, else why it can't be (FightRefreshes: the fight is over, or its board or its units changed: restart it).</summary>
		public string Refresh(ContentSet set, FightSetup setup)
		{
			if (set == null)
			{
				throw new ArgumentNullException(nameof(set));
			}
			if (setup == null)
			{
				throw new ArgumentNullException(nameof(setup));
			}
			if (Over || scope == null || scope.Disposed || control == null)
			{
				return FightRefreshes.Over;
			}
			string why = SameShape(setup);
			if (why != null)
			{
				return why;
			}
			FightSetup kept = setup.Copy();
			Note(f => f.Refresh(set, kept), true);
			ContentSet before = scope.Content;
			scope.Content = set;
			using (scope.Enter())
			{
				Guarded(() => Renew(before, kept));
			}
			return null;
		}

		/// <summary>Why a fight set up as given can't be the fight in place (FightRefreshes.Board: other rocks or other starting hexes; Party: other units or sides), or null.</summary>
		private string SameShape(FightSetup setup)
		{
			if (setup.OnBattlefield || Setup.OnBattlefield)
			{
				return SameBattlefield(setup);
			}
			HashSet<BoardHex> rocks = new HashSet<BoardHex>(Setup.rocks ?? new List<BoardHex>());
			if (!rocks.SetEquals(setup.rocks ?? new List<BoardHex>()))
			{
				return FightRefreshes.Board;
			}
			if (setup.members.Count != Setup.members.Count)
			{
				return FightRefreshes.Party;
			}
			for (int i = 0; i < setup.members.Count; i++)
			{
				if (setup.members[i].unit != Setup.members[i].unit || setup.members[i].ally != Setup.members[i].ally)
				{
					return FightRefreshes.Party;
				}
			}
			for (int i = 0; i < setup.members.Count; i++)
			{
				if (setup.members[i].hex != Setup.members[i].hex)
				{
					return FightRefreshes.Board;
				}
			}
			return null;
		}

		/// <summary>Why a fight on its battlefield set up as given can't be the fight in place (FightRefreshes.Board: another encounter or other rooms; Party: other members, levels, picks or given abilities, or who plays them), or null.</summary>
		private string SameBattlefield(FightSetup setup)
		{
			if (setup.encounter != Setup.encounter || setup.walkAround != Setup.walkAround || !(setup.rooms ?? new List<string>()).SequenceEqual(Setup.rooms ?? new List<string>()))
			{
				return FightRefreshes.Board;
			}
			if (setup.party.Count != Setup.party.Count)
			{
				return FightRefreshes.Party;
			}
			for (int i = 0; i < setup.party.Count; i++)
			{
				FightPartyMember now = setup.party[i];
				FightPartyMember was = Setup.party[i];
				if (now.unit != was.unit || now.level != was.level || now.given != was.given || !(now.picks ?? new Dictionary<int, string>()).OrderBy(p => p.Key).SequenceEqual((was.picks ?? new Dictionary<int, string>()).OrderBy(p => p.Key)))
				{
					return FightRefreshes.Party;
				}
			}
			return null;
		}

		/// <summary>Gives each unit standing its definition as the content in use has it (Refresh), in a live beat.</summary>
		private void Renew(ContentSet before, FightSetup setup)
		{
			InBeat(FightBeatKinds.Live, null, () =>
			{
				for (int i = 0; i < units.Count; i++)
				{
					Unit unit = units[i];
					if (unit.unitGroup == UnitGroup.TurnMaker || unit.states.IsOn("DEAD") || !stage.units.Contains(unit) || unit.unitDefinition == null)
					{
						continue;
					}
					(string id, List<string> skills) source = made.TryGetValue(unit, out var known) ? known : (unit.unitDefinition.id, null);
					if (i < setup.members.Count && source.id == setup.members[i].unit)
					{
						source.skills = setup.members[i].skills?.ToList();
					}
					else if (source.skills != null)
					{
						source.skills = source.skills.Where(s => AbilitiesDefinitions.instance.abilities.ContainsKey(s ?? "")).ToList();
					}
					if (!UnityDefinitionsParser.instance.Definitions.ContainsKey(source.id ?? ""))
					{
						continue;
					}
					UnitDefinition old = unit.unitDefinition;
					UnitDefinition fresh = Definition(source.id, source.skills);
					List<string> kit = unit.skills.Where(p => p.Value?.abilityInstance != null).Select(p => p.Key).Union(LiveUnits.KitOf(fresh)).ToList();
					List<string> renew = kit.Where(id => Tree(before, id) != Tree(null, id)).ToList();
					made[unit] = (source.id, source.skills?.ToList());
					if (LiveRefresh.Print(old) == LiveRefresh.Print(fresh) && renew.Count == 0)
					{
						continue;
					}
					float lost = Math.Max(0f, unit.stats.GetStatValue("health_max") - unit.stats.GetStatValue("health"));
					if (SettledNow(unit))
					{
						LiveUnits.Apply(stage, unit, fresh, renew, false);
					}
					else
					{
						LiveUnits.Refresh(stage, unit, fresh, renew, false);
					}
					current.events.Add(new FightEvent { kind = FightEventKinds.Changed, unit = i, amount = lost, status = old.id != fresh.id ? old.id : null });
				}
			});
		}

		/// <summary>An ability's parsed tree as text in a content set (null: the one in use), or null when it has none.</summary>
		private static string Tree(ContentSet set, string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return null;
			}
			using (set == null ? null : ContentSet.Use(set))
			{
				return AbilitiesDefinitions.instance.TreeOf(id)?.ToString();
			}
		}

		/// <summary>A unit definition by id in the content in use, with these skills in place of its own (null: its own, the definition itself).</summary>
		private static UnitDefinition Definition(string unitId, List<string> skills)
		{
			UnitDefinition definition = UnityDefinitionsParser.instance.Definitions[unitId];
			if (skills == null)
			{
				return definition;
			}
			UnitDefinition copy = definition.Clone();
			copy.skills = skills.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
			return copy;
		}

		/// <summary>The unit (an index) standing in the fight, or null with why not (the fight over, no such unit, defeated or gone).</summary>
		private Unit Standing(int unit, out string refused)
		{
			refused = null;
			if (Over || scope == null || scope.Disposed || control == null)
			{
				refused = FightToolRefusals.Over;
				return null;
			}
			if (unit < 0 || unit >= units.Count || units[unit].unitGroup == UnitGroup.TurnMaker)
			{
				refused = FightToolRefusals.NoUnit;
				return null;
			}
			Unit found = units[unit];
			if (found.states.IsOn("DEAD") || !stage.units.Contains(found))
			{
				refused = FightToolRefusals.Defeated;
				return null;
			}
			return found;
		}

		/// <summary>The unit waiting for the player's order, when it is this one, has its turn ended (an End turn order, carried out as the fight plays on), so a change that waits for its turn to end (a defeat, being taken out) happens.</summary>
		private void EndWaitingTurnOf(Unit unit)
		{
			if (State == FightStates.Waiting && party.WaitingUnit == unit)
			{
				carriedNothing = false;
				party.Pending = new FightOrder { kind = FightOrder.EndTurn };
				State = FightStates.Playing;
			}
		}

		/// <summary>Runs a tool's checks and change in the fight's scope (so nothing of the game reached outside it makes a stray stage); the fight over or put away refuses it.</summary>
		private string InScope(Func<string> body)
		{
			if (scope == null || scope.Disposed)
			{
				return FightToolRefusals.Over;
			}
			using (scope.Enter())
			{
				return body();
			}
		}

		/// <summary>Uses a tool in the fight's scope: the change made in a tool beat of its own (said: its tool event, first), then what follows it settled.</summary>
		private void Tool(FightEvent said, Action change)
		{
			using (scope.Enter())
			{
				Guarded(() => InBeat(FightBeatKinds.Tool, said, change));
			}
		}

		/// <summary>Makes a change in a beat of its own (a tool's or a live change's) closed at once, the beat open now (if any) kept open around it, so what the change sets off is said in it; then the player's turn read again when it still waits, and, when a side has nobody standing, the fight played on a little so it ends.</summary>
		private void InBeat(string kind, FightEvent said, Action change)
		{
			FightBeat was = current;
			int wasStart = beatStart;
			List<LookRecord> lookedBefore = heard.ToList();
			List<SoundRecord> soundedBefore = sounded.ToList();
			heard.Clear();
			sounded.Clear();
			FightBeat beat = new FightBeat { kind = kind, actor = -1, round = Round };
			current = beat;
			beatStart = simulation.Clock.FrameCount;
			if (said != null)
			{
				beat.events.Add(said);
			}
			try
			{
				change();
			}
			finally
			{
				current = was;
				beatStart = wasStart;
				beat.looks = heard.ToList();
				beat.sounds = sounded.ToList();
				heard.Clear();
				heard.AddRange(lookedBefore);
				sounded.Clear();
				sounded.AddRange(soundedBefore);
			}
			beat.frames = 0;
			beat.number = beats.Count;
			beat.units = Snapshot();
			beat.order = control.TurnOrder.Select(IndexOf).Where(i => i >= 0).ToList();
			beat.roundEnd = RoundEnd();
			beats.Add(beat);
			outside.Add(beat);
			if (State == FightStates.Waiting && party.WaitingUnit != null)
			{
				turn = TurnOf(party.WaitingUnit);
			}
			SettleEnd();
		}

		/// <summary>While the player's unit waits and a side has nobody standing (a tool defeated or took out its last unit), plays the fight on until it ends (at most SettleFrames), as it would at its next step.</summary>
		private void SettleEnd()
		{
			if (State != FightStates.Waiting || Over)
			{
				return;
			}
			List<Unit> standing = stage.units.Where(u => u.unitGroup != UnitGroup.TurnMaker && !u.isCinematic && !u.states.IsOn("DEAD")).ToList();
			if (standing.Any(u => u.unitGroup == UnitGroup.GoodSide) && standing.Any(u => u.unitGroup == UnitGroup.BadSide))
			{
				return;
			}
			for (int i = 0; i < SettleFrames && !winner.HasValue && stage.isFighting; i++)
			{
				simulation.Tick();
				ai.LateUpdate();
			}
			if (winner.HasValue)
			{
				End(winner == UnitGroup.GoodSide ? FightStates.Won : FightStates.Lost);
			}
		}
	}

	/// <summary>The quick fight's testing tools, as codes (a tool event's FightEvent.tool).</summary>
	public static class FightTools
	{
		/// <summary>A unit's actions and walk refilled.</summary>
		public const string Refill = "refill";

		/// <summary>A unit's cooldowns reset.</summary>
		public const string Cooldowns = "cooldowns";

		/// <summary>Every unit's cooldowns reset.</summary>
		public const string CooldownsAll = "cooldowns_all";

		/// <summary>A unit's health set (amount).</summary>
		public const string Health = "health";

		/// <summary>A status put on a unit (status, turns: -1 for good).</summary>
		public const string StatusOn = "status_on";

		/// <summary>A status taken off a unit (status).</summary>
		public const string StatusOff = "status_off";

		/// <summary>A unit's level changed (amount: the level; status: its unit id before).</summary>
		public const string Level = "level";

		/// <summary>A unit added (unit: it; hex: where; turns 1: on the player's side, 0: an enemy).</summary>
		public const string Add = "add";

		/// <summary>A unit taken out of the fight.</summary>
		public const string Remove = "remove";

		/// <summary>The turn played again from its start (unit: whose).</summary>
		public const string RestartTurn = "restart_turn";
	}

	/// <summary>Why a tool can't be used, as codes.</summary>
	public static class FightToolRefusals
	{
		/// <summary>The fight is over (or couldn't start).</summary>
		public const string Over = "over";

		/// <summary>No such unit in the fight.</summary>
		public const string NoUnit = "no_unit";

		/// <summary>The unit is defeated or has left the fight.</summary>
		public const string Defeated = "defeated";

		/// <summary>No status of that id in the content.</summary>
		public const string UnknownStatus = "unknown_status";

		/// <summary>The status isn't on the unit.</summary>
		public const string NotOn = "not_on";

		/// <summary>A status's turns must be 1 or more, or -1 for good.</summary>
		public const string BadTurns = "bad_turns";

		/// <summary>No unit of that id in the content.</summary>
		public const string UnknownUnit = "unknown_unit";

		/// <summary>The hex is off the board or a rock's.</summary>
		public const string OffBoard = "off_board";

		/// <summary>A unit stands on the hex.</summary>
		public const string Taken = "taken";

		/// <summary>The unit has no such level.</summary>
		public const string NoLevel = "no_level";

		/// <summary>The unit is at that level already.</summary>
		public const string SameLevel = "same_level";

		/// <summary>No turn has started yet to go back to.</summary>
		public const string NoTurnStart = "no_turn_start";

		/// <summary>The fight couldn't be played again up to the turn's start.</summary>
		public const string Failed = "failed";
	}

	/// <summary>Why a change made in the program can't be applied to the quick fight in place (QuickFight.Refresh), as codes: the fight then starts again.</summary>
	public static class FightRefreshes
	{
		/// <summary>The fight is over (or couldn't start).</summary>
		public const string Over = "over";

		/// <summary>The board changed (its rocks, or where the units start).</summary>
		public const string Board = "board";

		/// <summary>The units the fight is set up with changed (who, or their sides).</summary>
		public const string Party = "party";
	}
}
