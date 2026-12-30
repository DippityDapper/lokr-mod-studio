using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Ironhide.Battlechest.Common.Game.Gameboard;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends;
using Ironhide.Legends.Controller.Game;
using Ironhide.Legends.Controller.Game.AI;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Game.Fight;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Ironhide.Legends.Model.Metagame.Encounters;
using UnityEngine;

namespace Lokr.Studio.Ai
{
	/// <summary>A unit standing on the board beside the thinker: its unit id, its hex, whether it fights the thinker (a hero against an enemy) or stands with it, and the share of its health it has (1: unhurt).</summary>
	[Serializable]
	public sealed class AiStand
	{
		public string unit;

		public BoardHex hex;

		public bool foe = true;

		public float health = 1f;
	}

	/// <summary>What to think through: the thinker (a unit the game's AI plays, on the enemies' side) and its hex, an ability given to it when it lacks it, the units round it, the seed, and either its next turn alone (the others passing) or the whole fight played by the AI for a few rounds.</summary>
	[Serializable]
	public sealed class AiThinkRequest
	{
		/// <summary>The thinker's hex on the board, right of the middle.</summary>
		public static readonly BoardHex ThinkerHex = new BoardHex(9, 4);

		public string thinker;

		public BoardHex hex = ThinkerHex;

		public string ability;

		public List<AiStand> others = new List<AiStand>();

		public int seed = 4242;

		public bool wholeFight;

		public int rounds = 3;

		/// <summary>The most decisions kept (a fight played).</summary>
		public int most = 60;

		/// <summary>The share of its health the thinker has when its turn comes (1: unhurt), to watch a hurt unit think.</summary>
		public float thinkerHealth = 1f;

		/// <summary>The usual board to watch an AI think on: the thinker (with the ability) facing two heroes, the near one unhurt and the far one beside it hurt (so the nearest and the weakest differ, and an area can take both), and one of its own side hurt beside it (so a healer has someone to heal).</summary>
		public static AiThinkRequest Usual(string thinker, string ability, string hero, string otherHero, string ally)
		{
			AiThinkRequest request = new AiThinkRequest { thinker = thinker, ability = ability };
			request.others.Add(new AiStand { unit = hero, hex = new BoardHex(6, 4) });
			request.others.Add(new AiStand { unit = otherHero ?? hero, hex = new BoardHex(5, 3), health = 0.4f });
			if (!string.IsNullOrEmpty(ally))
			{
				request.others.Add(new AiStand { unit = ally, hex = new BoardHex(10, 3), foe = false, health = 0.5f });
			}
			return request;
		}

		/// <summary>A copy that plays the whole fight for this many rounds.</summary>
		public AiThinkRequest Played(int rounds)
		{
			AiThinkRequest copy = (AiThinkRequest)MemberwiseClone();
			copy.others = others.Select(o => new AiStand { unit = o.unit, hex = o.hex, foe = o.foe, health = o.health }).ToList();
			copy.wholeFight = true;
			copy.rounds = rounds;
			return copy;
		}
	}

	/// <summary>Watches the game's AI think, headless with the game's own fight rules (as RulesCaster casts, safe beside the stage's live views: FightGlobals): puts the thinker on the enemies' side under the AI with the ability, the others round it (heroes against it, hurt as asked), then plays its next turn (everyone else passing) or the whole fight under the AI for a few rounds, keeping each decision as the game made it (AIExperiment.Decided: every option, its score and parts, the one picked, what it didn't weigh and why) in plain codes and numbers (AiThinking); seeded, the same request giving the same record.</summary>
	public static class AiFight
	{
		private const int FrameCap = 60 * 60 * 3;

		/// <summary>Thinks a request through in a content and returns what the AI weighed.</summary>
		public static AiThinking Think(StudioContent content, AiThinkRequest request)
		{
			return Think(content.Set, request);
		}

