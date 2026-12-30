using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>Why a stage setup refused a move, an add, a take-off or a change of side, as codes.</summary>
	public static class SetupProblems
	{
		/// <summary>The hex is off the board.</summary>
		public const string OffTheBoard = "off_the_board";

		/// <summary>Another unit stands on the hex.</summary>
		public const string Taken = "taken";

		/// <summary>A rock stands on the hex.</summary>
		public const string Blocked = "blocked";

		/// <summary>That side already has the most units a side holds (StageSetup.MostPerSide).</summary>
		public const string SideFull = "side_full";

		/// <summary>The caster (the character, or whoever tries the ability) stays on the stage and on its side.</summary>
		public const string Caster = "caster";

		/// <summary>The unit isn't on the stage (or no unit was given).</summary>
		public const string NotThere = "not_there";

		/// <summary>No free hex is left on the board.</summary>
		public const string NoRoom = "no_room";

		/// <summary>The stage already has the most rocks it holds (StageSetup.MostRocks).</summary>
		public const string TooManyRocks = "too_many_rocks";
	}

	/// <summary>One unit of a stage setup: its unit id, the hex it stands on and its side (true: the caster's side).</summary>
	[Serializable]
	public sealed class SetupUnit
	{
		/// <summary>The unit definition id.</summary>
		public string unit;

		/// <summary>The hex it stands on.</summary>
		public BoardHex hex;

		/// <summary>True on the caster's side, false against it.</summary>
		public bool ally;
	}

	/// <summary>The units on a stage as the modder sets them up, like a fight's start: the caster first (the character, or whoever tries an ability; always on its own side, never taken off), then enemies and allies, each on a free hex of the rules' board, at most MostPerSide a side (the caster counts on its side), and rocks taking hexes; moves, adds, take-offs and changes of side answer with a problem code (SetupProblems) or null when done; which way each unit faces in a fight; the cast request's units; read and written as JSON (the caster's unit left out: the screen gives it).</summary>
	public sealed class StageSetup
	{
		/// <summary>The most units a side holds, the caster counted on its side.</summary>
		public const int MostPerSide = 6;

		/// <summary>The most rocks a setup holds.</summary>
		public const int MostRocks = 8;

		/// <summary>Where an enemy added goes first, as hex widths across and rows from the caster (Across: a whole number on rows an even number away, a half on the others), spread so no two stand where their figures overlap: a hex apart on a row, a hex and a half on rows next to each other (then the nearest free hex to the first).</summary>
		private static readonly (float across, int row)[] EnemySlots = { (2f, 0), (2f, -2), (2f, 2), (3.5f, -1), (3.5f, 1), (5f, 0), (3.5f, -3), (3.5f, 3), (5f, -2), (5f, 2), (6.5f, -1), (6.5f, 1) };

		/// <summary>Where an ally added goes first, as hex widths across and rows from the caster: the first next to it (an ability for one ally reaches it), the others beside and behind it, spread as the enemies' (then the nearest free hex to the first).</summary>
		private static readonly (float across, int row)[] AllySlots = { (-1f, 0), (0f, -2), (0f, 2), (-2.5f, -1), (-2.5f, 1), (-4f, 0), (-1.5f, -3), (-1.5f, 3), (-4f, -2), (-4f, 2) };

		/// <summary>Where a rock added goes first, as hex widths across and rows from the caster, beside the places units are added to rather than behind them and within their rows (so the stage needn't show more rows for them), then the nearest free hex to the first.</summary>
		private static readonly (float across, int row)[] RockSlots = { (1f, -2), (1f, 2), (-1f, -2), (-1f, 2), (5f, -2), (5f, 2), (-4f, -2), (-4f, 2) };

		private readonly List<SetupUnit> units = new List<SetupUnit>();

		private readonly List<BoardHex> rocks = new List<BoardHex>();

		/// <summary>A setup of only the caster, of this unit on this hex.</summary>
		public StageSetup(string caster, BoardHex casterHex)
		{
			units.Add(new SetupUnit { unit = caster, hex = RulesBoard.Contains(casterHex) ? casterHex : new BoardHex(4, 4), ally = true });
		}

		/// <summary>Every unit, the caster first.</summary>
		public IReadOnlyList<SetupUnit> Units => units;

		/// <summary>The caster.</summary>
		public SetupUnit Caster => units[0];

		/// <summary>The units other than the caster, in order (as the cast request lists them).</summary>
		public IEnumerable<SetupUnit> Others => units.Skip(1);

		/// <summary>The units against the caster, in order.</summary>
		public IEnumerable<SetupUnit> Enemies => units.Where(u => !u.ally);

		/// <summary>The units on the caster's side other than it, in order.</summary>
		public IEnumerable<SetupUnit> Allies => units.Skip(1).Where(u => u.ally);

		/// <summary>The hexes rocks take.</summary>
		public IReadOnlyList<BoardHex> Rocks => rocks;

		/// <summary>Counts every change, so a view can tell it is behind.</summary>
		public int Version { get; private set; }

		/// <summary>How many units a side has (the caster counted on its side).</summary>
		public int Count(bool ally)
		{
			return units.Count(u => u.ally == ally);
		}

		/// <summary>Whether a unit is the caster.</summary>
		public bool IsCaster(SetupUnit unit)
		{
			return unit != null && ReferenceEquals(unit, units[0]);
		}

		/// <summary>The unit standing on a hex, or null.</summary>
		public SetupUnit At(BoardHex hex)
		{
			return units.FirstOrDefault(u => u.hex == hex);
		}

		/// <summary>Whether a rock takes a hex.</summary>
		public bool HasRock(BoardHex hex)
		{
			return rocks.Contains(hex);
		}

		/// <summary>Whether a unit is on this setup.</summary>
		public bool Has(SetupUnit unit)
		{
			return unit != null && units.Contains(unit);
		}

		/// <summary>The place of a unit among the others (the cast request's aimAt), or -1 for the caster or one not on it.</summary>
		public int OtherIndex(SetupUnit unit)
		{
			int index = units.IndexOf(unit);
			return index <= 0 ? -1 : index - 1;
		}

		/// <summary>Why a unit can't stand on a hex (SetupProblems), or null when it can: on the board, no rock and no other unit there.</summary>
		public string WhyNotStand(SetupUnit unit, BoardHex hex)
		{
			if (!RulesBoard.Contains(hex))
			{
				return SetupProblems.OffTheBoard;
			}
			if (rocks.Contains(hex))
			{
				return SetupProblems.Blocked;
			}
			SetupUnit there = At(hex);
			return there != null && !ReferenceEquals(there, unit) ? SetupProblems.Taken : null;
		}

		/// <summary>Moves a unit to a hex; why not (SetupProblems), or null when it moved (or already stood there).</summary>
		public string Move(SetupUnit unit, BoardHex hex)
		{
			if (!Has(unit))
			{
				return SetupProblems.NotThere;
			}
			string problem = WhyNotStand(unit, hex);
			if (problem != null)
			{
				return problem;
			}
			if (unit.hex != hex)
			{
				unit.hex = hex;
				Version++;
			}
			return null;
		}

		/// <summary>Why a unit can't be added on a side (SetupProblems), or null when it can.</summary>
		public string WhyNotAdd(bool ally)
		{
			if (Count(ally) >= MostPerSide)
			{
				return SetupProblems.SideFull;
			}
			return FreeHex(ally ? AllySlots : EnemySlots) == null ? SetupProblems.NoRoom : null;
		}

		/// <summary>Adds a unit on a side, on the hex given when it is free, else the side's first free place round the caster (enemies in front of it, allies beside and behind it); null with why not (SetupProblems).</summary>
		public SetupUnit Add(string unitId, bool ally, out string problem, BoardHex? at = null)
		{
			problem = string.IsNullOrEmpty(unitId) ? SetupProblems.NotThere : Count(ally) >= MostPerSide ? SetupProblems.SideFull : null;
			if (problem != null)
			{
				return null;
			}
			BoardHex? hex = at.HasValue && WhyNotStand(null, at.Value) == null ? at : FreeHex(ally ? AllySlots : EnemySlots);
			if (!hex.HasValue)
			{
				problem = SetupProblems.NoRoom;
				return null;
			}
			SetupUnit made = new SetupUnit { unit = unitId, hex = hex.Value, ally = ally };
			units.Add(made);
			Version++;
			return made;
		}

		/// <summary>Takes a unit off; why not (SetupProblems: the caster stays), or null when it was taken off.</summary>
		public string Remove(SetupUnit unit)
		{
			if (!Has(unit))
			{
				return SetupProblems.NotThere;
			}
			if (IsCaster(unit))
			{
				return SetupProblems.Caster;
			}
			units.Remove(unit);
			Version++;
			return null;
		}

		/// <summary>Puts a unit on the other side; why not (SetupProblems: the caster stays on its own, a full side takes no more), or null when it changed sides.</summary>
		public string ChangeSide(SetupUnit unit)
		{
			if (!Has(unit))
			{
				return SetupProblems.NotThere;
			}
			if (IsCaster(unit))
			{
				return SetupProblems.Caster;
			}
			if (Count(!unit.ally) >= MostPerSide)
			{
				return SetupProblems.SideFull;
			}
			unit.ally = !unit.ally;
			Version++;
			return null;
		}

		/// <summary>Makes a unit another unit id where it stands (the caster's when its level changes, or the first enemy's when another opponent is picked); false when it isn't on the setup or no id is given.</summary>
		public bool Replace(SetupUnit unit, string unitId)
		{
			if (!Has(unit) || string.IsNullOrEmpty(unitId))
			{
				return false;
			}
			if (unit.unit != unitId)
			{
				unit.unit = unitId;
				Version++;
			}
			return true;
		}

		/// <summary>Takes off every unit (never the caster) the test says no to (units the content no longer has); returns how many.</summary>
		public int RemoveWhere(Func<SetupUnit, bool> gone)
		{
			int removed = units.Skip(1).Where(gone).ToList().Count(u => units.Remove(u));
			if (removed > 0)
			{
				Version++;
			}
			return removed;
		}

		/// <summary>Why a rock can't be added (SetupProblems), or null when it can.</summary>
		public string WhyNotAddRock()
		{
			if (rocks.Count >= MostRocks)
			{
				return SetupProblems.TooManyRocks;
			}
			return FreeHex(RockSlots) == null ? SetupProblems.NoRoom : null;
		}

		/// <summary>Puts a rock on the hex given when it is free, else on the first free hex round the caster; the hex, or null with why not (SetupProblems).</summary>
		public BoardHex? AddRock(out string problem, BoardHex? at = null)
		{
			problem = rocks.Count >= MostRocks ? SetupProblems.TooManyRocks : null;
			if (problem != null)
			{
				return null;
			}
			BoardHex? hex = at.HasValue && WhyNotStand(null, at.Value) == null ? at : FreeHex(RockSlots);
			if (!hex.HasValue)
			{
				problem = SetupProblems.NoRoom;
				return null;
			}
			rocks.Add(hex.Value);
			Version++;
			return hex;
		}

		/// <summary>Moves a rock to another hex; why not (SetupProblems), or null when it moved.</summary>
		public string MoveRock(BoardHex from, BoardHex to)
		{
			if (!rocks.Contains(from))
			{
				return SetupProblems.NotThere;
			}
			if (from == to)
			{
				return null;
			}
			string problem = WhyNotStand(null, to);
			if (problem != null)
			{
				return problem;
			}
			rocks[rocks.IndexOf(from)] = to;
			Version++;
			return null;
		}

		/// <summary>Takes the rock off a hex; false when none is there.</summary>
		public bool RemoveRock(BoardHex hex)
		{
			if (!rocks.Remove(hex))
			{
				return false;
			}
			Version++;
			return true;
		}

		/// <summary>The first free hex of some places round the caster, else the free hex nearest the first of them (then the nearest the caster); null when the board is full.</summary>
		private BoardHex? FreeHex((float across, int row)[] slots)
		{
			foreach ((float across, int row) slot in slots)
			{
				BoardHex hex = Slot(Caster.hex, slot.across, slot.row);
				if (WhyNotStand(null, hex) == null)
				{
					return hex;
				}
			}
			BoardHex first = Slot(Caster.hex, slots[0].across, slots[0].row);
			return NearestFree(new BoardHex(Math.Max(0, Math.Min(RulesBoard.Width - 1, first.column)), Math.Max(0, Math.Min(RulesBoard.Height - 1, first.row))));
		}

		/// <summary>The hex some hex widths across and rows from a hex (Across: odd rows shifted right by half), the nearest column on that row.</summary>
		public static BoardHex Slot(BoardHex from, float across, int rows)
		{
			int row = from.row + rows;
			float at = Across(from) + across - ((row & 1) == 1 ? 0.5f : 0f);
			return new BoardHex((int)Math.Floor(at + 0.5f), row);
		}

		/// <summary>The free hex nearest a hex (itself when free), the nearer the caster first among those as near; null when the board is full.</summary>
		public BoardHex? NearestFree(BoardHex near)
		{
			BoardHex? best = null;
			int bestDistance = int.MaxValue;
			int bestFromCaster = int.MaxValue;
			for (int row = 0; row < RulesBoard.Height; row++)
			{
				for (int column = 0; column < RulesBoard.Width; column++)
				{
					BoardHex hex = new BoardHex(column, row);
					if (WhyNotStand(null, hex) != null)
					{
						continue;
					}
					int distance = BoardHex.Distance(near, hex);
					int fromCaster = BoardHex.Distance(Caster.hex, hex);
					if (distance < bestDistance || distance == bestDistance && fromCaster < bestFromCaster)
					{
						best = hex;
						bestDistance = distance;
						bestFromCaster = fromCaster;
					}
				}
			}
			return best;
		}

		/// <summary>Where a hex's middle falls across the board, in hex widths (odd rows shifted right by half).</summary>
		public static float Across(BoardHex hex)
		{
			return hex.column + ((hex.row & 1) == 1 ? 0.5f : 0f);
		}

		/// <summary>Whether a unit faces left, as in a fight: toward the nearest unit of the other side (the first listed among those as near), else as its side starts a fight (the caster's side facing right, the other left).</summary>
		public bool FacesLeft(SetupUnit unit)
		{
			SetupUnit nearest = NearestFoe(unit);
			if (nearest != null && Math.Abs(Across(nearest.hex) - Across(unit.hex)) > 0.01f)
			{
				return Across(nearest.hex) < Across(unit.hex);
			}
			return !unit.ally;
		}

		/// <summary>The nearest unit of the other side to a unit (the first listed among those as near), or null when there is none.</summary>
		public SetupUnit NearestFoe(SetupUnit unit)
		{
			SetupUnit nearest = null;
			int distance = int.MaxValue;
			foreach (SetupUnit other in units)
			{
				if (other.ally == unit.ally)
				{
					continue;
				}
				int d = BoardHex.Distance(unit.hex, other.hex);
				if (d < distance)
				{
					nearest = other;
					distance = d;
				}
			}
			return nearest;
		}

		/// <summary>The other units as a cast request lists them (their side, the caster's side hurt by a share of its health when hurt is above 0).</summary>
		public List<BoardUnit> BoardUnits(float alliesHurt = 0f)
		{
			return Others.Select(u => new BoardUnit { unit = u.unit, hex = u.hex, ally = u.ally, hurt = u.ally ? alliesHurt : 0f }).ToList();
		}

		/// <summary>The units' names as screens say them: each unit's name from gameName (its id when none), numbered ("Orc Warrior 2", ability_screen.unit_numbered) when more than one unit other than the caster has it; the caster named casterName.</summary>
		public Dictionary<SetupUnit, string> Names(Func<string, string> gameName, string casterName)
		{
			Dictionary<SetupUnit, string> names = new Dictionary<SetupUnit, string>();
			Dictionary<string, string> plain = Others.Select(u => u.unit).Distinct().ToDictionary(id => id, id => gameName?.Invoke(id) ?? id);
			Dictionary<string, int> counts = Others.GroupBy(u => plain[u.unit]).ToDictionary(g => g.Key, g => g.Count());
			Dictionary<string, int> numbers = new Dictionary<string, int>();
			names[Caster] = casterName ?? Caster.unit;
			foreach (SetupUnit unit in Others)
			{
				string name = plain[unit.unit];
				if (counts[name] > 1)
				{
					numbers[name] = numbers.TryGetValue(name, out int n) ? n + 1 : 1;
					name = StudioText.Get("ability_screen.unit_numbered", ("name", name), ("number", numbers[name]));
				}
				names[unit] = name;
			}
			return names;
		}

		/// <summary>The number a unit wears on the stage (its number in its name, 0: none).</summary>
		public int NumberOf(SetupUnit unit, Func<string, string> gameName)
		{
			if (unit == null || IsCaster(unit))
			{
				return 0;
			}
			string name = gameName?.Invoke(unit.unit) ?? unit.unit;
			List<SetupUnit> same = Others.Where(u => (gameName?.Invoke(u.unit) ?? u.unit) == name).ToList();
			return same.Count > 1 ? same.IndexOf(unit) + 1 : 0;
		}

		/// <summary>A copy to change apart from it.</summary>
		public StageSetup Copy()
		{
			StageSetup copy = new StageSetup(Caster.unit, Caster.hex);
			foreach (SetupUnit unit in Others)
			{
				copy.units.Add(new SetupUnit { unit = unit.unit, hex = unit.hex, ally = unit.ally });
			}
			copy.rocks.AddRange(rocks);
			return copy;
		}

		/// <summary>Whether two setups have the same units on the same hexes and sides, the same rocks (the caster's unit aside).</summary>
		public bool SameAs(StageSetup other)
		{
			return other != null && ToJson().ToString() == other.ToJson().ToString();
		}

		/// <summary>It as JSON: {"caster": [column, row], "units": [{"unit", "hex": [column, row], "ally"}], "rocks": [[column, row]]} (the caster's unit left out: the screen gives it).</summary>
		public JSONObject ToJson()
		{
			JSONObject json = new JSONObject();
			json["caster"] = HexJson(Caster.hex);
			JSONArray list = new JSONArray();
			foreach (SetupUnit unit in Others)
			{
				JSONObject entry = new JSONObject();
				entry["unit"] = unit.unit;
				entry["hex"] = HexJson(unit.hex);
				entry["ally"] = unit.ally;
				list.Add(entry);
			}
			json["units"] = list;
			if (rocks.Count > 0)
			{
				JSONArray stones = new JSONArray();
				foreach (BoardHex rock in rocks)
				{
					stones.Add(HexJson(rock));
				}
				json["rocks"] = stones;
			}
			return json;
		}

		/// <summary>A setup read from JSON as ToJson writes it, its caster this unit; units and rocks off the board, on a hex already taken, without an id or past a side's most left out; null when it isn't a setup (no caster's hex on the board).</summary>
		public static StageSetup FromJson(JSONNode json, string caster)
		{
			if (json == null || !json.IsObject || !TryHex(json["caster"], out BoardHex casterHex) || !RulesBoard.Contains(casterHex))
			{
				return null;
			}
			StageSetup setup = new StageSetup(caster, casterHex);
			JSONNode list = json["units"];
			if (list != null && list.IsArray)
			{
				foreach (JSONNode entry in list.Children)
				{
					string unit = entry != null && entry.IsObject && entry["unit"] != null ? entry["unit"].Value : null;
					bool ally = entry != null && entry.IsObject && entry["ally"] != null && entry["ally"].AsBool;
					if (string.IsNullOrEmpty(unit) || !TryHex(entry["hex"], out BoardHex hex) || setup.WhyNotStand(null, hex) != null || setup.Count(ally) >= MostPerSide)
					{
						continue;
					}
					setup.units.Add(new SetupUnit { unit = unit, hex = hex, ally = ally });
				}
			}
			JSONNode stones = json["rocks"];
			if (stones != null && stones.IsArray)
			{
				foreach (JSONNode stone in stones.Children)
				{
					if (setup.rocks.Count < MostRocks && TryHex(stone, out BoardHex hex) && setup.WhyNotStand(null, hex) == null)
					{
						setup.rocks.Add(hex);
					}
				}
			}
			return setup;
		}

		private static JSONArray HexJson(BoardHex hex)
		{
			JSONArray pair = new JSONArray();
			pair.Add(hex.column);
			pair.Add(hex.row);
			return pair;
		}

		private static bool TryHex(JSONNode json, out BoardHex hex)
		{
			hex = default;
			if (json == null || !json.IsArray || json.Count != 2 || !json[0].IsNumber || !json[1].IsNumber)
			{
				return false;
			}
			hex = new BoardHex(json[0].AsInt, json[1].AsInt);
			return true;
		}
	}
}
