using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Effects;
using Lokr.Studio.Maps;
using Lokr.Studio.Sounds;

namespace Lokr.Studio.Examples
{
	/// <summary>One thing an Example made in a mod: the Example's key (or, for a look of a hero's own, look. and its art's folder), what it is (a character, an ability, a look, a sound, a map, an adventure or an atlas) and its id or name.</summary>
	public sealed class ExampleRecord
	{
		/// <summary>The Example's key (StudioExample.Key), or look.&lt;folder&gt; for a look of a hero's own.</summary>
		public string Example;

		/// <summary>What it is.</summary>
		public ExampleKind Kind;

		/// <summary>Its id (a character's, an ability's) or name (a look's, a sound's).</summary>
		public string Id;
	}

	/// <summary>The things Examples made in a mod (source/studio/examples.json, which the game never reads and a shared zip leaves out): so a hero made later uses the Example ability or look made before rather than a second copy, and Share this mod credits the Examples' art in its README while one of them is still in the mod.</summary>
	public static class ExampleRecords
	{
		/// <summary>A mod's records file.</summary>
		public static string PathOf(string modRoot)
		{
			return Path.Combine(modRoot, "source", "studio", "examples.json");
		}

		/// <summary>The things Examples made in a mod, in the order made.</summary>
		public static List<ExampleRecord> Of(string modRoot)
		{
			List<ExampleRecord> records = new List<ExampleRecord>();
			string path = PathOf(modRoot);
			try
			{
				JSONNode read = File.Exists(path) ? JSONNode.Parse(File.ReadAllText(path)) : null;
				foreach (JSONNode made in read?["made"]?.Children ?? Enumerable.Empty<JSONNode>())
				{
					if (Enum.TryParse(made["kind"].Value, out ExampleKind kind) && !string.IsNullOrEmpty(made["id"].Value))
					{
						records.Add(new ExampleRecord { Example = made["example"].Value, Kind = kind, Id = made["id"].Value });
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("STUDIO_EXAMPLES " + path + " couldn't be read: " + exception.Message);
			}
			return records;
		}

		/// <summary>Notes things an Example made in a mod (a note only: a failure to write it is logged).</summary>
		public static void Add(string modRoot, string example, params (ExampleKind kind, string id)[] made)
		{
			List<ExampleRecord> records = Of(modRoot);
			foreach ((ExampleKind kind, string id) in made.Where(m => !string.IsNullOrEmpty(m.id)))
			{
				if (!records.Any(r => r.Kind == kind && r.Id == id))
				{
					records.Add(new ExampleRecord { Example = example, Kind = kind, Id = id });
				}
			}
			JSONObject root = new JSONObject();
			JSONArray list = new JSONArray();
			foreach (ExampleRecord record in records)
			{
				JSONObject one = new JSONObject();
				one["example"] = record.Example ?? "";
				one["kind"] = record.Kind.ToString();
				one["id"] = record.Id;
				list.Add(one);
			}
			root["made"] = list;
			string path = PathOf(modRoot);
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllText(path, root.ToString(2) + "\n");
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				UnityEngine.Debug.LogWarning("STUDIO_EXAMPLES " + path + " couldn't be written: " + exception.Message);
			}
		}

		/// <summary>Whether a thing a record names is still in the mod.</summary>
		public static bool Still(string modRoot, ExampleRecord record)
		{
			switch (record.Kind)
			{
				case ExampleKind.Character:
					return StudioMods.Read(modRoot)?.Characters.Contains(record.Id) == true;
				case ExampleKind.Ability:
					return AbilityFiles.List(modRoot).Any(a => a.id == record.Id);
				case ExampleKind.Look:
					return LookFiles.Has(modRoot, record.Id);
				case ExampleKind.Sound:
					return ModSoundGroups.Find(modRoot, record.Id) != null;
				case ExampleKind.Map:
					return Adventures.AtlasFiles.Maps(modRoot).Any(m => m.Id == record.Id);
				case ExampleKind.Adventure:
					return Adventures.AdventureFiles.Of(modRoot).Any(a => a.Id == record.Id && !a.ChangesGame);
				case ExampleKind.Atlas:
					return Adventures.AtlasFiles.Of(modRoot).Any(a => a.Id == record.Id && !a.ChangesGame);
				case ExampleKind.Marker:
					return ContentPickers.OwnMarkers(modRoot).Contains(record.Id);
				case ExampleKind.Comic:
					return Drafts.ScenarioFiles.Of(modRoot, Ironhide.Legends.View.Map.ModComics.File).Any(f => f.Id == record.Id);
				case ExampleKind.Piece:
					return PieceFiles.Of(modRoot).Any(p => p.Id == record.Id);
				case ExampleKind.Item:
					return File.Exists(Items.ItemFiles.ItemPath(modRoot, record.Id));
				case ExampleKind.Loot:
					return File.Exists(Items.ItemFiles.TablePath(modRoot, record.Id));
				case ExampleKind.Achievement:
					return File.Exists(Achievements.AchievementFiles.PathOf(modRoot, record.Id));
				case ExampleKind.Quest:
					return File.Exists(Quests.QuestFiles.PathOf(modRoot, record.Id));
				case ExampleKind.Battlefield:
					return File.Exists(Encounters.EncounterFiles.BoardPath(modRoot, record.Id));
				case ExampleKind.Fight:
					return File.Exists(Encounters.EncounterFiles.PathOf(modRoot, record.Id));
				default:
					return false;
			}
		}

		/// <summary>The id or name of a thing an Example made in a mod that is still there, of a kind (the last made first), or null.</summary>
		public static string Kept(string modRoot, string example, ExampleKind kind)
		{
			return Of(modRoot).Where(r => r.Example == example && r.Kind == kind).Reverse().FirstOrDefault(r => Still(modRoot, r))?.Id;
		}

		/// <summary>Whether a thing an Example made (with the Examples' art) is still in the mod, so its README credits the art's packs.</summary>
		public static bool ArtIn(string modRoot)
		{
			return Of(modRoot).Any(r => Still(modRoot, r));
		}
	}
}