		/// <summary>Thinks a request through in a content set and returns what the AI weighed.</summary>
		public static AiThinking Think(ContentSet content, AiThinkRequest request)
		{
			Stopwatch watch = Stopwatch.StartNew();
			AiThinking record = new AiThinking { thinker = request.thinker, ability = request.ability };
			Application.LogCallback collect = (message, stack, type) =>
			{
				if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !ShippedErrors.Patterns.Any(known => known.IsMatch(message)) && record.errors.Count < 20)
				{
					record.errors.Add(message.Split('\n')[0]);
					record.brokeIn = record.brokeIn ?? BrokeIn(stack) ?? BrokeIn(message);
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
					record.answer = AiAnswers.Failed;
					record.errors.Add(exception.GetType().Name + ": " + exception.Message);
					record.brokeIn = record.brokeIn ?? BrokeIn(exception.ToString());
					UnityEngine.Debug.LogWarning("STUDIO_AI think " + request.thinker + " threw: " + exception);
				}
				finally
				{
					Application.logMessageReceived -= collect;
				}
			}
			record.ms = watch.Elapsed.TotalMilliseconds;
			return record;
		}

		/// <summary>The consideration type a stack or message names as throwing (its "...Consideration.GetData" frame), without "Consideration", or null.</summary>
		public static string BrokeIn(string stack)
		{
			System.Text.RegularExpressions.Match frame = System.Text.RegularExpressions.Regex.Match(stack ?? "", "([A-Za-z]+)Consideration[.:]GetData");
			return frame.Success ? frame.Groups[1].Value : null;
		}

		private static bool Known(AiThinkRequest request, AiThinking record)
		{
			IDictionary<string, UnitDefinition> definitions = UnityDefinitionsParser.instance.Definitions;
			foreach (string unit in new[] { request.thinker }.Concat(request.others.Select(o => o.unit)))
			{
				if (string.IsNullOrEmpty(unit) || !definitions.ContainsKey(unit))
				{
					record.answer = AiAnswers.UnknownUnit;
					record.errors.Add(unit ?? "");
					return false;
				}
			}
			if (!string.IsNullOrEmpty(request.ability) && !AbilitiesDefinitions.instance.abilities.ContainsKey(request.ability))
			{
				record.answer = AiAnswers.UnknownAbility;
				record.errors.Add(request.ability);
				return false;
			}
			return true;
		}

