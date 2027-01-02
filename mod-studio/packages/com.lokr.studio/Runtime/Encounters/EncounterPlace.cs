using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.Legends.Model.Content.Encounters;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.View.Game;
using UnityEngine;

namespace Lokr.Studio.Encounters
{
	/// <summary>A unit a battlefield places itself (its variant's spawn): its unit, point, side, the cinematic ids steps name it by, and whether it is the party's place, a cinematic unit or an enemy.</summary>
	public sealed class PlacedUnit
	{
		public string Variant;

		public string Unit;

		public Vector2 Point;

		public bool Hero;

		public bool Legend;

		public bool Cinematic;

		public UnitGroup Side;

		public List<string> Ids = new List<string>();
	}

	/// <summary>What the encounter screen reads of a battlefield (a game template or a mod's board.json), as the game builds it: its variants, its named positions, how many it seats, the units its variants place, its board's hexes (BoardLayout: walkable, tags, centres), its art's box and its camera's, and its scenery pieces' ids; read in a content (the mod's unsaved board.json too), kept per content and name.</summary>
	public sealed class EncounterPlace
	{
		private static readonly Dictionary<string, EncounterPlace> read = new Dictionary<string, EncounterPlace>(StringComparer.Ordinal);

		private static StudioContent readOf;

		private static int readVersion = -1;

		private static List<string> gameBattlefields;

		/// <summary>Its name (the template's).</summary>
		public string Name;

		/// <summary>Whether it is a battlefield of a mod's (a board.json), not one of the game's.</summary>
		public bool Own;

		/// <summary>Its variants' names, in order.</summary>
		public List<string> Variants = new List<string>();

		/// <summary>Its named positions (its CinematicData), in order.</summary>
		public List<KeyValuePair<string, Vector2>> Positions = new List<KeyValuePair<string, Vector2>>();

		/// <summary>The most party members a variant places.</summary>
		public int Seats;

		/// <summary>The units its variants place (the party's places among them).</summary>
		public List<PlacedUnit> Units = new List<PlacedUnit>();

		/// <summary>Its first background's board as the game lays it out, or null.</summary>
		public BoardLayout Layout;

		/// <summary>The ids of its scenery pieces (board.json's "scenery").</summary>
		public List<string> Pieces = new List<string>();

		/// <summary>Why it couldn't be read (no such battlefield, a broken board.json), or null.</summary>
		public string Problem;

		/// <summary>Whether it was read.</summary>
		public bool Found => Problem == null;

		/// <summary>The role names its units give steps (cinematic ids: enemy01, legend, hero01, ...), each once, in order.</summary>
		public List<string> Roles => Units.SelectMany(u => u.Ids).Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal).ToList();

		/// <summary>A named position's point, or null.</summary>
		public Vector2? PositionOf(string name)
		{
			foreach (KeyValuePair<string, Vector2> position in Positions)
			{
				if (position.Key == name)
				{
					return position.Value;
				}
			}
			return null;
		}

		/// <summary>The walkable hexes' centres (for the camera's checks).</summary>
		public List<Vector2> WalkableCentres => Layout == null ? new List<Vector2>() : Layout.hexes.Where(h => h.walkable).Select(h => h.centre).ToList();

