using System;
using System.Collections.Generic;

namespace Lokr.Studio
{
	/// <summary>A unit standing on the board for a cast: its unit definition id, its hex and its side (the caster's or its enemies').</summary>
	[Serializable]
	public sealed class BoardUnit
	{
		/// <summary>The unit definition id.</summary>
		public string unit;

		/// <summary>The hex it stands on.</summary>
		public BoardHex hex;

		/// <summary>True for the caster's side, false for its enemies.</summary>
		public bool ally;

		/// <summary>How much of its health it has lost before the cast, from 0 (unhurt) to 1 (it keeps at least 1 health), so healing it shows.</summary>
		public float hurt;

		/// <summary>A unit of this definition on this hex, on the enemies' side unless ally.</summary>
		public static BoardUnit At(string unit, int column, int row, bool ally = false)
		{
			return new BoardUnit { unit = unit, hex = new BoardHex(column, row), ally = ally };
		}
	}

	/// <summary>What to cast: the caster and its hex, the other units on the board, the rocks, the ability (the caster's default attack when none), what it is aimed at (one of the other units, or a hex), the rounds played after it and the seed of every chance; with aimOnly, only aimed (reach, area and chances worked out, nothing cast).</summary>
	[Serializable]
	public sealed class CastRequest
	{
		/// <summary>A name for the cast, carried into its record.</summary>
		public string name = "";

		/// <summary>The caster's unit definition id.</summary>
		public string caster;

		/// <summary>The hex the caster stands on.</summary>
		public BoardHex casterHex = new BoardHex(3, 4);

		/// <summary>How much of its health the caster has lost before the cast, from 0 (unhurt) to 1 (it keeps at least 1 health), so its healing itself shows.</summary>
		public float casterHurt;

		/// <summary>The other units on the board, in order.</summary>
		public List<BoardUnit> others = new List<BoardUnit>();

		/// <summary>Hexes rocks take: no one stands, walks or is pushed onto them, and they stop shots and lines (the fight's obstacles).</summary>
		public List<BoardHex> rocks = new List<BoardHex>();

		/// <summary>The ability id, or empty for the caster's default attack.</summary>
		public string ability = "";

		/// <summary>The aimAt that aims at the caster itself (an ability its user uses on itself).</summary>
		public const int AtCaster = -1;

		/// <summary>The unit aimed at (an index into others, or AtCaster), used unless atHex.</summary>
		public int aimAt;

		/// <summary>Aims at a hex (hex) instead of a unit.</summary>
		public bool atHex;

		/// <summary>The hex aimed at, with atHex.</summary>
		public BoardHex hex;

		/// <summary>Whole rounds played after the cast, so effects over turns show (a burn's damage at the end of each turn).</summary>
		public int rounds;

		/// <summary>The seed of every chance in the fight (hits, dodges, critical hits, initiative).</summary>
		public int seed = 4242;

		/// <summary>Stops once the ability is aimed: the record gives its reach, area, target and chances (answer aimed), nothing is cast.</summary>
		public bool aimOnly;

		/// <summary>The same request, aimed only.</summary>
		public CastRequest AimOnly()
		{
			CastRequest copy = (CastRequest)MemberwiseClone();
			copy.others = new List<BoardUnit>(others);
			copy.rocks = new List<BoardHex>(rocks ?? new List<BoardHex>());
			copy.aimOnly = true;
			return copy;
		}
	}
}