		private static void Fight(RulesMetagame metagame, AiThinkRequest request, AiThinking record)
		{
			metagame.EncounterManager.LoadEncounterLogic(EncounterSession.DefaultLogic);
			Stage stage = new Stage();
			Stage.instance = stage;
			DuelScenario.Seed(stage, request.seed);
			using (CombatSimulation simulation = new CombatSimulation(stage, request.seed))
			{
				metagame.Clock = simulation.Clock;
				stage.CreateBoard(RulesBoard.HexSize, RulesBoard.Offset, RulesBoard.Width, RulesBoard.Height);
				Unit thinker = Place(stage, simulation, request.thinker, request.hex, UnitGroup.BadSide);
				List<(Unit unit, AiStand stand)> others = request.others.Select(o => (Place(stage, simulation, o.unit, o.hex, o.foe ? UnitGroup.GoodSide : UnitGroup.BadSide), o)).ToList();
				EncounterSetup.AddTurnMarker(stage);
				EncounterScenario.PlaceUnitsOnBoard(stage);
				Dictionary<Unit, string> labels = Labels(new[] { thinker }.Concat(others.Select(o => o.unit)).ToList());
				AITurnRunner ai = new AITurnRunner(stage);
				stage.TurnDriver = ai;
				FightControl fight = stage.Control;
				bool started = false;
				bool turnOver = false;
				fight.TurnStarted += unit =>
				{
					if (unit == thinker)
					{
						started = true;
					}
				};
				fight.TurnEnded += unit =>
				{
					if (unit == thinker && started)
					{
						turnOver = true;
					}
				};
				Action<AIEvaluationLog> keep = log =>
				{
					if (log.unit != null && labels.ContainsKey(log.unit) && record.decisions.Count < request.most && (request.wholeFight || log.unit == thinker))
					{
						record.decisions.Add(Decision(log, record.decisions.Count + 1, fight.Round, thinker, labels, stage));
					}
				};
				simulation.Tick();
				stage.StartFight();
				Settle(simulation, 30);
				if (!string.IsNullOrEmpty(request.ability) && !thinker.HasSkill(request.ability))
				{
					fight.GiveAbility(thinker, request.ability);
					Settle(simulation, 10);
				}
				if (request.thinkerHealth < 0.999f)
				{
					fight.SetHealth(thinker, Mathf.Max(1f, Mathf.Round(thinker.stats.GetStatValue("health_max") * Mathf.Clamp01(request.thinkerHealth))));
				}
				foreach ((Unit unit, AiStand stand) in others)
				{
					if (stand.health < 0.999f)
					{
						float most = unit.stats.GetStatValue("health_max");
						fight.SetHealth(unit, Mathf.Max(1f, Mathf.Round(most * Mathf.Clamp01(stand.health))));
					}
					if (!request.wholeFight)
					{
						fight.SetControl(unit, UnitControl.Passive);
					}
				}
				Settle(simulation, 5);
				record.start = Board(stage, thinker, labels);
				AIExperiment.Decided += keep;
				try
				{
					if (request.wholeFight)
					{
						simulation.RunUntil(() =>
						{
							ai.LateUpdate();
							return !fight.IsFighting || fight.Round > request.rounds || record.decisions.Count >= request.most;
						}, FrameCap);
					}
					else
					{
						fight.GoToTurn(thinker);
						simulation.RunUntil(() =>
						{
							ai.LateUpdate();
							return turnOver || !fight.IsFighting || record.decisions.Count >= request.most;
						}, FrameCap);
						if (!started)
						{
							record.answer = AiAnswers.NoTurn;
						}
					}
				}
				finally
				{
					AIExperiment.Decided -= keep;
				}
				Settle(simulation, 20);
				record.rounds = fight.Round;
				record.ended = !fight.IsFighting;
				record.end = Board(stage, thinker, labels);
			}
		}

		private static Unit Place(Stage stage, CombatSimulation simulation, string definitionId, BoardHex at, UnitGroup side)
		{
			HexGridItem<GameHexGridItemData> hex = stage.board.GetHexItem(new OffsetCoord(at.column, at.row));
			Unit unit = new Unit(hex.data.position, side == UnitGroup.BadSide, "", UnitClass.Generic, side, UnityDefinitionsParser.instance.Definitions[definitionId]);
			unit.isAI = true;
			unit.HexGridItem = hex;
			simulation.AddUnit(unit);
			return unit;
		}

		private static Dictionary<Unit, string> Labels(List<Unit> units)
		{
			Dictionary<Unit, string> labels = new Dictionary<Unit, string>();
			foreach (Unit unit in units)
			{
				string label = unit.unitDefinition.id;
				for (int n = 2; labels.Values.Contains(label); n++)
				{
					label = unit.unitDefinition.id + "#" + n;
				}
				labels[unit] = label;
			}
			return labels;
		}

		private static List<AiUnitAt> Board(Stage stage, Unit thinker, Dictionary<Unit, string> labels)
		{
			return labels.Select(pair => new AiUnitAt
			{
				label = pair.Value,
				unit = pair.Key.unitDefinition.id,
				hex = pair.Key.HexGridItem != null ? Hex(pair.Key.HexGridItem) : new BoardHex(-1, -1),
				thinkerSide = pair.Key.unitGroup == thinker.unitGroup,
				thinker = pair.Key == thinker,
				health = pair.Key.stats.GetStatValue("health"),
				healthMax = pair.Key.stats.GetStatValue("health_max"),
				dead = pair.Key.states.IsOn("DEAD")
			}).ToList();
		}

		private static BoardHex Hex(HexGridItem<GameHexGridItemData> hex)
		{
			return new BoardHex(hex.offsetCoord.col, hex.offsetCoord.row);
		}

