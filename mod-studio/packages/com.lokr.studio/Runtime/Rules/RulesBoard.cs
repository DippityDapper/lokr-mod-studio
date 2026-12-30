using System;
using Ironhide.Legends.Model.Game;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A hex of the board casts are played on and the stage shows: its column (0 on the left) and row (0 at the top), the fight's offset coordinates (odd rows shifted right).</summary>
	[Serializable]
	public struct BoardHex : IEquatable<BoardHex>
	{
		/// <summary>The hex's column, 0 on the left.</summary>
		public int column;

		/// <summary>The hex's row, 0 at the top.</summary>
		public int row;

		/// <summary>The hex at this column and row.</summary>
		public BoardHex(int column, int row)
		{
			this.column = column;
			this.row = row;
		}

		/// <summary>Whether two hexes are the same.</summary>
		public bool Equals(BoardHex other)
		{
			return column == other.column && row == other.row;
		}

		/// <summary>Whether an object is the same hex.</summary>
		public override bool Equals(object obj)
		{
			return obj is BoardHex other && Equals(other);
		}

		/// <summary>A hash of the column and row.</summary>
		public override int GetHashCode()
		{
			return column * 397 ^ row;
		}

		/// <summary>The hex as column,row, for logs.</summary>
		public override string ToString()
		{
			return column + "," + row;
		}

		/// <summary>Whether two hexes are the same.</summary>
		public static bool operator ==(BoardHex a, BoardHex b)
		{
			return a.Equals(b);
		}

		/// <summary>Whether two hexes differ.</summary>
		public static bool operator !=(BoardHex a, BoardHex b)
		{
			return !a.Equals(b);
		}

		/// <summary>Hexes between two hexes of the board (odd rows shifted right).</summary>
		public static int Distance(BoardHex a, BoardHex b)
		{
			int ax = a.column - (a.row - (a.row & 1)) / 2;
			int bx = b.column - (b.row - (b.row & 1)) / 2;
			int dx = ax - bx;
			int dz = a.row - b.row;
			return (System.Math.Abs(dx) + System.Math.Abs(dz) + System.Math.Abs(dx + dz)) / 2;
		}
	}

	/// <summary>The board casts are played on, which the stage lays its tiles on too: the duels' board (14 by 8 hexes of the fight's size, from the same corner), so a hex the rules name is the hex the stage shows.</summary>
	public static class RulesBoard
	{
		/// <summary>The board's width in hexes.</summary>
		public const int Width = 14;

		/// <summary>The board's height in hexes.</summary>
		public const int Height = 8;

		/// <summary>A hex's size, as the fight's (EncounterSetup.HexSize).</summary>
		public static readonly Vector2 HexSize = new Vector2(0.55f, -0.33275f);

		/// <summary>Where the board starts, as the duels'.</summary>
		public static readonly Vector2 Offset = new Vector2(-3.85f, 0.6655f);

		/// <summary>How far apart hexes' centres are on the drawing's plane: across a row (a hex's width, the board's hexes standing on a point: the square root of 3 times HexSize's x) and from one row to the next (one and a half times HexSize's y).</summary>
		public static readonly Vector2 Pitch = new Vector2(Mathf.Sqrt(3f) * Mathf.Abs(HexSize.x), 1.5f * Mathf.Abs(HexSize.y));

		/// <summary>A hex's height on the drawing's plane, point to point (twice HexSize's y).</summary>
		public static float HexHeight => 2f * Mathf.Abs(HexSize.y);

		/// <summary>A new board laid out as the rules lay theirs.</summary>
		public static HexBoard Make()
		{
			return new HexBoard(HexSize, Offset, Width, Height);
		}

		/// <summary>Whether a hex is on the board.</summary>
		public static bool Contains(BoardHex hex)
		{
			return hex.column >= 0 && hex.row >= 0 && hex.column < Width && hex.row < Height;
		}
	}
}
