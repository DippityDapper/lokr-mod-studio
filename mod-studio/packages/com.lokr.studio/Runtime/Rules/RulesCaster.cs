using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Ironhide.Battlechest.Common.Game.Gameboard;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Game.Fight;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Ironhide.Legends.Model.Game.Units.Activities;
using Ironhide.Legends.Model.Game.Units.ActivityInterfaces;
using Ironhide.Legends.Model.Metagame.Encounters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Casts one ability with the game's own fight rules, headless (no scene, nothing drawn), safe while the stage shows (FightGlobals): puts the caster and the other units on the rules' board (nobody acts on their own), gives the caster the ability when it lacks it, works out its reach and its area round the aim, checks the aim as the game's targeting does (the wrong side, out of reach, can't cast now), casts it on the caster's turn, plays on the rounds asked and records what happened to every unit and when (its hits, statuses, each hex it was pushed, pulled or moved into, also a jump the game makes by setting a unit's place, as a dash's MoveUnit does, seen each frame), and the effects and projectiles it showed (LookRecorder); seeded, the same request giving the same record.</summary>
	public static class RulesCaster
	{
		/// <summary>Frames waited for a cast to start (one second).</summary>
		private const int StartFrames = 60;

		/// <summary>Frames waited for a cast to finish (30 seconds of game time).</summary>
		private const int FinishFrames = 60 * 30;

		/// <summary>Casts as the request says in this content and returns what happened.</summary>
		public static CastRecord Cast(StudioContent content, CastRequest request)
		{
			return Cast(content.Set, request);
		}

		/// <summary>Casts as the request says in this content set and returns what happened.</summary>
		public static CastRecord Cast(ContentSet content, CastRequest request)
		{
			Stopwatch watch = Stopwatch.StartNew();
			CastRecord record = new CastRecord { name = request.name, caster = request.caster, ability = request.ability, seed = request.seed };
			Application.LogCallback collect = (message, stack, type) =>
			{
				if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !ShippedErrors.Patterns.Any(known => known.IsMatch(message)))
				{
					record.problems.Add(CastProblem.Of(CastProblems.GameError, message.Split('\n')[0]));
				}
			};
			RulesMetagame metagame = new RulesMetagame(request.seed);
			Application.logMessageReceived += collect;
			using (ContentSet.Use(content))
			using (metagame.Use())
			using (FightGlobals.Isolate(request.seed))
			{
				try
				{
					if (Known(request, record))
					{
						Fight(metagame, request, record);
					}
				}
				catch (Exception exception)
				{
					record.answer = CastAnswers.Failed;
					record.problems.Add(CastProblem.Of(CastProblems.Exception, exception.GetType().Name));
					UnityEngine.Debug.LogWarning("STUDIO_RULES cast " + request.name + " threw: " + exception);
				}
				finally
				{
					Application.logMessageReceived -= collect;
				}
			}
			record.ms = watch.Elapsed.TotalMilliseconds;
			return record;
		}

		private static bool Known(CastRequest request, CastRecord record)
		{
			IDictionary<string, UnitDefinition> definitions = UnityDefinitionsParser.instance.Definitions;
			foreach (string unit in new[] { request.caster }.Concat(request.others.Select(o => o.unit)))
			{
				if (string.IsNullOrEmpty(unit) || !definitions.ContainsKey(unit))
				{
					record.answer = CastAnswers.UnknownUnit;
					record.problems.Add(CastProblem.Of(CastProblems.UnknownUnit, unit ?? ""));
					return false;
				}
			}
			foreach (BoardHex hex in new[] { request.casterHex }.Concat(request.others.Select(o => o.hex)))
			{
				if (!RulesBoard.Contains(hex) || request.rocks != null && request.rocks.Contains(hex))
				{
					record.answer = CastAnswers.InvalidTarget;
					record.problems.Add(CastProblem.Of(CastProblems.OffTheBoard, hex.ToString()));
					return false;
				}
			}
			if (string.IsNullOrEmpty(record.ability))
			{
				record.ability = definitions[request.caster].defaultSkill;
			}
			if (string.IsNullOrEmpty(record.ability) || !AbilitiesDefinitions.instance.abilities.TryGetValue(record.ability, out Ability ability))
			{
				record.answer = CastAnswers.UnknownAbility;
				record.problems.Add(CastProblem.Of(CastProblems.UnknownAbility, record.ability ?? ""));
				return false;
			}
			record.animation = ability.animationId;
			record.melee = ability.AbilityBehavior.HasFlag(AbilityBehavior.MELEE);
			record.positive = ability.AbilityBehavior.HasFlag(AbilityBehavior.POSITIVE_EFFECT);
			if (!request.atHex && (request.aimAt < CastRequest.AtCaster || request.aimAt >= request.others.Count))
			{
				record.answer = CastAnswers.InvalidTarget;
				return false;
			}
			return true;
		}

		private static void Fight(RulesMetagame metagame, CastRequest request, CastRecord record)
		{
			metagame.EncounterManager.LoadEncounterLogic(EncounterSession.DefaultLogic);
			Stage stage = new Stage();
			Stage.instance = stage;
			DuelScenario.Seed(stage, request.seed);
			using (CombatSimulation simulation = new CombatSimulation(stage, request.seed))
			{
				metagame.Clock = simulation.Clock;
				stage.CreateBoard(RulesBoard.HexSize, RulesBoard.Offset, RulesBoard.Width, RulesBoard.Height);
				Block(stage, request.rocks);
				Unit caster = Place(stage, simulation, request.caster, request.casterHex, UnitGroup.GoodSide);
				List<Unit> others = request.others.Select(o => Place(stage, simulation, o.unit, o.hex, o.ally ? UnitGroup.GoodSide : UnitGroup.BadSide)).ToList();
				EncounterSetup.AddTurnMarker(stage);
				EncounterScenario.PlaceUnitsOnBoard(stage);
				List<Unit> all = new[] { caster }.Concat(others).ToList();
				Dictionary<Unit, UnitRecord> records = Records(stage, all, caster, record);
				FightControl fight = stage.Control;
				bool watching = false;
				int usedAt = 0;
				Func<int> now = () => simulation.Clock.FrameCount - usedAt;
				fight.DamageTaken += e =>
				{
					if (watching && records.TryGetValue(e.unit, out UnitRecord unit))
					{
						unit.Add(DamageRecord.Of(now(), e.damageType.ToString(), e.damage, e.healthLost, e.armorBroken, e.instigator));
					}
				};
				fight.ModifierAdded += e =>
				{
					if (watching && !e.passive && records.TryGetValue(e.unit, out UnitRecord unit))
					{
						unit.statuses.Add(new StatusRecord { status = e.modifierId, turns = e.duration, from = e.source != null && records.TryGetValue(e.source, out UnitRecord source) ? source.label : e.instigator, frame = now() });
					}
				};
				fight.ModifierRemoved += e =>
				{
					if (watching && records.TryGetValue(e.unit, out UnitRecord unit))
					{
						unit.statusesRemoved.Add(e.modifierId);
					}
				};
				fight.AbilityUsed += e =>
				{
					if (watching)
					{
						record.used.Add(new AbilityUse { unit = records.TryGetValue(e.unit, out UnitRecord unit) ? unit.label : e.unit.unitDefinition.id, ability = e.abilityId, frame = now() });
					}
				};
				Dictionary<Unit, HexGridItem<GameHexGridItemData>> stood = all.ToDictionary(u => u, u => u.HexGridItem);
				fight.HexEntered += unit =>
				{
					if (!watching || !records.TryGetValue(unit, out UnitRecord mover) || unit.HexGridItem == null || !stood.TryGetValue(unit, out HexGridItem<GameHexGridItemData> was) || was == null || was == unit.HexGridItem)
					{
						return;
					}
					string how = CastMoves.Moved;
					if (unit != caster && unit.DebugSelectedActivity is KnockbackActivity)
					{
						GameHexGrid<GameHexGridItemData> grid = stage.board.HexGrid;
						how = grid.Distance(caster.HexGridItem, unit.HexGridItem) < grid.Distance(caster.HexGridItem, was) ? CastMoves.Pulled : CastMoves.Pushed;
					}
					mover.moves.Add(new MoveRecord { frame = now(), from = Hex(was), to = Hex(unit.HexGridItem), how = how });
					stood[unit] = unit.HexGridItem;
				};
				Action noteJumps = () =>
				{
					if (!watching)
					{
						return;
					}
					foreach (Unit unit in all)
					{
						if (unit.HexGridItem != null && records.TryGetValue(unit, out UnitRecord jumper) && stood.TryGetValue(unit, out HexGridItem<GameHexGridItemData> was) && was != null && was != unit.HexGridItem)
						{
							jumper.moves.Add(new MoveRecord { frame = now(), from = Hex(was), to = Hex(unit.HexGridItem), how = CastMoves.Moved });
							stood[unit] = unit.HexGridItem;
						}
					}
				};
				Dictionary<Unit, SummonRecord> joined = new Dictionary<Unit, SummonRecord>();
				fight.UnitAdded += unit =>
				{
					if (watching && unit != null && !records.ContainsKey(unit) && !joined.ContainsKey(unit) && unit.unitDefinition != null)
					{
						SummonRecord summon = new SummonRecord { unit = unit.unitDefinition.id, hex = unit.HexGridItem != null ? Hex(unit.HexGridItem) : default, frame = now() };
						joined[unit] = summon;
						record.summoned.Add(summon);
					}
				};
				Action<Unit> left = unit =>
				{
					if (watching && unit != null && joined.TryGetValue(unit, out SummonRecord summon) && summon.goneFrame < 0)
					{
						summon.goneFrame = now();
					}
				};
				fight.UnitRemoved += left;
				fight.UnitDied += unit =>
				{
					left(unit);
					if (watching && records.TryGetValue(unit, out UnitRecord died))
					{
						died.killed = true;
						if (died.deathFrame < 0)
						{
							died.deathFrame = now();
						}
					}
				};
				Events.EventDelegate<UnitMissedAttack> missed = e =>
				{
					if (watching && e.target != null && records.TryGetValue(e.target, out UnitRecord unit))
					{
						unit.missed = true;
						unit.missFrame = unit.missFrame < 0 ? now() : unit.missFrame;
					}
				};
				Events.EventDelegate<UnitEvadedAttack> evaded = e =>
				{
					if (watching && e.target != null && records.TryGetValue(e.target, out UnitRecord unit))
					{
						unit.dodged = true;
						unit.missFrame = unit.missFrame < 0 ? now() : unit.missFrame;
					}
				};
				Events.instance.AddListener(missed);
				Events.instance.AddListener(evaded);
				LookRecorder looks = new LookRecorder(stage.Presentation, record.looks, () => watching, now, unit => records.TryGetValue(unit, out UnitRecord on) ? (on.label, on.hex) : ((string, BoardHex)?)null);
				stage.Presentation = looks;
				Events.instance.AddListener<EntityAddedEvent>(looks.Added);
				simulation.Tick();
				stage.StartFight();
				Settle(simulation, 30);
				if (!caster.HasSkill(record.ability))
				{
					fight.GiveAbility(caster, record.ability);
					Settle(simulation, 10);
				}
				fight.GoToTurn(caster);
				simulation.RunUntil(() => fight.ActiveUnit == caster && caster.isIdle && stage.turnActionController.TurnActionFinished, FinishFrames);
				fight.Refill(caster);
				Hurt(fight, caster, request.casterHurt);
				for (int i = 0; i < others.Count; i++)
				{
					Hurt(fight, others[i], request.others[i].hurt);
				}
				caster.moveController.Calculate();
				Snapshot(records, before: true);
				ActivityOptionsAttack options = Aim(stage, caster, others, request, record, records);
				if (options == null || request.aimOnly)
				{
					if (options != null)
					{
						record.answer = CastAnswers.Aimed;
					}
					Snapshot(records, before: false);
					Finish(simulation, record);
					return;
				}
				usedAt = simulation.Clock.FrameCount;
				watching = true;
				caster.UseSkill(record.ability, options);
				simulation.RunUntil(() =>
				{
					noteJumps();
					return !caster.isIdle || !stage.turnActionController.TurnActionFinished;
				}, StartFrames);
				if (!simulation.RunUntil(() =>
				{
					noteJumps();
					return caster.isIdle && stage.turnActionController.TurnActionFinished && all.All(u => u.isIdle || u.states.IsOn("DEAD"));
				}, FinishFrames))
				{
					record.warnings.Add(CastWarnings.NotFinished);
				}
				record.castFrames = now();
				for (int round = 0; round < request.rounds && fight.IsFighting; round++)
				{
					int at = fight.Round;
					fight.EndRound();
					simulation.RunUntil(() =>
					{
						noteJumps();
						return fight.Round > at || !fight.IsFighting;
					}, 60 * 60);
					Settle(simulation, 30);
				}
				noteJumps();
				watching = false;
				Snapshot(records, before: false);
				if (record.used.Count == 0)
				{
					record.warnings.Add(CastWarnings.NotUsed);
				}
				else if (record.summoned.Count == 0 && records.Values.All(u => u.hits.Count == 0 && u.statuses.Count == 0 && u.statusesRemoved.Count == 0 && u.moves.Count == 0 && !u.missed && !u.dodged))
				{
					record.warnings.Add(CastWarnings.NothingFollowed);
				}
				if (records.Values.Any(u => u.hits.Any(h => h.physical + h.magicOrTrue <= 0)))
				{
					record.warnings.Add(CastWarnings.ZeroDamageHit);
				}
				record.answer = CastAnswers.Done;
				Finish(simulation, record);
			}
		}

		private static ActivityOptionsAttack Aim(Stage stage, Unit caster, List<Unit> others, CastRequest request, CastRecord record, Dictionary<Unit, UnitRecord> records)
		{
			if (AbilitiesDefinitions.instance.abilities.TryGetValue(record.ability ?? "", out Ability defined) && defined.AbilityBehavior.HasFlag(AbilityBehavior.PASSIVE))
			{
				record.answer = CastAnswers.CannotCast;
				record.warnings.Add(CastWarnings.AlwaysOn);
				return null;
			}
			MoveAndSkillInterface skill = caster.skills.TryGetValue(record.ability, out SkillActivityPointer pointer) ? pointer.activity?.GetInterfaceInstance() as MoveAndSkillInterface : null;
			if (skill == null)
			{
				record.answer = CastAnswers.CannotCast;
				record.warnings.Add(CastWarnings.NotAimed);
				return null;
			}
			record.reach = skill.IsMelee ? 1f : skill.CastRange;
			record.minReach = Mathf.Round(skill.AbilityInstance.AbilityCastMinRange);
			Reach(stage, caster, skill, record);
			HexGridItem<GameHexGridItemData> aimed = request.atHex ? stage.board.GetHexItem(new OffsetCoord(request.hex.column, request.hex.row)) : request.aimAt == CastRequest.AtCaster ? caster.HexGridItem : others[request.aimAt].HexGridItem;
			if (aimed != null)
			{
				record.aimed = true;
				record.target = Hex(aimed);
				Area(stage, caster, skill, aimed, record);
			}
			if (!skill.CanExecute())
			{
				record.answer = CastAnswers.CannotCast;
				return null;
			}
			if (request.atHex)
			{
				if (aimed == null)
				{
					record.answer = CastAnswers.InvalidTarget;
					record.problems.Add(CastProblem.Of(CastProblems.OffTheBoard, request.hex.ToString()));
					return null;
				}
				record.distance = stage.board.HexGrid.Distance(caster.HexGridItem, aimed);
				if (skill.TargetsUnits)
				{
					record.answer = CastAnswers.InvalidTarget;
					return null;
				}
				Vector2 point = aimed.data.position;
				if (!AimReach.Allows(skill, aimed))
				{
					record.answer = CastAnswers.OutOfRange;
					string blocked = AimReach.Blocked(stage, caster, skill, aimed);
					if (blocked != null)
					{
						record.problems.Add(CastProblem.Of(CastProblems.Blocked, blocked));
					}
					return null;
				}
				MarkArea(skill.GetAffectedTargets((Vector3)point, stage.units), skill, records);
				return new ActivityOptionsAttack((Vector3)point);
			}
			Unit target = request.aimAt == CastRequest.AtCaster ? caster : others[request.aimAt];
			UnitRecord aimedAt = records[target];
			aimedAt.aimedAt = true;
			record.distance = aimedAt.distance;
			if (!skill.IsPossibleTargetIgnoringPosition(target))
			{
				record.answer = CastAnswers.InvalidTarget;
				return null;
			}
			if (skill.IsMelee ? !skill.IsCloseToEnemy(caster, target) : !skill.IsPossibleTarget(target))
			{
				record.answer = CastAnswers.OutOfRange;
				return null;
			}
			aimedAt.chanceToHit = skill.ChanceToHit(target);
			MarkArea(skill.GetAffectedTargets(target, stage.units), skill, records);
			return new ActivityOptionsAttack(target);
		}

		/// <summary>The hexes the ability can be aimed at from the caster's hex, as the fight shows them (AimReach.Hexes).</summary>
		private static void Reach(Stage stage, Unit caster, MoveAndSkillInterface skill, CastRecord record)
		{
			foreach (HexGridItem<GameHexGridItemData> hex in AimReach.Hexes(stage, caster, skill))
			{
				record.range.Add(Hex(hex));
			}
		}

		/// <summary>The hexes the ability's area covers when aimed at a hex, as the fight works them out (MoveAndSkillController.CalculateAOE): a circle round the aim (or the caster), a line toward it, or a cone.</summary>
		private static void Area(Stage stage, Unit caster, MoveAndSkillInterface skill, HexGridItem<GameHexGridItemData> aimed, CastRecord record)
		{
			AOEInfo info = skill.GetAOEInfo();
			if (!info.isAOE)
			{
				return;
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
					return;
			}
			foreach (HexGridItem<GameHexGridItemData> hex in hexes.Where(h => h != null))
			{
				BoardHex at = Hex(hex);
				if (!record.area.Contains(at))
				{
					record.area.Add(at);
				}
			}
		}

		private static BoardHex Hex(HexGridItem<GameHexGridItemData> hex)
		{
			return new BoardHex(hex.offsetCoord.col, hex.offsetCoord.row);
		}

		private static void MarkArea(List<Unit> area, MoveAndSkillInterface skill, Dictionary<Unit, UnitRecord> records)
		{
			foreach (Unit unit in area)
			{
				if (records.TryGetValue(unit, out UnitRecord inArea))
				{
					inArea.inArea = true;
					if (!inArea.aimedAt)
					{
						inArea.chanceToHit = skill.ChanceToHit(unit);
					}
				}
			}
		}

		/// <summary>Makes the rocks' hexes obstacles, as a battlefield's unwalkable hexes are (EncounterSetup): not passable and blocked.</summary>
		public static void Block(Stage stage, IEnumerable<BoardHex> rocks)
		{
			foreach (BoardHex rock in rocks ?? Enumerable.Empty<BoardHex>())
			{
				HexGridItem<GameHexGridItemData> hex = RulesBoard.Contains(rock) ? stage.board.GetHexItem(new OffsetCoord(rock.column, rock.row)) : null;
				if (hex != null)
				{
					hex.data.isPassable = false;
					hex.data.hasObstacle = true;
				}
			}
		}

		private static Unit Place(Stage stage, CombatSimulation simulation, string definitionId, BoardHex at, UnitGroup side)
		{
			HexGridItem<GameHexGridItemData> hex = stage.board.GetHexItem(new OffsetCoord(at.column, at.row));
			Unit unit = new Unit(hex.data.position, side == UnitGroup.BadSide, "", UnitClass.Generic, side, UnityDefinitionsParser.instance.Definitions[definitionId]);
			unit.isAI = false;
			unit.HexGridItem = hex;
			simulation.AddUnit(unit);
			return unit;
		}

		private static Dictionary<Unit, UnitRecord> Records(Stage stage, List<Unit> all, Unit caster, CastRecord record)
		{
			Dictionary<Unit, UnitRecord> records = new Dictionary<Unit, UnitRecord>();
			foreach (Unit unit in all)
			{
				string label = unit.unitDefinition.id;
				for (int n = 2; records.Values.Any(r => r.label == label); n++)
				{
					label = unit.unitDefinition.id + "#" + n;
				}
				UnitRecord unitRecord = new UnitRecord
				{
					unit = unit.unitDefinition.id,
					label = label,
					caster = unit == caster,
					ally = unit.unitGroup == caster.unitGroup,
					hex = Hex(unit.HexGridItem),
					hexAfter = Hex(unit.HexGridItem),
					distance = stage.board.HexGrid.Distance(caster.HexGridItem, unit.HexGridItem)
				};
				records[unit] = unitRecord;
				record.units.Add(unitRecord);
			}
			return records;
		}

		private static void Snapshot(Dictionary<Unit, UnitRecord> records, bool before)
		{
			foreach (KeyValuePair<Unit, UnitRecord> pair in records)
			{
				float health = pair.Key.stats.GetStatValue("health");
				float armor = pair.Key.stats.GetStatValue("armor");
				if (before)
				{
					pair.Value.healthBefore = health;
					pair.Value.healthMax = pair.Key.stats.GetStatValue("health_max");
					pair.Value.armorBefore = armor;
				}
				else
				{
					pair.Value.healthAfter = health;
					pair.Value.armorAfter = armor;
					if (pair.Key.HexGridItem != null)
					{
						pair.Value.hexAfter = Hex(pair.Key.HexGridItem);
					}
					pair.Value.killed |= pair.Key.states.IsOn("DEAD");
				}
			}
		}

		/// <summary>Takes a share of a unit's health away before the cast (0: none), keeping at least 1.</summary>
		private static void Hurt(FightControl fight, Unit unit, float share)
		{
			if (share <= 0f)
			{
				return;
			}
			float most = unit.stats.GetStatValue("health_max");
			fight.SetHealth(unit, Mathf.Max(1f, Mathf.Round(most * (1f - Mathf.Clamp01(share)))));
		}

				private static void Settle(CombatSimulation simulation, int frames)
		{
			for (int i = 0; i < frames; i++)
			{
				simulation.Tick();
			}
		}

		private static void Finish(CombatSimulation simulation, CastRecord record)
		{
			record.frames = simulation.Clock.FrameCount;
			record.gameSeconds = (float)Math.Round(simulation.Clock.Time, 3);
		}
	}
}