		/// <summary>A decision of the game's AI as it made it (its log), in plain codes and numbers: who (labelled as labels says, the thinker marked), where everyone stood, every option with the one picked, what it didn't weigh and why, why it weighed no walk. Changes nothing and draws no random (an AIExperiment.Decided listener's rule).</summary>
		public static AiDecision Decision(AIEvaluationLog log, int number, int round, Unit thinker, Dictionary<Unit, string> labels, Stage stage)
		{
			Unit unit = log.unit;
			AiDecision decision = new AiDecision
			{
				number = number,
				round = round,
				action = log.actionNumber,
				unit = labels[unit],
				at = unit.HexGridItem != null ? Hex(unit.HexGridItem) : new BoardHex(-1, -1),
				thinker = unit == thinker,
				board = Board(stage, thinker, labels)
			};
			for (int i = 0; i < log.candidates.Count; i++)
			{
				AiOption option = Option(log.candidates[i], labels, stage);
				option.picked = i == log.selected;
				decision.options.Add(option);
			}
			bool enemies = stage.units.Any(u => u != unit && labels.ContainsKey(u) && u.unitGroup != unit.unitGroup && !u.states.IsOn("DEAD"));
			foreach (KeyValuePair<string, SkillActivityPointer> skill in unit.skills)
			{
				AiSkipped skipped = Skipped(skill.Key, skill.Value, decision.options, enemies);
				if (skipped != null)
				{
					decision.skipped.Add(skipped);
				}
			}
			if (!decision.options.Any(o => o.kind == AiOptionKind.Walk || o.kind == AiOptionKind.Move))
			{
				decision.walkWeighed = false;
				decision.noWalk = decision.skipped.Any(s => s.reason == AiSkipReason.DecidesItself) ? AiNoWalk.MoveSkills : !enemies ? AiNoWalk.NoEnemies : decision.options.Any(o => o.kind == AiOptionKind.Use && o.score > 0.001f) ? AiNoWalk.CanUse : AiNoWalk.NoPath;
			}
			return decision;
		}

		private static AiOption Option(AIActionCandidate action, Dictionary<Unit, string> labels, Stage stage)
		{
			AiOption option = new AiOption { rank = action.rank, score = action.utility };
			bool use = action.activityInterface != null && action.activityInterface.AbilityInstance != null && !action.passTurn && action.pathNew == null && action.path == null;
			if (action.passTurn)
			{
				option.kind = AiOptionKind.Pass;
			}
			else if (action.name == "default_walk")
			{
				option.kind = AiOptionKind.Walk;
				Unit toward = action.debug?.target;
				option.target = toward != null && labels.TryGetValue(toward, out string label) ? label : null;
				SetEnd(option, action.pathNew);
			}
			else if (action.pathNew != null)
			{
				option.kind = AiOptionKind.Move;
				option.move = action.comment == "RETREAT" ? AiMoveKind.Retreat : MoveOf(action.name);
				option.target = action.target != null && labels.TryGetValue(action.target, out string label) ? label : null;
				SetEnd(option, action.pathNew);
			}
			else if (use)
			{
				option.kind = AiOptionKind.Use;
				option.ability = action.activityInterface.AbilityInstance.AbilityId;
				option.noAi = action.activityInterface.AbilityInstance.Ability?.Brain == null;
				if (action.target != null)
				{
					option.target = labels.TryGetValue(action.target, out string label) ? label : action.target.unitDefinition?.id;
				}
				else
				{
					HexGridItem<GameHexGridItemData> hex = stage.board.PointToHexItem(action.targetPosition);
					option.atHex = hex != null;
					option.hex = hex != null ? Hex(hex) : new BoardHex(-1, -1);
				}
			}
			else
			{
				option.kind = AiOptionKind.Other;
				option.ability = action.name;
				option.target = action.target != null && labels.TryGetValue(action.target, out string label) ? label : null;
			}
			AIUtilityDebugAction debug = action.debug;
			if (debug != null)
			{
				option.evened = debug.compensatedUtility;
				option.raw = debug.rawUtility;
				option.weight = debug.compensatedUtility > 0f ? debug.weightedUtility / debug.compensatedUtility : option.kind == AiOptionKind.Move ? float.NaN : action.activityInterface?.AbilityInstance?.Ability?.Brain?.dse?.weight ?? 0f;
				foreach (AIUtilityDebugConsideration part in debug.considerations ?? new List<AIUtilityDebugConsideration>())
				{
					option.parts.Add(new AiPart { name = part.name, type = part.type, input = part.input, output = part.output, curve = CurveText(part.responseCurve), raw = RawOf(part.extraDebug) });
				}
			}
			return option;
		}