		/// <summary>A battlefield read in a content (its mods' board.json, drafts included); never throws: what went wrong is its Problem.</summary>
		public static EncounterPlace Of(StudioContent content, string battlefield)
		{
			if (content == null || string.IsNullOrEmpty(battlefield))
			{
				return new EncounterPlace { Name = battlefield ?? "", Problem = StudioText.Get("encounters.place.none") };
			}
			if (readOf != content || readVersion != content.Version)
			{
				read.Clear();
				readOf = content;
				readVersion = content.Version;
			}
			if (read.TryGetValue(battlefield, out EncounterPlace known))
			{
				return known;
			}
			EncounterPlace place = new EncounterPlace { Name = battlefield };
			try
			{
				using (content.Use())
				{
					GameBundles.Ensure();
					AssetBundleManager.LoadAssetBundle(FightLoadouts.TemplatesBundle);
					GameObject prefab = FightContentCheck.Template(battlefield);
					EncounterTemplate template = prefab == null ? null : prefab.GetComponent<EncounterTemplate>();
					if (template == null)
					{
						place.Problem = StudioText.Get("encounters.place.missing", ("place", battlefield));
					}
					else
					{
						place.Fill(template, prefab);
						place.Own = !GameBattlefields().Contains(battlefield) || Ironhide.Legends.Model.Content.ModAssets.Has(FightLoadouts.TemplatesBundle, battlefield);
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				place.Problem = exception.Message;
				Debug.LogWarning("STUDIO_ENCOUNTER the battlefield " + battlefield + " can't be read: " + exception.Message);
			}
			read[battlefield] = place;
			return place;
		}

		/// <summary>The game's battlefields by name: those its encounters play on, each once, in order.</summary>
		public static List<string> GameBattlefields()
		{
			if (gameBattlefields == null)
			{
				gameBattlefields = EncounterFiles.Game.Select(pair =>
				{
					JSONNodeOrNull(pair.Value, out string battlefield);
					return battlefield ?? pair.Key;
				}).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToList();
			}
			return gameBattlefields;
		}

		/// <summary>Forgets what was read (after a save, in tests).</summary>
		public static void Forget()
		{
			read.Clear();
			readOf = null;
			readVersion = -1;
			gameBattlefields = null;
		}

		private static void JSONNodeOrNull(string text, out string battlefield)
		{
			Ironhide.IronJSON.JSONNode file = Characters.CharacterJson.Read(text);
			battlefield = file != null && file.IsObject && file.HasKey("battlefield") && file["battlefield"].IsString && file["battlefield"].Value.Length > 0 ? file["battlefield"].Value : null;
		}

		private void Fill(EncounterTemplate template, GameObject prefab)
		{
			foreach (EncounterDefinition definition in template.encounterDefinitions)
			{
				Variants.Add(definition.name);
				EncounterData data = definition.encounterData;
				Seats = Math.Max(Seats, data.spawnDataHeroes.Count);
				foreach (SpawnUnitData spawn in data.spawnDataHeroes)
				{
					Units.Add(Placed(definition.name, spawn, true, false));
				}
				foreach (SpawnUnitData spawn in data.spawnDataEnemies)
				{
					Units.Add(Placed(definition.name, spawn, false, false));
				}
				foreach (SpawnUnitData spawn in data.spawnDataCinematicUnits)
				{
					Units.Add(Placed(definition.name, spawn, false, true));
				}
			}
			Layout = BoardLayout.Of(template);
			if (Layout != null)
			{
				Positions = Layout.positions.ToList();
			}
			IEnumerable<string> pieces = FightViewFacts.PiecesOf?.Invoke(prefab);
			if (pieces != null)
			{
				Pieces = pieces.Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.Ordinal).ToList();
			}
		}

		private static PlacedUnit Placed(string variant, SpawnUnitData spawn, bool hero, bool cinematic)
		{
			PlacedUnit placed = new PlacedUnit
			{
				Variant = variant,
				Unit = spawn.unitId,
				Point = spawn.spawnPos,
				Hero = hero,
				Legend = spawn.isLegendSpawn,
				Cinematic = cinematic || (spawn.config?.GetBool("isCinematic", null) ?? false),
				Side = hero ? UnitGroup.GoodSide : spawn.config?.GetEnum<UnitGroup>("unitGroup", null) ?? UnitGroup.BadSide
			};
			string ids = spawn.config?.GetConfig(LevelPieceConfig.CINEMATIC_IDS, null);
			if (!string.IsNullOrEmpty(ids))
			{
				placed.Ids.AddRange(ids.Split('|').Where(id => id.Length > 0 && !placed.Ids.Contains(id)));
			}
			return placed;
		}
	}
}
