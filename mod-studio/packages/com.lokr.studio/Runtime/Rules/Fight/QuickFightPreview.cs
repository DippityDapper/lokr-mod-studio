using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Battlechest.Common.Game.Gameboard;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends.Controller.Game.Activities;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.ActivityInterfaces;
using Ironhide.Localization;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The quick fight's looks ahead (D2): the walk's path to a hex as the game walks it (PathTo, PathToUnit), an ability's chance to hit a unit (HitChance), and what using an ability would do to each unit (Preview), worked out by the game's own rules on a copy of the fight (Fork: the fight played again from its start with every call it was given, the same seed giving the same rolls), so the copy's cast is the very cast a click would make.</summary>
	public sealed partial class QuickFight
	{
		/// <summary>The beats a preview plays at most after its order before it stops looking.</summary>
		public const int PreviewMostSteps = 16;

		private ContentSet content;

		private readonly FightSetup started;

		private readonly List<Action<QuickFight>> calls = new List<Action<QuickFight>>();

		/// <summary>The calls that changed the fight since it started (each Advance, order, jump and change of who plays), so a copy plays them again.</summary>
		public int Calls => calls.Count;

		private void Note(Action<QuickFight> call, bool live = false, bool advance = false)
		{
			if (live)
			{
				liveCalls.Add(calls.Count);
			}
			if (!advance)
			{
				onlyAdvances = false;
			}
			calls.Add(call);
		}

		/// <summary>The game's tooltip of an ability for a card, as its fight's skill bar shows it (LocalizationHelper.SkillTooltipInfo: its name, its description with its values filled for its user; the game's cooldown line); left null when the game's text can't be read.</summary>
		private static void Tooltip(SkillActivityPointer skill, PlayerAbility card)
		{
			try
			{
				LocalizationHelper.SkillTooltipInfoData info = LocalizationHelper.SkillTooltipInfo(skill);
				card.tipName = info.foundData ? info.name : null;
				card.tipText = info.description;
				card.tipCooldown = LocalizationManager.instance.TryLocalizeString("skill_COOLDOWN", skill);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_QUICKFIGHT the game's tooltip for " + skill.AbilityId + " couldn't be read: " + exception.Message);
			}
		}

		/// <summary>A copy of the fight as it stands now, in a scope of its own: the fight set up again and every call it was given since played again in order (the same seed, so the same rolls and the same turns); null when it can't be made or doesn't come out the same.</summary>
		public QuickFight Fork()
		{
			if (content == null || scope == null || scope.Disposed || Over)
			{
				return null;
			}
			QuickFight fork = new QuickFight(started) { content = content };
			fork.metagame = new RulesMetagame(started.seed);
			fork.scope = new FightScope(content, fork.metagame, started.seed);
			using (fork.scope.Enter())
			{
				fork.Guarded(fork.Build);
			}
			foreach (Action<QuickFight> call in calls.ToList())
			{
				if (fork.Over)
				{
					break;
				}
				call(fork);
			}
			if (fork.State != State || fork.beats.Count != beats.Count || fork.Frame != Frame)
			{
				Debug.LogWarning("STUDIO_QUICKFIGHT a copy of the fight didn't come out the same (" + fork.State + ", " + fork.beats.Count + " beats, frame " + fork.Frame + "; the fight " + State + ", " + beats.Count + " beats, frame " + Frame + ")");
				fork.Dispose();
				return null;
			}
			return fork;
		}

		/// <summary>The game frame the fight's clock is at (0 before it is built).</summary>
		public int Frame => simulation?.Clock.FrameCount ?? 0;

		/// <summary>The walk to a hex of the player's unit as the game walks it (its move controller's path, cut where its walk left ends: MoveAndSkillInterface.WalkablePath): the hexes stepped, then those past its reach; null while the fight isn't waiting for the player or the hex can't be walked toward.</summary>
		public WalkPath PathTo(BoardHex hex)
		{
			if (State != FightStates.Waiting || party.WaitingUnit == null || !RulesBoard.Contains(hex))
			{
				return null;
			}
			WalkPath walk = null;
			using (scope.Enter())
			{
				Guarded(() =>
				{
					Unit unit = party.WaitingUnit;
					unit.moveController.Calculate();
					HexGridItem<GameHexGridItemData> item = stage.board.GetHexItem(new OffsetCoord(hex.column, hex.row));
					List<HexGridItem<GameHexGridItemData>> path = item == null || item == unit.HexGridItem ? null : unit.moveController.GetPath(item);
					if (path == null || path.Count == 0)
					{
						return;
					}
					Path split = MoveAndSkillInterface.WalkablePath(unit, path);
					walk = Walk(unit, split.steps.Select(s => s.node), split.remainder);
				});
			}
			return walk;
		}

		/// <summary>The walk a melee ability of the player's unit makes up to a unit (an index) before it strikes, as the game's aim draws it (MoveAndSkillInterface.FindPathToUnit: to the hex next to it the path ends on), its hexes past the walk left too; an empty walk when the user stands next to it already; null when it can't be walked toward (or the fight isn't waiting).</summary>
		public WalkPath PathToUnit(string ability, int target)
		{
			if (State != FightStates.Waiting || party.WaitingUnit == null || target < 0 || target >= units.Count)
			{
				return null;
			}
			WalkPath walk = null;
			using (scope.Enter())
			{
				Guarded(() =>
				{
					Unit unit = party.WaitingUnit;
					MoveAndSkillInterface face = Face(unit, ability);
					Unit other = units[target];
					if (face == null || other.HexGridItem == null || unit.HexGridItem == null)
					{
						return;
					}
					unit.moveController.Calculate();
					if (face.IsCloseToEnemy(unit, other))
					{
						walk = Walk(unit, Enumerable.Empty<HexGridItem<GameHexGridItemData>>(), Enumerable.Empty<HexGridItem<GameHexGridItemData>>());
						return;
					}
					face.FindPathToUnit(other);
					InterfaceDataRepository data = InterfaceDataRepository.instance;
					if (data.foundPath.Count == 0 && data.nonReachablePath.Count == 0)
					{
						return;
					}
					walk = Walk(unit, data.foundPath.ToList(), data.nonReachablePath.ToList());
				});
			}
			return walk;
		}

		private WalkPath Walk(Unit unit, IEnumerable<HexGridItem<GameHexGridItemData>> steps, IEnumerable<HexGridItem<GameHexGridItemData>> beyond)
		{
			WalkPath walk = new WalkPath { from = Hex(unit.HexGridItem), walkLeft = unit.states.IsOn("ROOTED") ? 0 : Mathf.Max(0, Mathf.RoundToInt(unit.stats.GetStatValue(Unit.WALK_SPEED_AVAILABLE))), endsTurn = unit.states.IsOn("WALKING_ENDS_TURN") };
			walk.steps.AddRange(steps.Where(h => h != null).Select(Hex));
			walk.beyond.AddRange(beyond.Where(h => h != null).Select(Hex).Where(h => !walk.steps.Contains(h)));
			return walk;
		}

		/// <summary>An ability's chance to hit a unit (an index) as the game works it out for the player's unit where it stands (AbilityInstance.ChanceToHit, from 0 to 1; -1 when the ability always hits: no HAS_CHANCE_TO_HIT), and the unit's chance to dodge a melee one (its evasion; 0 for others); null while the fight isn't waiting for the player.</summary>
		public (float hit, float dodge)? HitChance(string ability, int target)
		{
			if (State != FightStates.Waiting || party.WaitingUnit == null || target < 0 || target >= units.Count)
			{
				return null;
			}
			(float, float)? chance = null;
			using (scope.Enter())
			{
				Guarded(() =>
				{
					Unit unit = party.WaitingUnit;
					MoveAndSkillInterface face = Face(unit, ability);
					Unit other = units[target];
					if (face == null || other.HexGridItem == null || unit.HexGridItem == null)
					{
						return;
					}
					float hit = face.ChanceToHit(other);
					float dodge = face.IsMelee ? Mathf.Clamp01(other.stats.GetStatValue("evasion")) : 0f;
					chance = (hit < 0f ? -1f : Mathf.Clamp01(hit), dodge);
				});
			}
			return chance;
		}

		/// <summary>What using an ability of the player's unit on a unit (an index, -1: none) or at a hex would do to each unit, by the game's rules on copies of the fight (Fork): the cast as a click makes it (the same rolls), and with the least and the most of every roll, each copy's chances to hit and dodge made sure, so a hit's damage shows; a melee ability on a unit farther away walks up to it first as a second click then strikes; null when it can't be used there or no copy could be made.</summary>
		public FightPreview Preview(string ability, int target, BoardHex? hex = null)
		{
			List<List<UnitOutcome>> runs = new List<List<UnitOutcome>>();
			foreach (PreviewRolls rolls in new[] { PreviewRolls.Same, PreviewRolls.Least, PreviewRolls.Most })
			{
				List<UnitOutcome> run = PreviewOnce(ability, target, hex, rolls);
				if (run == null)
				{
					return runs.Count == 0 ? null : FightPreview.Of(ability, target, hex, runs);
				}
				runs.Add(run);
			}
			return FightPreview.Of(ability, target, hex, runs);
		}

		/// <summary>One copy's cast of Preview: what using the ability on the unit (or at the hex) did to each unit that something happened to, with its rolls as the fight's (Same) or at their least or most; null when it can't be used there or the copy couldn't be made.</summary>
		public List<UnitOutcome> PreviewOnce(string ability, int target, BoardHex? hex, PreviewRolls rolls)
		{
			if (State != FightStates.Waiting || party.WaitingUnit == null || target < 0 && !hex.HasValue)
			{
				return null;
			}
			QuickFight fork = Fork();
			if (fork == null)
			{
				return null;
			}
			try
			{
				return fork.Cast(ability, target, hex, rolls);
			}
			finally
			{
				fork.Dispose();
			}
		}

		/// <summary>Casts on this copy (Fork) and reads what the cast did: each closed beat of its user's actions after the order, until it waits again for the player or another unit's turn starts.</summary>
		private List<UnitOutcome> Cast(string ability, int target, BoardHex? hex, PreviewRolls rolls)
		{
			int user = turn.unit;
			using (scope.Enter())
			{
				Guarded(() => Rigged(party.WaitingUnit, rolls));
			}
			string refused = target >= 0 ? Use(ability, target) : UseAt(ability, hex.Value);
			if (refused != null)
			{
				return null;
			}
			int from = beats.Count;
			bool struck = false;
			for (int i = 0; i < PreviewMostSteps && !Over; i++)
			{
				if (State == FightStates.Waiting)
				{
					if (!struck && target >= 0 && turn.walkedUpTo == target && turn.walkedUpWith == ability)
					{
						struck = true;
						if (Use(ability, target) != null)
						{
							break;
						}
						from = beats.Count;
						continue;
					}
					break;
				}
				IReadOnlyList<FightBeat> closed = Advance(1);
				if (closed.Any(b => b.kind != FightBeatKinds.Action || b.actor != user))
				{
					break;
				}
			}
			Dictionary<int, UnitOutcome> outcomes = new Dictionary<int, UnitOutcome>();
			UnitOutcome Of(int unit)
			{
				if (!outcomes.TryGetValue(unit, out UnitOutcome outcome))
				{
					outcome = new UnitOutcome { unit = unit };
					outcomes[unit] = outcome;
				}
				return outcome;
			}
			foreach (FightBeat beat in beats.Skip(from).Where(b => b.kind == FightBeatKinds.Action && b.actor == user))
			{
				foreach (FightEvent e in beat.events.Where(e => e.unit >= 0))
				{
					switch (e.kind)
					{
						case FightEventKinds.Damage:
							Of(e.unit).health += e.healthLost;
							Of(e.unit).armor += e.armorBroken;
							break;
						case FightEventKinds.Healed:
							Of(e.unit).healed += e.amount;
							break;
						case FightEventKinds.Died:
							Of(e.unit).defeated = true;
							break;
						case FightEventKinds.StatusOn:
							if (!string.IsNullOrEmpty(e.status) && !Of(e.unit).statuses.Contains(e.status))
							{
								Of(e.unit).statuses.Add(e.status);
							}
							break;
					}
				}
			}
			return outcomes.Values.OrderBy(o => o.unit).ToList();
		}

		/// <summary>Makes sure of the cast's hits on this copy (its user's hit chance held at 1, every unit's evasion at 0: the game's clamp and its dodge roll then always let it through, the rolls still drawn as many times) and sets its rolls (Least, Most: every roll at its lowest or highest; Same: the fight's own).</summary>
		private void Rigged(Unit user, PreviewRolls rolls)
		{
			user.stats.OverrideStatValue("hitChanceMin", 1f);
			user.stats.OverrideStatValue("hitChanceMax", 1f);
			foreach (Unit unit in stage.units)
			{
				if (unit.stats.GetStatValue("evasion") > 0f)
				{
					unit.stats.OverrideStatValue("evasion", 0f);
				}
			}
			if (rolls != PreviewRolls.Same)
			{
				stage.Random = new EdgeRandom(rolls == PreviewRolls.Most);
			}
		}
	}

	/// <summary>Which rolls a preview's copy of the fight casts with: the fight's own (the very cast a click makes), or every roll at its least or its most.</summary>
	public enum PreviewRolls
	{
		Same,
		Least,
		Most
	}

	/// <summary>A roll that always comes out at the edge of its range (its least, or its most), for a preview's least and most damage.</summary>
	internal sealed class EdgeRandom : ISimRandom
	{
		private readonly bool most;

		/// <summary>Rolls at their most (else at their least).</summary>
		public EdgeRandom(bool most)
		{
			this.most = most;
		}

		public float Range(float minInclusive, float maxInclusive)
		{
			return most ? maxInclusive : minInclusive;
		}

		public int Range(int minInclusive, int maxExclusive)
		{
			return most && maxExclusive > minInclusive ? maxExclusive - 1 : minInclusive;
		}

		public Vector2 InsideUnitCircle()
		{
			return Vector2.zero;
		}
	}

	/// <summary>The walk of the player's unit to a hex as the game walks it: where it starts, the hexes it steps (each costing one hex of its walk), the hexes past what its walk left reaches (the game draws them as out of reach), its walk left before it, and whether walking ends its turn (WALKING_ENDS_TURN).</summary>
	[Serializable]
	public sealed class WalkPath
	{
		public BoardHex from;

		public List<BoardHex> steps = new List<BoardHex>();

		public List<BoardHex> beyond = new List<BoardHex>();

		public int walkLeft;

		public bool endsTurn;

		/// <summary>The hexes of walk it costs (a hex a step).</summary>
		public int Cost => steps.Count;

		/// <summary>Whether it reaches its end (nothing past the walk left).</summary>
		public bool Reaches => beyond.Count == 0;

		/// <summary>The hex it ends on (its last step), or where it starts when it steps none.</summary>
		public BoardHex End => steps.Count > 0 ? steps[steps.Count - 1] : from;
	}

	/// <summary>What one cast did to one unit (an index): health lost, armor broken, health healed, whether it was defeated, and the statuses put on it (ids, in order).</summary>
	[Serializable]
	public sealed class UnitOutcome
	{
		public int unit;

		public float health;

		public float armor;

		public float healed;

		public bool defeated;

		public List<string> statuses = new List<string>();
	}

	/// <summary>What using an ability on a unit or at a hex would do to one unit, over a preview's casts: the least and most health lost, armor broken and health healed, whether it is defeated in every cast or in some, and the statuses put on it.</summary>
	[Serializable]
	public sealed class UnitPreview
	{
		public int unit;

		public float healthLeast;

		public float healthMost;

		public float armorLeast;

		public float armorMost;

		public float healLeast;

		public float healMost;

		public bool defeatedAlways;

		public bool defeatedSometimes;

		/// <summary>The statuses the cast puts on it (ids: those of any of the casts, in the order first seen).</summary>
		public List<string> statuses = new List<string>();

		/// <summary>The least and the most damage it takes (armor and health together).</summary>
		public float DamageLeast => healthLeast + armorLeast;

		public float DamageMost => healthMost + armorMost;

		/// <summary>Whether its damage or healing differs between the casts (a range, not one number).</summary>
		public bool Ranges => !Mathf.Approximately(DamageLeast, DamageMost) || !Mathf.Approximately(healLeast, healMost);

		/// <summary>Whether anything happens to it in any cast.</summary>
		public bool Touched => DamageMost > 0.001f || healMost > 0.001f || defeatedSometimes || statuses.Count > 0;
	}

	/// <summary>What using an ability (by id) on a unit (an index, -1: none) or at a hex would do, by the game's rules (QuickFight.Preview): each unit something happens to, with the least and the most of it over the casts made, and the cast as a click makes it (Same: its outcome per unit).</summary>
	[Serializable]
	public sealed class FightPreview
	{
		public string ability;

		public int target = -1;

		public BoardHex hex;

		public bool atHex;

		public List<UnitPreview> units = new List<UnitPreview>();

		/// <summary>The cast with the fight's own rolls (the first made): what a click would do to each unit, its hits made sure.</summary>
		public List<UnitOutcome> same = new List<UnitOutcome>();

		/// <summary>A unit's preview (an index), or null when nothing happens to it.</summary>
		public UnitPreview Unit(int unit)
		{
			return units.FirstOrDefault(u => u.unit == unit);
		}

		/// <summary>The preview over casts' outcomes (the first the fight's own rolls).</summary>
		public static FightPreview Of(string ability, int target, BoardHex? hex, IReadOnlyList<List<UnitOutcome>> runs)
		{
			FightPreview preview = new FightPreview { ability = ability, target = target, hex = hex ?? default, atHex = hex.HasValue && target < 0 };
			if (runs.Count == 0)
			{
				return preview;
			}
			preview.same = runs[0].ToList();
			foreach (int unit in runs.SelectMany(r => r.Select(o => o.unit)).Distinct().OrderBy(u => u))
			{
				List<UnitOutcome> each = runs.Select(r => r.FirstOrDefault(o => o.unit == unit) ?? new UnitOutcome { unit = unit }).ToList();
				UnitPreview shown = new UnitPreview
				{
					unit = unit,
					healthLeast = each.Min(o => o.health),
					healthMost = each.Max(o => o.health),
					armorLeast = each.Min(o => o.armor),
					armorMost = each.Max(o => o.armor),
					healLeast = each.Min(o => o.healed),
					healMost = each.Max(o => o.healed),
					defeatedAlways = each.All(o => o.defeated),
					defeatedSometimes = each.Any(o => o.defeated),
					statuses = each.SelectMany(o => o.statuses ?? new List<string>()).Distinct().ToList()
				};
				if (shown.Touched)
				{
					preview.units.Add(shown);
				}
			}
			return preview;
		}
	}
}