		private static void SetEnd(AiOption option, Ironhide.Legends.Model.Game.Units.Path path)
		{
			Ironhide.Legends.Model.Game.Units.Path.Step last = path?.steps != null && path.steps.Count > 0 ? path.steps[path.steps.Count - 1] : null;
			if (last?.node != null)
			{
				option.atHex = true;
				option.hex = Hex(last.node);
			}
		}

		/// <summary>A curve as the game writes it, its numbers read back invariantly (the game's ToString uses the computer's own number format).</summary>
		private static string CurveText(ResponseCurve curve)
		{
			if (curve == null)
			{
				return "";
			}
			string[] parts = curve.ToString().Split('|');
			if (parts.Length != 5)
			{
				return curve.ToString();
			}
			for (int i = 1; i < 5; i++)
			{
				if (float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out float value))
				{
					parts[i] = AiCurve.Number(value);
				}
			}
			return string.Join("|", parts);
		}

		/// <summary>What a consideration measured before scaling, as the game notes it (hexes away or units counted, a stat's value), or NaN.</summary>
		private static float RawOf(object noted)
		{
			if (noted is DistanceToTargetConsideration.DistanceDebugConsideration distance)
			{
				return distance.distance;
			}
			if (noted is UnitStatValueConsideration.UnitStatValueDebugConsideration stat)
			{
				return stat.rawValue;
			}
			return float.NaN;
		}

		/// <summary>Which of the game's move AIs a candidate's name says made it.</summary>
		public static AiMoveKind MoveOf(string name)
		{
			switch (name)
			{
				case "KeepDistanceAI":
				case "KeepDistanceAI2":
					return AiMoveKind.StepAway;
				case "GetInRangeAI":
					return AiMoveKind.IntoRange;
				case "GetCloseToUnitAI":
					return AiMoveKind.Closer;
				case "RetreatIfWeakAI":
					return AiMoveKind.Retreat;
				default:
					return AiMoveKind.Other;
			}
		}

		private static AiSkipped Skipped(string id, SkillActivityPointer skill, List<AiOption> options, bool enemies)
		{
			if (!skill.IsInteractive || skill.abilityInstance == null)
			{
				return null;
			}
			if (skill.abilityInstance.ListensToEvent("OnThink"))
			{
				return new AiSkipped { ability = id, reason = AiSkipReason.DecidesItself };
			}
			if (Ironhide.Legends.Scripting.ThingSkills.IsThingSkill(id))
			{
				return null;
			}
			if (skill.abilityInstance.Ability?.Brain == null)
			{
				return new AiSkipped { ability = id, reason = AiSkipReason.NoAi };
			}
			if (!skill.CanExecute)
			{
				if (skill.TurnsRemainingInCooldown > 0)
				{
					return new AiSkipped { ability = id, reason = AiSkipReason.Cooldown, turns = Mathf.RoundToInt(skill.TurnsRemainingInCooldown) };
				}
				if (!skill.abilityInstance.HasEnoughAP)
				{
					return new AiSkipped { ability = id, reason = AiSkipReason.Actions, cost = Mathf.RoundToInt(skill.APCost) };
				}
				return new AiSkipped { ability = id, reason = AiSkipReason.CantNow };
			}
			if (!options.Any(o => o.kind == AiOptionKind.Use && o.ability == id))
			{
				return new AiSkipped { ability = id, reason = enemies ? AiSkipReason.NoTarget : AiSkipReason.NoEnemies };
			}
			return null;
		}

		private static void Settle(CombatSimulation simulation, int frames)
		{
			for (int i = 0; i < frames; i++)
			{
				simulation.Tick();
			}
		}
	}
}
